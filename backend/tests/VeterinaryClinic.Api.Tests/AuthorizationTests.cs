using System.Net;
using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

public sealed class AuthorizationTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    [Theory]
    [InlineData("GET", "/api/auth/me")]
    [InlineData("POST", "/api/auth/sign-out")]
    [InlineData("GET", "/api/test-probe/administrator")]
    [InlineData("GET", "/api/test-probe/veterinarian")]
    [InlineData("GET", "/api/test-probe/undeclared")]
    [InlineData("POST", "/api/test-probe/write")]
    public async Task ProtectedEndpoint_Returns401_WhenNotSignedIn(string method, string url)
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var client = factory.CreateClient();

        using var withoutToken = await client.SendAsync(new HttpMethod(method), url, csrfToken: null);
        using var withToken = await client.SendAsync(new HttpMethod(method), url, await client.CsrfTokenAsync());

        Assert.Equal(HttpStatusCode.Unauthorized, withoutToken.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, withToken.StatusCode);
    }

    [Theory]
    [InlineData(EmployeeRole.Administrator, "/api/test-probe/administrator", HttpStatusCode.OK)]
    [InlineData(EmployeeRole.Administrator, "/api/test-probe/veterinarian", HttpStatusCode.Forbidden)]
    [InlineData(EmployeeRole.Administrator, "/api/test-probe/undeclared", HttpStatusCode.OK)]
    [InlineData(EmployeeRole.Administrator, "/api/auth/me", HttpStatusCode.OK)]
    [InlineData(EmployeeRole.Veterinarian, "/api/test-probe/administrator", HttpStatusCode.Forbidden)]
    [InlineData(EmployeeRole.Veterinarian, "/api/test-probe/veterinarian", HttpStatusCode.OK)]
    [InlineData(EmployeeRole.Veterinarian, "/api/test-probe/undeclared", HttpStatusCode.OK)]
    [InlineData(EmployeeRole.Veterinarian, "/api/auth/me", HttpStatusCode.OK)]
    public async Task Role_DecidesAccess(EmployeeRole role, string url, HttpStatusCode expected)
    {
        var account = await database.AddAccountAsync(role);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var client = factory.CreateClient();
        await client.SignInAndCopyCookieAsync(account);

        using var response = await client.GetAsync(url);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task WrongRole_Returns403_OnStateChangingRequest()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var client = factory.CreateClient();
        await client.SignInAndCopyCookieAsync(account);

        using var response = await client.SendAsync(
            HttpMethod.Post, "/api/test-probe/write", await client.CsrfTokenAsync());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task RoleChange_AppliesToAnExistingSession()
    {
        var account = await database.AddAccountAsync(EmployeeRole.Administrator);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var client = factory.CreateClient();
        await client.SignInAndCopyCookieAsync(account);

        await using (var context = database.CreateContext())
        {
            var stored = await context.UserAccounts.Include(a => a.Employee).SingleAsync(a => a.Id == account.Id);
            stored.Employee.Role = EmployeeRole.Veterinarian;
            await context.SaveChangesAsync();
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/test-probe/administrator")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/test-probe/veterinarian")).StatusCode);
    }
}
