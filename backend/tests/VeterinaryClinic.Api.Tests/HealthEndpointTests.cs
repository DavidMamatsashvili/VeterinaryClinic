using System.Net;
using Microsoft.Data.SqlClient;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

public sealed class HealthEndpointTests
{
    [Fact]
    public async Task Health_ReturnsHealthy_WhenDatabaseIsReachable()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var factory = new ClinicApiFactory(database.ConnectionString);

        using var response = await factory.CreateClient().GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Health_ReturnsUnhealthyWithoutDetails_WhenDatabaseIsUnreachable()
    {
        // Nothing listens on port 1.
        var connection = new SqlConnectionStringBuilder(TestDatabase.ConfiguredConnectionString())
        {
            DataSource = "tcp:127.0.0.1,1",
            ConnectTimeout = 2,
        };
        using var factory = new ClinicApiFactory(connection.ConnectionString);

        using var response = await factory.CreateClient().GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync());
    }
}
