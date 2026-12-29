using System.Net;
using System.Net.Http.Json;
using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Pets;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

public sealed class VisitRecordTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    [Fact]
    public async Task AssignedVeterinarian_RecordsTheVisit_WhichAppearsInHistory()
    {
        using var clinic = await Clinic.CreateAsync(database);
        using var other = await Clinic.CreateAsync(database);
        var visit = await clinic.AtAsync(AppointmentStatus.InProgress);
        var url = $"/api/appointments/{visit.Id}";
        var record = new { complaint = "Limping", anamnesis = "Since Monday", diagnosis = "Sprain", examinationNotes = "" };

        using var saved = await clinic.Vet.SendAsync(HttpMethod.Put, $"{url}/clinical", record);
        using var weighed = await clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/weight", new { kilograms = 4.2 });
        using var byAdmin = await clinic.Admin.SendAsync(HttpMethod.Put, $"{url}/clinical", record);
        using var byOther = await other.Vet.SendAsync(HttpMethod.Put, $"{url}/clinical", record);

        Assert.Equal("Sprain", (await Clinic.ReadAsync(saved)).Diagnosis);
        Assert.Equal(HttpStatusCode.OK, weighed.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byOther.StatusCode);
        var weights = await clinic.Vet.Http.GetFromJsonAsync<List<WeightEntry>>($"/api/pets/{clinic.PetId}/weights");
        Assert.Equal(visit.Id, Assert.Single(weights!).AppointmentId);
        var history = await clinic.Vet.Http.GetFromJsonAsync<List<AppointmentDetails>>($"/api/pets/{clinic.PetId}/history");
        Assert.Equal("Since Monday", Assert.Single(history!).Anamnesis);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.Vet.Http.GetAsync($"/api/pets/{clinic.PetId}/history")).StatusCode);
    }

    [Fact]
    public async Task History_FollowsThePet_WhileTheOwnerTimelineKeepsItsVisits()
    {
        using var clinic = await Clinic.CreateAsync(database);
        using var other = await Clinic.CreateAsync(database);
        var early = await clinic.BookAsync(new DateTime(2030, 1, 1, 9, 0, 0));
        using var cancelled = await clinic.MoveAsync(clinic.Admin, early.Id, "Cancelled", "r");
        using var moved = await clinic.Admin.SendAsync(
            HttpMethod.Post, $"/api/pets/{clinic.PetId}/transfer", new { ownerId = other.OwnerId });
        var late = await clinic.BookAsync(new DateTime(2030, 2, 1, 9, 0, 0));
        async Task<List<int>> Ids(string url) =>
            (await clinic.Admin.Http.GetFromJsonAsync<List<AppointmentDetails>>(url))!.Select(a => a.Id).ToList();

        Assert.Equal([late.Id, early.Id], await Ids($"/api/pets/{clinic.PetId}/history"));
        Assert.Equal([early.Id], await Ids($"/api/owners/{clinic.OwnerId}/history"));
        Assert.Equal([late.Id], await Ids($"/api/owners/{other.OwnerId}/history"));
        using var closedRecord = await clinic.Vet.SendAsync(
            HttpMethod.Put, $"/api/appointments/{early.Id}/clinical", new { complaint = "x" });
        Assert.Equal(HttpStatusCode.Conflict, closedRecord.StatusCode);
    }
}
