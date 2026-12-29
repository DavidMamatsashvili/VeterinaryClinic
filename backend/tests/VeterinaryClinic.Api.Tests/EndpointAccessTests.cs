using System.Net;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

public sealed class EndpointAccessTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private static readonly string[] Anonymous = ["api/health", "api/auth/csrf-token", "api/auth/sign-in"];

    [Fact]
    public async Task EveryOtherEndpoint_Returns401_WhenNotSignedIn()
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var client = factory.CreateClient();
        var token = await client.CsrfTokenAsync();
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(e => (
                Path: e.RoutePattern.RawText!.TrimStart('/'),
                Method: e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods[0] ?? "GET"))
            .Where(e => !Anonymous.Contains(e.Path) && !e.Path.StartsWith("api/test-probe"))
            .ToList();

        Assert.True(endpoints.Count > 50);
        foreach (var (path, method) in endpoints)
        {
            var url = "/" + System.Text.RegularExpressions.Regex.Replace(
                path.Replace("{state:regex(^(activate|deactivate)$)}", "activate"), @"\{[^}]+\}", "1");
            using var response = await client.SendAsync(new HttpMethod(method), url, token);

            Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{method} {url}: {response.StatusCode}");
        }
    }

    [Theory]
    [InlineData("GET", "/api/search?q=a")]
    [InlineData("POST", "/api/medications")]
    [InlineData("PUT", "/api/services/1")]
    [InlineData("POST", "/api/appointments")]
    [InlineData("PUT", "/api/appointments/1")]
    [InlineData("PUT", "/api/appointments/1/doctor")]
    [InlineData("POST", "/api/appointments/1/rollback")]
    [InlineData("POST", "/api/appointments/1/payments")]
    [InlineData("GET", "/api/appointments/1/invoice")]
    [InlineData("GET", "/api/owners/1/history")]
    [InlineData("POST", "/api/pets/1/photos")]
    [InlineData("POST", "/api/appointments/1/correction-notes")]
    [InlineData("POST", "/api/appointments/1/payments/1/reversal")]
    public async Task AdministratorEndpoint_Returns403_ForAVeterinarian(string method, string url)
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var veterinarian = await SignedInClient.CreateAsync(
            factory, await database.AddAccountAsync(EmployeeRole.Veterinarian));

        using var response = await veterinarian.SendAsync(new HttpMethod(method), url);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
