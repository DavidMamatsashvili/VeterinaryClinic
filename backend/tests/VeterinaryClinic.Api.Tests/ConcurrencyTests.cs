using System.Net;
using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Infrastructure.Persistence;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

public sealed class ConcurrencyTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    [Fact]
    public async Task SimultaneousTransitions_HappenOnce()
    {
        using var clinic = await Clinic.CreateAsync(database);
        var visit = await clinic.BookAsync();

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 5).Select(_ => clinic.MoveAsync(clinic.Admin, visit.Id, "CheckIn")));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        await using var context = database.CreateContext();
        Assert.Equal(1, await context.AuditEntries.CountAsync(e => e.AppointmentId == visit.Id));
    }

    [Fact]
    public async Task SimultaneousPayments_NeverExceedTheTotal()
    {
        using var clinic = await Clinic.CreateAsync(database);
        var visit = await clinic.AtAsync(AppointmentStatus.InProgress);
        await using (var context = database.CreateContext())
        {
            var service = new ClinicService
            {
                Code = Guid.NewGuid().ToString("N")[..20],
                Name = "Exam",
                DurationMinutes = 10,
                Price = 10,
            };
            context.LineItems.Add(new LineItem
            {
                AppointmentId = visit.Id,
                Service = service,
                Name = "Exam",
                Quantity = 1,
                UnitPrice = 10,
                PerformerId = clinic.VetId,
            });
            await context.SaveChangesAsync();
        }

        using var ready = await clinic.MoveAsync(clinic.Vet, visit.Id, "Ready");
        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => clinic.Admin.SendAsync(
            HttpMethod.Post, $"/api/appointments/{visit.Id}/payments", new { amount = 10 })));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        await using var check = database.CreateContext();
        Assert.Equal(10, await check.Payments.Where(p => p.AppointmentId == visit.Id).SumAsync(p => p.Amount));
    }

    [Fact]
    public async Task BookingAndArchivingAtOnce_NeverLeaveAnOpenAppointmentOnAnArchivedPet()
    {
        using var clinic = await Clinic.CreateAsync(database);

        var booking = clinic.Admin.SendAsync(HttpMethod.Post, "/api/appointments",
            new { petId = clinic.PetId, startsAt = DateTime.Today, complaint = "x" });
        var archiving = clinic.Admin.SendAsync(HttpMethod.Delete, $"/api/pets/{clinic.PetId}");
        var responses = await Task.WhenAll(booking, archiving);

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
    }

    [Fact]
    public async Task EditOverlappingArchiving_IsRefusedAndLeavesTheArchivedPetUnchanged()
    {
        using var clinic = await Clinic.CreateAsync(database);

        using var edit = await SendWhileArchivingAsync(clinic, HttpMethod.Put, $"/api/pets/{clinic.PetId}",
            new { name = "Milo", species = "Cat", sex = "Male", coloring = "Black" });

        await AssertRefusedAsArchivedAsync(edit);
        await using var context = database.CreateContext();
        var pet = await context.Pets.SingleAsync(p => p.Id == clinic.PetId);
        Assert.NotNull(pet.ArchivedAt);
        Assert.Null(pet.Coloring);
    }

    [Fact]
    public async Task WeighingOverlappingArchiving_IsRefusedAndAddsNoWeight()
    {
        using var clinic = await Clinic.CreateAsync(database);

        using var weighing = await SendWhileArchivingAsync(clinic, HttpMethod.Post, $"/api/pets/{clinic.PetId}/weights",
            new { kilograms = 4.2m, measuredOn = DateOnly.FromDateTime(DateTime.Today) });

        await AssertRefusedAsArchivedAsync(weighing);
        await using var context = database.CreateContext();
        Assert.NotNull((await context.Pets.SingleAsync(p => p.Id == clinic.PetId)).ArchivedAt);
        Assert.False(await context.PetWeights.AnyAsync(w => w.PetId == clinic.PetId));
    }

    private static async Task AssertRefusedAsArchivedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("An archived pet cannot be changed.", await response.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// Archives the pet and sends another request while the archiving is under way: it has checked the pet,
    /// but a lock held here on the pet's row keeps it from writing until the other request has arrived.
    /// </summary>
    private async Task<HttpResponseMessage> SendWhileArchivingAsync(
        Clinic clinic, HttpMethod method, string url, object body)
    {
        Task<HttpResponseMessage> archiving;
        Task<HttpResponseMessage> other;
        await using (var holder = database.CreateContext())
        {
            await using var held = await holder.Database.BeginTransactionAsync();
            await holder.Database.ExecuteSqlAsync(
                $"SELECT Id FROM Pets WITH (UPDLOCK, HOLDLOCK) WHERE Id = {clinic.PetId}");

            archiving = clinic.Admin.SendAsync(HttpMethod.Delete, $"/api/pets/{clinic.PetId}");
            await WaitUntilBlockedAsync(holder, 1, archiving);
            other = clinic.Admin.SendAsync(method, url, body);
            await WaitUntilBlockedAsync(holder, 2, other);
        }

        using var archived = await archiving;
        Assert.Equal(HttpStatusCode.OK, archived.StatusCode);
        return await other;
    }

    /// <summary>Waits until that many requests on this database wait for a lock, or the request has ended.</summary>
    private static async Task WaitUntilBlockedAsync(ClinicDbContext holder, int blocked, Task request)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!request.IsCompleted && await holder.Database
            .SqlQuery<int>($"""
                SELECT COUNT(*) AS Value FROM sys.dm_exec_requests
                WHERE database_id = DB_ID() AND blocking_session_id <> 0
                """)
            .SingleAsync() < blocked)
        {
            Assert.True(DateTime.UtcNow < deadline, "The request neither ended nor waited for a lock.");
            await Task.Delay(20);
        }
    }
}
