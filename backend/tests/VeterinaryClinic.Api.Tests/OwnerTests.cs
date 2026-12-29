using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Application.Owners;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

public sealed class OwnerTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    public static TheoryData<string, string> Endpoints => new()
    {
        { "GET", "/api/owners" },
        { "GET", "/api/owners?archived=true" },
        { "GET", "/api/owners/{id}" },
        { "POST", "/api/owners" },
        { "PUT", "/api/owners/{id}" },
        { "DELETE", "/api/owners/{id}" },
        { "POST", "/api/owners/{id}/restore" },
    };

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Endpoint_Returns401_WhenNotSignedIn(string method, string url)
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(
            new HttpMethod(method), url.Replace("{id}", "1"), await client.CsrfTokenAsync(), new { });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Endpoint_Returns403_ForAVeterinarian_AndChangesNothing(string method, string url)
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await SignedInAsync(factory, EmployeeRole.Administrator);
        var owner = await CreatedAsync(admin, Body());
        using var veterinarian = await SignedInAsync(factory, EmployeeRole.Veterinarian);
        var name = TestEmployees.UniqueName();

        using var response = await veterinarian.SendAsync(
            new HttpMethod(method),
            url.Replace("{id}", owner.Id.ToString()),
            method == "GET" ? null : new { fullName = name, phone = "555 0100" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(owner, await StoredAsync(owner.Id));
        await using var context = database.CreateContext();
        Assert.False(await context.Owners.AnyAsync(o => o.FullName == name));
    }

    [Fact]
    public async Task Owner_IsCreatedViewedAndListed()
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await SignedInAsync(factory, EmployeeRole.Administrator);
        var name = TestEmployees.UniqueName();

        using var response = await admin.SendAsync(
            HttpMethod.Post,
            "/api/owners",
            new { fullName = $"  {name} ", phone = " +995 (32) 2-10.20 ", email = " client@example.org " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<OwnerDetails>())!;
        Assert.Equal($"/api/owners/{created.Id}", response.Headers.Location!.OriginalString);
        Assert.Equal(new OwnerDetails(created.Id, name, "+995 (32) 2-10.20", "client@example.org", null), created);
        Assert.Equal(created, await ViewedAsync(admin, created.Id));
        Assert.Contains(created, await ListedAsync(admin, archived: false));
        Assert.DoesNotContain(created, await ListedAsync(admin, archived: true));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Email_IsOptional(string? email)
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await SignedInAsync(factory, EmployeeRole.Administrator);

        var created = await CreatedAsync(admin, new { fullName = "No Email", phone = "555 0100", email });

        Assert.Null(created.Email);
    }

    [Fact]
    public async Task PhoneAndEmail_NeedNotBeUnique()
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await SignedInAsync(factory, EmployeeRole.Administrator);
        var body = new { fullName = "Household", phone = "555 0199", email = "shared@example.org" };

        var first = await CreatedAsync(admin, body);
        var second = await CreatedAsync(admin, body);

        Assert.NotEqual(first.Id, second.Id);
    }

    public static TheoryData<string, string?, string?, string?> InvalidOwners => new()
    {
        { "FullName", "   ", "555 0100", null },
        { "FullName", new string('n', 201), "555 0100", null },
        { "Phone", "Name", null, null },
        { "Phone", "Name", "  ", null },
        { "Phone", "Name", "1234", null },
        { "Phone", "Name", "1234567890123456", null },
        { "Phone", "Name", "555-CALL-ME", null },
        { "Phone", "Name", "55+5 0100", null },
        { "Phone", "Name", "5550100" + new string('-', 26), null },
        { "Email", "Name", "555 0100", "not-an-address" },
        { "Email", "Name", "555 0100", new string('e', 250) + "@x.org" },
    };

    [Theory]
    [MemberData(nameof(InvalidOwners))]
    public async Task InvalidOwner_IsRejectedWithTheField_AndNothingIsStored(
        string field, string? fullName, string? phone, string? email)
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await SignedInAsync(factory, EmployeeRole.Administrator);
        var existing = await CreatedAsync(admin, Body());
        var before = await CountAsync();

        using var created = await admin.SendAsync(HttpMethod.Post, "/api/owners", new { fullName, phone, email });
        using var updated = await admin.SendAsync(
            HttpMethod.Put, $"/api/owners/{existing.Id}", new { fullName, phone, email });

        foreach (var response in new[] { created, updated })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Contains(field, problem.GetProperty("errors").EnumerateObject().Select(p => p.Name));
        }

        Assert.Equal(before, await CountAsync());
        Assert.Equal(existing, await StoredAsync(existing.Id));
    }

    [Fact]
    public async Task Update_ChangesTheAttributes_ButNotTheArchiveState()
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await SignedInAsync(factory, EmployeeRole.Administrator);
        var created = await CreatedAsync(admin, Body());

        using var response = await admin.SendAsync(
            HttpMethod.Put,
            $"/api/owners/{created.Id}",
            new { fullName = "Renamed", phone = "555 0123", email = "", archivedAt = DateTimeOffset.UtcNow });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new OwnerDetails(created.Id, "Renamed", "555 0123", null, null), await StoredAsync(created.Id));
    }

    [Fact]
    public async Task Delete_ArchivesTheOwner_AndKeepsTheRecord()
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await SignedInAsync(factory, EmployeeRole.Administrator);
        var created = await CreatedAsync(admin, Body());
        var start = DateTimeOffset.UtcNow;

        using var response = await admin.SendAsync(HttpMethod.Delete, $"/api/owners/{created.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var archived = (await response.Content.ReadFromJsonAsync<OwnerDetails>())!;
        Assert.InRange(archived.ArchivedAt!.Value, start, DateTimeOffset.UtcNow);
        // The row is still there with its data; only the archive time was added.
        Assert.Equal(created with { ArchivedAt = archived.ArchivedAt }, await StoredAsync(created.Id));
        Assert.Equal(archived, await ViewedAsync(admin, created.Id));
        Assert.DoesNotContain(await ListedAsync(admin, archived: false), o => o.Id == created.Id);
        Assert.Contains(archived, await ListedAsync(admin, archived: true));

        using var again = await admin.SendAsync(HttpMethod.Delete, $"/api/owners/{created.Id}");

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(archived, await StoredAsync(created.Id));
    }

    [Fact]
    public async Task ArchivedOwner_CannotBeChanged_UntilRestored()
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await SignedInAsync(factory, EmployeeRole.Administrator);
        var created = await CreatedAsync(admin, Body());
        var url = $"/api/owners/{created.Id}";
        using var _ = await admin.SendAsync(HttpMethod.Delete, url);
        var archived = await StoredAsync(created.Id);

        using var refused = await admin.SendAsync(HttpMethod.Put, url, Body("While archived"));

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal(archived, await StoredAsync(created.Id));

        using var restored = await admin.SendAsync(HttpMethod.Post, $"{url}/restore");
        using var restoredAgain = await admin.SendAsync(HttpMethod.Post, $"{url}/restore");

        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        Assert.Equal(HttpStatusCode.OK, restoredAgain.StatusCode);
        Assert.Equal(created, await StoredAsync(created.Id));
        Assert.Contains(created, await ListedAsync(admin, archived: false));
        using var changed = await admin.SendAsync(HttpMethod.Put, url, Body("After restoring"));
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("PUT", "")]
    [InlineData("DELETE", "")]
    [InlineData("POST", "/restore")]
    public async Task UnknownOwner_Returns404(string method, string suffix)
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await SignedInAsync(factory, EmployeeRole.Administrator);

        using var response = await admin.SendAsync(
            new HttpMethod(method), $"/api/owners/999999{suffix}", method == "GET" ? null : Body());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task PhoneIndex_IsCreatedByTheMigrations()
    {
        await using var context = database.CreateContext();

        var indexed = await context.Database
            .SqlQuery<string>($"""
                SELECT c.[name] AS [Value]
                FROM sys.indexes i
                JOIN sys.index_columns ic ON ic.[object_id] = i.[object_id] AND ic.index_id = i.index_id
                JOIN sys.columns c ON c.[object_id] = ic.[object_id] AND c.column_id = ic.column_id
                WHERE i.[object_id] = OBJECT_ID(N'Owners') AND i.is_primary_key = 0
                """)
            .ToListAsync();

        Assert.Equal(["Phone"], indexed);
    }

    private static object Body(string fullName = "Client") => new { fullName, phone = "555 0100" };

    private async Task<SignedInClient> SignedInAsync(ClinicApiFactory factory, EmployeeRole role) =>
        await SignedInClient.CreateAsync(factory, await database.AddAccountAsync(role));

    private static async Task<OwnerDetails> CreatedAsync(SignedInClient admin, object body)
    {
        using var response = await admin.SendAsync(HttpMethod.Post, "/api/owners", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OwnerDetails>())!;
    }

    private static async Task<OwnerDetails> ViewedAsync(SignedInClient admin, int id) =>
        (await admin.Http.GetFromJsonAsync<OwnerDetails>($"/api/owners/{id}"))!;

    private static async Task<List<OwnerDetails>> ListedAsync(SignedInClient admin, bool archived) =>
        (await admin.Http.GetFromJsonAsync<List<OwnerDetails>>($"/api/owners?archived={archived}"))!;

    private async Task<OwnerDetails> StoredAsync(int id)
    {
        await using var context = database.CreateContext();
        var owner = await context.Owners.SingleAsync(o => o.Id == id);
        return new OwnerDetails(owner.Id, owner.FullName, owner.Phone, owner.Email, owner.ArchivedAt);
    }

    private async Task<int> CountAsync()
    {
        await using var context = database.CreateContext();
        return await context.Owners.CountAsync();
    }
}
