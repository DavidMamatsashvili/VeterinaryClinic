using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Tests.Infrastructure;
using Status = VeterinaryClinic.Api.Domain.AppointmentStatus;

namespace VeterinaryClinic.Api.Tests;

public sealed class AppointmentTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    [Fact]
    public async Task Booking_StartsInBooking_AndIsFilteredAndScoped()
    {
        using var clinic = await Clinic.CreateAsync(database);
        var booked = await clinic.BookAsync(new DateTime(2030, 5, 2, 9, 30, 0));
        using var other = await Clinic.CreateAsync(database);

        Assert.Equal(Status.Booking, booked.Status);
        Assert.Equal(clinic.OwnerId, booked.OwnerId);
        var found = await clinic.Admin.Http.GetFromJsonAsync<List<AppointmentDetails>>(
            $"/api/appointments?status=Booking&date=2030-05-02&doctorId={clinic.VetId}&petId={clinic.PetId}&pet=mil");
        Assert.Equal([booked.Id], found!.Select(a => a.Id));
        Assert.Empty((await clinic.Admin.Http.GetFromJsonAsync<List<AppointmentDetails>>(
            $"/api/appointments?date=2030-05-03&petId={clinic.PetId}"))!);
        Assert.Equal(
            [booked.Id],
            (await clinic.Vet.Http.GetFromJsonAsync<List<AppointmentDetails>>("/api/appointments"))!.Select(a => a.Id));
        Assert.Equal(HttpStatusCode.Forbidden, (await other.Vet.Http.GetAsync($"/api/appointments/{booked.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await clinic.Vet.Http.GetAsync($"/api/pets/{clinic.PetId}/weights")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.Vet.Http.GetAsync($"/api/pets/{clinic.PetId}")).StatusCode);
    }

    [Fact]
    public async Task OpenAppointment_BlocksArchivingAndTransfer_UntilCancelled()
    {
        using var clinic = await Clinic.CreateAsync(database);
        using var other = await Clinic.CreateAsync(database);
        var booked = await clinic.BookAsync();

        using var owner = await clinic.Admin.SendAsync(HttpMethod.Delete, $"/api/owners/{clinic.OwnerId}");
        using var pet = await clinic.Admin.SendAsync(HttpMethod.Delete, $"/api/pets/{clinic.PetId}");
        using var transfer = await clinic.Admin.SendAsync(
            HttpMethod.Post, $"/api/pets/{clinic.PetId}/transfer", new { ownerId = other.OwnerId });
        Assert.All([owner, pet, transfer], r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));

        using var cancelled = await clinic.MoveAsync(clinic.Admin, booked.Id, "Cancelled", "Client called");
        Assert.Equal("Client called", (await Clinic.ReadAsync(cancelled)).CancellationReason);
        using var moved = await clinic.Admin.SendAsync(
            HttpMethod.Post, $"/api/pets/{clinic.PetId}/transfer", new { ownerId = other.OwnerId });
        using var archived = await clinic.Admin.SendAsync(HttpMethod.Delete, $"/api/owners/{other.OwnerId}");
        using var refused = await clinic.Admin.SendAsync(HttpMethod.Post, "/api/appointments",
            new { petId = clinic.PetId, startsAt = DateTime.Today, complaint = "x" });

        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal(HttpStatusCode.OK, archived.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        // The visit stays booked under the owner of the time.
        var after = await clinic.Admin.Http.GetFromJsonAsync<AppointmentDetails>($"/api/appointments/{booked.Id}");
        Assert.Equal(clinic.OwnerId, after!.OwnerId);
    }

    public static TheoryData<Status, Status> AllPairs()
    {
        var pairs = new TheoryData<Status, Status>();
        foreach (var from in Enum.GetValues<Status>())
        {
            foreach (var to in Enum.GetValues<Status>())
            {
                pairs.Add(from, to);
            }
        }

        return pairs;
    }

    private static readonly (Status, Status)[] Allowed =
    [
        (Status.Booking, Status.CheckIn), (Status.Booking, Status.Cancelled),
        (Status.CheckIn, Status.InProgress), (Status.CheckIn, Status.Cancelled),
        (Status.InProgress, Status.OnHold), (Status.InProgress, Status.Ready), (Status.OnHold, Status.InProgress),
        (Status.Ready, Status.Paid), (Status.Paid, Status.Closed),
        (Status.InProgress, Status.Cancelled), (Status.OnHold, Status.Cancelled),
    ];

    [Theory]
    [MemberData(nameof(AllPairs))]
    public async Task OnlyListedEdges_AreAccepted_AndAudited(Status from, Status to)
    {
        using var clinic = await Clinic.CreateAsync(database);
        var appointment = from == Status.Cancelled ? await clinic.BookAsync() : await clinic.AtAsync(from);
        if (from == Status.Cancelled)
        {
            using var cancel = await clinic.MoveAsync(clinic.Admin, appointment.Id, "Cancelled", "r");
            appointment = await Clinic.ReadAsync(cancel);
        }

        Assert.Equal(from, appointment.Status);
        var before = await AuditCountAsync(appointment.Id);
        var admin = to is Status.CheckIn or Status.Cancelled or Status.Paid or Status.Closed;

        using var response = await clinic.MoveAsync(
            admin ? clinic.Admin : clinic.Vet, appointment.Id, to.ToString(), "reason");

        var allowed = Allowed.Contains((from, to));
        Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(before + (allowed ? 1 : 0), await AuditCountAsync(appointment.Id));
    }

    [Fact]
    public async Task RoleReasonAndAssignment_Guard_TheEdges()
    {
        using var clinic = await Clinic.CreateAsync(database);
        using var other = await Clinic.CreateAsync(database);
        var booked = await clinic.BookAsync();

        using var byVet = await clinic.MoveAsync(clinic.Vet, booked.Id, "CheckIn");
        using var noReason = await clinic.MoveAsync(clinic.Admin, booked.Id, "Cancelled", "  ");
        using var checkedIn = await clinic.MoveAsync(clinic.Admin, booked.Id, "CheckIn");
        using var byAdmin = await clinic.MoveAsync(clinic.Admin, booked.Id, "InProgress");
        using var byOtherVet = await clinic.MoveAsync(other.Vet, booked.Id, "InProgress");

        Assert.Equal(HttpStatusCode.Forbidden, byVet.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);
        Assert.Equal(HttpStatusCode.OK, checkedIn.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byOtherVet.StatusCode);
    }

    private async Task<int> AuditCountAsync(int id)
    {
        await using var context = database.CreateContext();
        return await context.AuditEntries.CountAsync(e => e.AppointmentId == id);
    }
}
