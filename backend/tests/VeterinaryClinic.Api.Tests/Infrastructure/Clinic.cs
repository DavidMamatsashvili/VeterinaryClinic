using System.Net;
using System.Net.Http.Json;
using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Tests.Infrastructure;

/// <summary>An administrator, a veterinarian and a pet to book visits for.</summary>
public sealed class Clinic : IDisposable
{
    private int _slot;

    public required ClinicApiFactory Factory { get; init; }
    public required SignedInClient Admin { get; init; }
    public required SignedInClient Vet { get; init; }
    public required int VetId { get; init; }
    public required int OwnerId { get; init; }
    public required int PetId { get; init; }

    public static async Task<Clinic> CreateAsync(TestDatabase database)
    {
        var factory = new ClinicApiFactory(database.ConnectionString);
        var vetAccount = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        var owner = new Owner { FullName = "Client", Phone = "555 0100" };
        var pet = new Pet { Owner = owner, Name = "Milo", Species = PetSpecies.Cat, Sex = PetSex.Male };
        await using (var context = database.CreateContext())
        {
            context.Pets.Add(pet);
            await context.SaveChangesAsync();
        }

        return new Clinic
        {
            Factory = factory,
            Admin = await SignedInClient.CreateAsync(factory, await database.AddAccountAsync(EmployeeRole.Administrator)),
            Vet = await SignedInClient.CreateAsync(factory, vetAccount),
            VetId = await database.EmployeeIdAsync(vetAccount),
            OwnerId = owner.Id,
            PetId = pet.Id,
        };
    }

    public async Task<AppointmentDetails> BookAsync(DateTime? startsAt = null)
    {
        using var response = await Admin.SendAsync(HttpMethod.Post, "/api/appointments", new
        {
            petId = PetId,
            // Each default booking takes its own slot: a doctor cannot be double-booked.
            startsAt = startsAt ?? DateTime.Today.AddHours(++_slot),
            complaint = "Limping",
            doctorId = VetId,
        });
        return await ReadAsync(response);
    }

    public Task<HttpResponseMessage> MoveAsync(SignedInClient who, int id, string to, string? reason = null) =>
        who.SendAsync(HttpMethod.Post, $"/api/appointments/{id}/transitions", new { to, reason });

    /// <summary>Books a visit and takes it, by the proper people, up to the given status.</summary>
    public async Task<AppointmentDetails> AtAsync(AppointmentStatus status)
    {
        var appointment = await BookAsync();
        if (status is AppointmentStatus.Paid or AppointmentStatus.Closed)
        {
            appointment = await AtAsync(AppointmentStatus.Ready);
            // Nothing was added, so the balance is zero.
            using var paid = await MoveAsync(Admin, appointment.Id, nameof(AppointmentStatus.Paid));
            appointment = await ReadAsync(paid);
            if (status == AppointmentStatus.Closed)
            {
                using var closed = await MoveAsync(Admin, appointment.Id, nameof(AppointmentStatus.Closed));
                appointment = await ReadAsync(closed);
            }

            return appointment;
        }

        foreach (var (step, who) in new[]
        {
            (AppointmentStatus.CheckIn, Admin), (AppointmentStatus.InProgress, Vet), (AppointmentStatus.Ready, Vet),
        })
        {
            if (appointment.Status >= status || (status < step && status != AppointmentStatus.OnHold))
            {
                break;
            }

            if (status == AppointmentStatus.OnHold && step == AppointmentStatus.Ready)
            {
                using var held = await MoveAsync(Vet, appointment.Id, nameof(AppointmentStatus.OnHold));
                return await ReadAsync(held);
            }

            using var response = await MoveAsync(who, appointment.Id, step.ToString());
            appointment = await ReadAsync(response);
        }

        return appointment;
    }

    public static async Task<AppointmentDetails> ReadAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AppointmentDetails>())!;
    }

    public void Dispose()
    {
        Admin.Dispose();
        Vet.Dispose();
        Factory.Dispose();
    }
}
