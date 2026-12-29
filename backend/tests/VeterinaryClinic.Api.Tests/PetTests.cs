using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Application.Owners;
using VeterinaryClinic.Api.Application.Pets;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Presentation;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

public sealed class PetTests(TestDatabase database) : IClassFixture<TestDatabase>, IDisposable
{
    private readonly ClinicApiFactory _factory = new(database.ConnectionString);

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public void Dispose() => _factory.Dispose();

    public static TheoryData<string, string> Endpoints => new()
    {
        { "GET", "/api/owners/{owner}/pets" },
        { "GET", "/api/pets/{pet}" },
        { "POST", "/api/pets" },
        { "PUT", "/api/pets/{pet}" },
        { "POST", "/api/pets/{pet}/transfer" },
        { "DELETE", "/api/pets/{pet}" },
        { "POST", "/api/pets/{pet}/restore" },
        { "GET", "/api/pets/{pet}/weights" },
        { "POST", "/api/pets/{pet}/weights" },
    };

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Endpoint_Returns401_WhenNotSignedIn(string method, string url)
    {
        using var client = _factory.CreateClient();

        using var response = await client.SendAsync(
            new HttpMethod(method), url.Replace("{owner}", "1").Replace("{pet}", "1"),
            await client.CsrfTokenAsync(), new { });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Endpoint_Returns403_ForAVeterinarian_AndChangesNothing(string method, string url)
    {
        using var admin = await AdministratorAsync();
        var pet = await RegisteredAsync(admin);
        var other = await OwnerAsync(admin);
        using var veterinarian = await SignedInClient.CreateAsync(
            _factory, await database.AddAccountAsync(EmployeeRole.Veterinarian));
        var name = TestEmployees.UniqueName();

        // A body each writing endpoint would accept from an administrator.
        using var response = await veterinarian.SendAsync(
            new HttpMethod(method),
            url.Replace("{owner}", pet.Owner.Id.ToString()).Replace("{pet}", pet.Id.ToString()),
            method == "GET"
                ? null
                : new { ownerId = other.Id, name, species = "Cat", sex = "Male", kilograms = 5, measuredOn = Today });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(pet, await ViewedAsync(admin, pet.Id));
        await using var context = database.CreateContext();
        Assert.False(await context.Pets.AnyAsync(p => p.Name == name));
        Assert.False(await context.PetWeights.AnyAsync(w => w.PetId == pet.Id));
    }

    [Fact]
    public async Task Pet_IsRegisteredViewedAndListedUnderItsOwner()
    {
        using var admin = await AdministratorAsync();
        var owner = await OwnerAsync(admin);

        using var response = await admin.SendAsync(HttpMethod.Post, "/api/pets", new
        {
            ownerId = owner.Id,
            name = "  Rex ",
            species = "Dog",
            sex = "Male",
            breed = " Collie ",
            dateOfBirth = "2020-03-01",
            coloring = "  ",
            chipNumber = "981000000000001",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<PetResponse>())!;
        Assert.Equal($"/api/pets/{created.Id}", response.Headers.Location!.OriginalString);
        Assert.Equal(
            new PetResponse(
                created.Id, "Rex", "Dog", "Male", "Collie", new DateOnly(2020, 3, 1), null, "981000000000001", null,
                new PetOwner(owner.Id, owner.FullName, false), null),
            created);
        Assert.Equal(created, await ViewedAsync(admin, created.Id));
        Assert.Equal([created], await ListedAsync(admin, owner.Id));
        Assert.Empty(await ListedAsync(admin, owner.Id, archived: true));
    }

    public static TheoryData<string, string> InvalidAttributes => new()
    {
        { "Name", """{"name":"  "}""" },
        { "Name", $$"""{"name":"{{new string('n', 101)}}"}""" },
        { "Species", """{"species":"Horse"}""" },
        { "Species", """{"species":"1"}""" },
        { "Sex", """{"sex":""}""" },
        { "Breed", $$"""{"breed":"{{new string('b', 101)}}"}""" },
        { "Coloring", $$"""{"coloring":"{{new string('c', 101)}}"}""" },
        { "ChipNumber", $$"""{"chipNumber":"{{new string('1', 51)}}"}""" },
        { "DateOfBirth", $$"""{"dateOfBirth":"{{DateTime.Now.AddDays(2):yyyy-MM-dd}}"}""" },
    };

    [Theory]
    [MemberData(nameof(InvalidAttributes))]
    public async Task InvalidPet_IsRejectedWithTheField_AndNothingIsStored(string field, string overrides)
    {
        using var admin = await AdministratorAsync();
        var existing = await RegisteredAsync(admin);
        var body = new Dictionary<string, object?>
        {
            ["ownerId"] = existing.Owner.Id,
            ["name"] = "Valid",
            ["species"] = "Cat",
            ["sex"] = "Female",
        };
        foreach (var (key, value) in JsonSerializer.Deserialize<Dictionary<string, string>>(overrides)!)
        {
            body[key] = value;
        }

        using var created = await admin.SendAsync(HttpMethod.Post, "/api/pets", body);
        using var updated = await admin.SendAsync(HttpMethod.Put, $"/api/pets/{existing.Id}", body);

        await AssertInvalidAsync(created, field);
        await AssertInvalidAsync(updated, field);
        Assert.Equal([existing], await ListedAsync(admin, existing.Owner.Id));
        Assert.Equal(existing, await ViewedAsync(admin, existing.Id));
    }

    [Fact]
    public async Task Registration_NeedsAnExistingActiveOwner()
    {
        using var admin = await AdministratorAsync();
        var archived = await OwnerAsync(admin);
        await ArchiveOwnerAsync(admin, archived.Id);
        var body = new { name = "Stray", species = "Cat", sex = "Unknown" };

        using var missing = await admin.SendAsync(HttpMethod.Post, "/api/pets", body);
        using var unknown = await admin.SendAsync(
            HttpMethod.Post, "/api/pets", new { ownerId = 999999, body.name, body.species, body.sex });
        using var toArchived = await admin.SendAsync(
            HttpMethod.Post, "/api/pets", new { ownerId = archived.Id, body.name, body.species, body.sex });

        await AssertInvalidAsync(missing, "OwnerId");
        await AssertInvalidAsync(unknown, "OwnerId");
        Assert.Equal(HttpStatusCode.Conflict, toArchived.StatusCode);
        Assert.Empty(await ListedAsync(admin, archived.Id));
    }

    [Fact]
    public async Task Update_ChangesTheAttributes_ButNeverTheOwnerOrArchiveState()
    {
        using var admin = await AdministratorAsync();
        var pet = await RegisteredAsync(admin);
        var other = await OwnerAsync(admin);

        using var response = await admin.SendAsync(HttpMethod.Put, $"/api/pets/{pet.Id}", new
        {
            name = "Renamed",
            species = "Other",
            sex = "Female",
            ownerId = other.Id,
            archivedAt = DateTimeOffset.UtcNow,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            pet with { Name = "Renamed", Species = "Other", Sex = "Female" }, await ViewedAsync(admin, pet.Id));
    }

    [Fact]
    public async Task ArchivedPet_IsKeptAndReadOnly_UntilRestored()
    {
        using var admin = await AdministratorAsync();
        var pet = await RegisteredAsync(admin);
        var url = $"/api/pets/{pet.Id}";
        await AddWeightAsync(admin, pet.Id, 4.5m, Today);
        pet = await ViewedAsync(admin, pet.Id);
        var other = await OwnerAsync(admin);

        using var deleted = await admin.SendAsync(HttpMethod.Delete, url);
        using var deletedAgain = await admin.SendAsync(HttpMethod.Delete, url);

        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        var archived = (await deleted.Content.ReadFromJsonAsync<PetResponse>())!;
        Assert.NotNull(archived.ArchivedAt);
        Assert.Equal(archived, await deletedAgain.Content.ReadFromJsonAsync<PetResponse>());
        Assert.Equal(pet with { ArchivedAt = archived.ArchivedAt }, archived);
        Assert.Empty(await ListedAsync(admin, pet.Owner.Id));
        Assert.Equal([archived], await ListedAsync(admin, pet.Owner.Id, archived: true));
        Assert.Single(await WeightsAsync(admin, pet.Id));

        using var update = await admin.SendAsync(HttpMethod.Put, url, new { name = "X", species = "Cat", sex = "Male" });
        using var transfer = await admin.SendAsync(HttpMethod.Post, $"{url}/transfer", new { ownerId = other.Id });
        using var weigh = await admin.SendAsync(
            HttpMethod.Post, $"{url}/weights", new { kilograms = 9, measuredOn = Today });

        Assert.All([update, transfer, weigh], r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        Assert.Equal(archived, await ViewedAsync(admin, pet.Id));
        Assert.Single(await WeightsAsync(admin, pet.Id));

        using var restored = await admin.SendAsync(HttpMethod.Post, $"{url}/restore");

        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        Assert.Equal(pet, await ViewedAsync(admin, pet.Id));
        Assert.Equal([pet], await ListedAsync(admin, pet.Owner.Id));
    }

    [Fact]
    public async Task ArchivingAndRestoringAnOwner_LeavesTheirPetsUntouched()
    {
        using var admin = await AdministratorAsync();
        var pet = await RegisteredAsync(admin);

        await ArchiveOwnerAsync(admin, pet.Owner.Id);

        var whileArchived = await ViewedAsync(admin, pet.Id);
        Assert.Equal(pet with { Owner = pet.Owner with { IsArchived = true } }, whileArchived);
        Assert.Equal([whileArchived], await ListedAsync(admin, pet.Owner.Id));
        // The pet itself is not archived, so its record can still be maintained.
        await AddWeightAsync(admin, pet.Id, 3, Today);
        using var _ = await admin.SendAsync(HttpMethod.Post, $"/api/owners/{pet.Owner.Id}/restore");
        Assert.False((await ViewedAsync(admin, pet.Id)).Owner.IsArchived);
    }

    [Fact]
    public async Task Transfer_MovesThePetAndItsHistory_EvenFromAnArchivedOwner()
    {
        using var admin = await AdministratorAsync();
        var pet = await RegisteredAsync(admin);
        var previous = pet.Owner.Id;
        await AddWeightAsync(admin, pet.Id, 4.2m, Today.AddDays(-30));
        var history = await WeightsAsync(admin, pet.Id);
        await ArchiveOwnerAsync(admin, previous);
        var next = await OwnerAsync(admin);

        using var response = await admin.SendAsync(
            HttpMethod.Post, $"/api/pets/{pet.Id}/transfer", new { ownerId = next.Id });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var moved = await ViewedAsync(admin, pet.Id);
        Assert.Equal(new PetOwner(next.Id, next.FullName, false), moved.Owner);
        Assert.Equal(history, await WeightsAsync(admin, pet.Id));
        Assert.Empty(await ListedAsync(admin, previous));
        Assert.Equal([moved], await ListedAsync(admin, next.Id));
    }

    [Fact]
    public async Task Transfer_IsRefused_ToAnArchivedOrUnknownOwner()
    {
        using var admin = await AdministratorAsync();
        var pet = await RegisteredAsync(admin);
        var archived = await OwnerAsync(admin);
        await ArchiveOwnerAsync(admin, archived.Id);
        var url = $"/api/pets/{pet.Id}/transfer";

        using var toArchived = await admin.SendAsync(HttpMethod.Post, url, new { ownerId = archived.Id });
        using var toUnknown = await admin.SendAsync(HttpMethod.Post, url, new { ownerId = 999999 });
        using var toNobody = await admin.SendAsync(HttpMethod.Post, url, new { });
        using var toTheSame = await admin.SendAsync(HttpMethod.Post, url, new { ownerId = pet.Owner.Id });

        Assert.Equal(HttpStatusCode.Conflict, toArchived.StatusCode);
        await AssertInvalidAsync(toUnknown, "OwnerId");
        await AssertInvalidAsync(toNobody, "OwnerId");
        Assert.Equal(HttpStatusCode.OK, toTheSame.StatusCode);
        Assert.Equal(pet, await ViewedAsync(admin, pet.Id));
    }

    [Fact]
    public async Task WeightHistory_KeepsEveryEntry_AndShowsTheLatestAsCurrent()
    {
        using var admin = await AdministratorAsync();
        var pet = await RegisteredAsync(admin);

        await AddWeightAsync(admin, pet.Id, 5.000m, Today.AddDays(-10));
        await AddWeightAsync(admin, pet.Id, 6.125m, Today);
        // Entered later but measured earlier, and then a correction for the same day.
        await AddWeightAsync(admin, pet.Id, 4.000m, Today.AddDays(-40));
        await AddWeightAsync(admin, pet.Id, 6.250m, Today);

        var history = await WeightsAsync(admin, pet.Id);
        Assert.Equal([6.250m, 6.125m, 5m, 4m], history.Select(w => w.Kilograms));
        Assert.Equal(
            [Today, Today, Today.AddDays(-10), Today.AddDays(-40)], history.Select(w => w.MeasuredOn));
        Assert.Equal(history[0], (await ViewedAsync(admin, pet.Id)).CurrentWeight);
    }

    [Theory]
    [InlineData("Kilograms", "0", 0)]
    [InlineData("Kilograms", "-1", 0)]
    [InlineData("Kilograms", "2000.001", 0)]
    [InlineData("Kilograms", "1.0005", 0)]
    [InlineData("Kilograms", null, 0)]
    [InlineData("MeasuredOn", "5", 2)]
    [InlineData("MeasuredOn", "5", -4000)]
    public async Task InvalidWeight_IsRejected_AndNotRecorded(string field, string? kilograms, int daysFromToday)
    {
        using var admin = await AdministratorAsync();
        var pet = await RegisteredAsync(admin, dateOfBirth: Today.AddYears(-10));

        using var response = await admin.SendAsync(
            HttpMethod.Post,
            $"/api/pets/{pet.Id}/weights",
            new
            {
                kilograms = kilograms is null ? (decimal?)null : decimal.Parse(kilograms, CultureInfo.InvariantCulture),
                measuredOn = Today.AddDays(daysFromToday),
            });

        await AssertInvalidAsync(response, field);
        Assert.Empty(await WeightsAsync(admin, pet.Id));
    }

    [Fact]
    public async Task DateOfBirth_CannotMoveAfterARecordedWeight()
    {
        using var admin = await AdministratorAsync();
        var pet = await RegisteredAsync(admin);
        await AddWeightAsync(admin, pet.Id, 5, Today.AddDays(-20));
        object Born(DateOnly on) => new { name = pet.Name, species = pet.Species, sex = pet.Sex, dateOfBirth = on };

        using var after = await admin.SendAsync(HttpMethod.Put, $"/api/pets/{pet.Id}", Born(Today.AddDays(-19)));
        using var sameDay = await admin.SendAsync(HttpMethod.Put, $"/api/pets/{pet.Id}", Born(Today.AddDays(-20)));

        await AssertInvalidAsync(after, "DateOfBirth");
        Assert.Equal(HttpStatusCode.OK, sameDay.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/owners/999999/pets")]
    [InlineData("GET", "/api/pets/999999")]
    [InlineData("PUT", "/api/pets/999999")]
    [InlineData("POST", "/api/pets/999999/transfer")]
    [InlineData("DELETE", "/api/pets/999999")]
    [InlineData("POST", "/api/pets/999999/restore")]
    [InlineData("GET", "/api/pets/999999/weights")]
    [InlineData("POST", "/api/pets/999999/weights")]
    public async Task UnknownRecord_Returns404(string method, string url)
    {
        using var admin = await AdministratorAsync();

        using var response = await admin.SendAsync(
            new HttpMethod(method), url,
            method == "GET"
                ? null
                : new { ownerId = 1, name = "N", species = "Cat", sex = "Male", kilograms = 1, measuredOn = Today });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("Owners")]
    [InlineData("Pets")]
    public async Task Database_RefusesToRemoveARecordThatHistoryDependsOn(string table)
    {
        using var admin = await AdministratorAsync();
        var pet = await RegisteredAsync(admin);
        await AddWeightAsync(admin, pet.Id, 5, Today);
        await using var context = database.CreateContext();

        var removal = table == "Owners"
            ? context.Owners.Where(o => o.Id == pet.Owner.Id).ExecuteDeleteAsync()
            : context.Pets.Where(p => p.Id == pet.Id).ExecuteDeleteAsync();

        await Assert.ThrowsAsync<SqlException>(() => removal);
        Assert.Single(await WeightsAsync(admin, pet.Id));
    }

    [Fact]
    public async Task ChipNumberAndNameIndexes_AreCreatedByTheMigrations()
    {
        await using var context = database.CreateContext();

        var indexed = await context.Database
            .SqlQuery<string>($"""
                SELECT c.[name] AS [Value]
                FROM sys.indexes i
                JOIN sys.index_columns ic ON ic.[object_id] = i.[object_id] AND ic.index_id = i.index_id
                JOIN sys.columns c ON c.[object_id] = ic.[object_id] AND c.column_id = ic.column_id
                WHERE i.[object_id] = OBJECT_ID(N'Pets') AND i.is_primary_key = 0
                """)
            .ToListAsync();

        Assert.Contains("Name", indexed);
        Assert.Contains("ChipNumber", indexed);
    }

    private async Task<SignedInClient> AdministratorAsync() =>
        await SignedInClient.CreateAsync(_factory, await database.AddAccountAsync(EmployeeRole.Administrator));

    private static async Task<OwnerDetails> OwnerAsync(SignedInClient admin)
    {
        using var response = await admin.SendAsync(
            HttpMethod.Post, "/api/owners", new { fullName = TestEmployees.UniqueName(), phone = "555 0100" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OwnerDetails>())!;
    }

    private static async Task ArchiveOwnerAsync(SignedInClient admin, int id)
    {
        using var response = await admin.SendAsync(HttpMethod.Delete, $"/api/owners/{id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<PetResponse> RegisteredAsync(SignedInClient admin, DateOnly? dateOfBirth = null)
    {
        var owner = await OwnerAsync(admin);
        using var response = await admin.SendAsync(
            HttpMethod.Post, "/api/pets",
            new { ownerId = owner.Id, name = "Milo", species = "Cat", sex = "Male", dateOfBirth });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PetResponse>())!;
    }

    private static async Task<PetResponse> ViewedAsync(SignedInClient admin, int id) =>
        (await admin.Http.GetFromJsonAsync<PetResponse>($"/api/pets/{id}"))!;

    private static async Task<List<PetResponse>> ListedAsync(SignedInClient admin, int ownerId, bool archived = false) =>
        (await admin.Http.GetFromJsonAsync<List<PetResponse>>($"/api/owners/{ownerId}/pets?archived={archived}"))!;

    private static async Task AddWeightAsync(SignedInClient admin, int petId, decimal kilograms, DateOnly measuredOn)
    {
        using var response = await admin.SendAsync(
            HttpMethod.Post, $"/api/pets/{petId}/weights", new { kilograms, measuredOn });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static async Task<List<WeightEntry>> WeightsAsync(SignedInClient admin, int petId) =>
        (await admin.Http.GetFromJsonAsync<List<WeightEntry>>($"/api/pets/{petId}/weights"))!;

    private static async Task AssertInvalidAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(field, problem.GetProperty("errors").EnumerateObject().Select(p => p.Name));
    }
}
