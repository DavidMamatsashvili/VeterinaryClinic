using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Application.Catalogs;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

public sealed class BillingTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    [Fact]
    public async Task ItemsPrescriptionsAndPayments_LeadToPaidOnlyAtZeroBalance()
    {
        using var clinic = await Clinic.CreateAsync(database);
        var code = Guid.NewGuid().ToString("N")[..20];
        using var serviceResponse = await clinic.Admin.SendAsync(HttpMethod.Post, "/api/services",
            new { code, name = "Exam", durationMinutes = 20, price = 10.01m });
        var service = (await serviceResponse.Content.ReadFromJsonAsync<ServiceDetails>())!;
        using var medicationResponse = await clinic.Admin.SendAsync(HttpMethod.Post, "/api/medications",
            new { sku = code, name = "Drug", dosageForm = "tablet", purchasePrice = 1, salePrice = 0.333m });
        Assert.Equal(HttpStatusCode.BadRequest, medicationResponse.StatusCode);
        using var drugResponse = await clinic.Admin.SendAsync(HttpMethod.Post, "/api/medications",
            new { sku = code, name = "Drug", dosageForm = "tablet", purchasePrice = 1, salePrice = 2 });
        var drug = (await drugResponse.Content.ReadFromJsonAsync<MedicationDetails>())!;

        var visit = await clinic.BookAsync();
        var url = $"/api/appointments/{visit.Id}";
        using var early = await clinic.Admin.SendAsync(
            HttpMethod.Post, $"{url}/items", new { serviceId = service.Id, quantity = 1 });
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        using var checkedIn = await clinic.MoveAsync(clinic.Admin, visit.Id, "CheckIn");
        using var started = await clinic.MoveAsync(clinic.Vet, visit.Id, "InProgress");

        using var added = await clinic.Admin.SendAsync(
            HttpMethod.Post, $"{url}/items", new { serviceId = service.Id, quantity = 1.5m, total = 1 });
        // 1.5 x 10.01 = 15.015, rounded away from zero.
        Assert.Equal(15.02m, (await Clinic.ReadAsync(added)).Total);
        using var repriced = await clinic.Admin.SendAsync(HttpMethod.Put, $"/api/services/{service.Id}",
            new { code, name = "Exam", durationMinutes = 20, price = 99 });
        using var second = await clinic.Admin.SendAsync(
            HttpMethod.Post, $"{url}/items", new { medicationId = drug.Id, quantity = 2 });
        var priced = await Clinic.ReadAsync(second);
        Assert.Equal(19.02m, priced.Total);
        using var removed = await clinic.Admin.SendAsync(HttpMethod.Delete, $"{url}/items/{priced.Items[1].Id}");
        Assert.Equal(15.02m, (await Clinic.ReadAsync(removed)).Total);
        using var prescribed = await clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/prescriptions",
            new { medicationId = drug.Id, dosage = "1 tablet", frequency = "daily", durationDays = 5 });
        var recorded = await Clinic.ReadAsync(prescribed);
        Assert.Null(recorded.Total);
        Assert.Equal("Drug", Assert.Single(recorded.Prescriptions).MedicationName);

        using var notReady = await clinic.Admin.SendAsync(HttpMethod.Post, $"{url}/payments", new { amount = 1 });
        using var ready = await clinic.MoveAsync(clinic.Vet, visit.Id, "Ready");
        using var tooMuch = await clinic.Admin.SendAsync(HttpMethod.Post, $"{url}/payments", new { amount = 15.03m });
        using var byVet = await clinic.Vet.SendAsync(HttpMethod.Post, $"{url}/payments", new { amount = 1 });
        using var part = await clinic.Admin.SendAsync(HttpMethod.Post, $"{url}/payments", new { amount = 5 });
        using var unpaid = await clinic.MoveAsync(clinic.Admin, visit.Id, "Paid");
        using var rest = await clinic.Admin.SendAsync(HttpMethod.Post, $"{url}/payments", new { amount = 10.02m });
        using var paid = await clinic.MoveAsync(clinic.Admin, visit.Id, "Paid");

        Assert.Equal(HttpStatusCode.Conflict, notReady.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooMuch.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byVet.StatusCode);
        Assert.Equal(10.02m, (await Clinic.ReadAsync(part)).Balance);
        Assert.Equal(HttpStatusCode.Conflict, unpaid.StatusCode);
        Assert.Equal(0, (await Clinic.ReadAsync(rest)).Balance);
        Assert.Equal(AppointmentStatus.Paid, (await Clinic.ReadAsync(paid)).Status);
        await using var context = database.CreateContext();
        var audit = await context.AuditEntries.Where(e => e.AppointmentId == visit.Id).ToListAsync();
        Assert.Equal(3, audit.Count(e => e.Action == AuditEntry.TotalChange));
        Assert.Equal(2, audit.Count(e => e.Action == AuditEntry.PaymentRecorded));
    }
}
