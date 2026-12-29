using System.Net;
using System.Net.Http.Json;
using VeterinaryClinic.Api.Application.Search;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

public sealed class SearchTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    [Fact]
    public async Task Search_FindsActiveRecordsByEachField()
    {
        int zebra, gone, pet;
        await using (var context = database.CreateContext())
        {
            var owner = new Owner { FullName = "Zebra Quill", Phone = "+995 555-77-88" };
            var archived = new Owner { FullName = "Zebra Gone", Phone = "111 11 11", ArchivedAt = DateTimeOffset.UtcNow };
            var animal = new Pet
            {
                Owner = archived,
                Name = "Biscuit",
                Species = PetSpecies.Dog,
                Sex = PetSex.Male,
                ChipNumber = "98100777",
            };
            context.AddRange(owner, archived, animal);
            await context.SaveChangesAsync();
            (zebra, gone, pet) = (owner.Id, archived.Id, animal.Id);
        }

        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var admin = await SignedInClient.CreateAsync(factory, await database.AddAccountAsync(EmployeeRole.Administrator));
        async Task<SearchResults> Find(string q) =>
            (await admin.Http.GetFromJsonAsync<SearchResults>($"/api/search?q={Uri.EscapeDataString(q)}"))!;

        Assert.Equal([zebra], (await Find("zebra q")).Owners.Select(o => o.Id));
        Assert.Equal([zebra], (await Find("5557788")).Owners.Select(o => o.Id));
        Assert.Equal([pet], (await Find("iscu")).Pets.Select(p => p.Id));
        Assert.Equal([pet], (await Find("00777")).Pets.Select(p => p.Id));
        Assert.DoesNotContain((await Find("zebra")).Owners, o => o.Id == gone);
        Assert.Empty((await Find("%")).Owners);

        using var veterinarian = await SignedInClient.CreateAsync(factory, await database.AddAccountAsync(EmployeeRole.Veterinarian));
        Assert.Equal(HttpStatusCode.Forbidden, (await veterinarian.Http.GetAsync("/api/search?q=a")).StatusCode);
    }
}
