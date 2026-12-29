using System.Net;
using System.Net.Http.Json;
using VeterinaryClinic.Api.Application.Catalogs;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

public sealed class CatalogTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    [Fact]
    public async Task Catalogs_AreManagedByAdministrators_AndReadByVeterinarians()
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await SignedInClient.CreateAsync(factory, await database.AddAccountAsync(EmployeeRole.Administrator));
        using var veterinarian = await SignedInClient.CreateAsync(factory, await database.AddAccountAsync(EmployeeRole.Veterinarian));
        var service = new { code = "EX1", name = "Examination", durationMinutes = 30, price = 25.50m };
        var medication = new { sku = "M1", name = "Amoxicillin", dosageForm = "tablet", purchasePrice = 1m, salePrice = 2m };

        using var created = await admin.SendAsync(HttpMethod.Post, "/api/services", service);
        var stored = (await created.Content.ReadFromJsonAsync<ServiceDetails>())!;
        using var duplicate = await admin.SendAsync(HttpMethod.Post, "/api/services", service);
        using var negative = await admin.SendAsync(HttpMethod.Post, "/api/services", service with { code = "EX2", price = -1 });
        using var precise = await admin.SendAsync(HttpMethod.Post, "/api/services", service with { code = "EX2", price = 1.005m });
        using var forbidden = await veterinarian.SendAsync(HttpMethod.Post, "/api/services", service with { code = "EX3" });
        using var medicine = await admin.SendAsync(HttpMethod.Post, "/api/medications", medication);
        using var updated = await admin.SendAsync(HttpMethod.Put, $"/api/services/{stored.Id}", service with { price = 30m });
        using var deactivated = await admin.SendAsync(HttpMethod.Post, $"/api/services/{stored.Id}/deactivate");

        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, negative.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, precise.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.OK, medicine.StatusCode);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);
        var list = await admin.Http.GetFromJsonAsync<List<ServiceDetails>>("/api/services");
        var priced = await veterinarian.Http.GetFromJsonAsync<List<ServiceDetails>>("/api/services");
        Assert.Null(Assert.Single(priced!).Price);
        Assert.Equal(stored with { Price = 30m, IsActive = false }, Assert.Single(list!));
    }
}
