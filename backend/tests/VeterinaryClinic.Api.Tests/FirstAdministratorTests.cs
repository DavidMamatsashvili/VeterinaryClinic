using System.Net;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

public sealed class FirstAdministratorTests
{
    private readonly string _password = TestDatabase.NewPassword();

    [Fact]
    public async Task ConfiguredAdministrator_IsCreatedAndCanSignIn()
    {
        await using var database = await TestDatabase.CreateAsync();
        using var factory = CreateFactory(database, "First.Admin");
        using var client = factory.CreateClient();

        using var response = await client.SignInAsync("first.admin", _password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var context = database.CreateContext();
        var account = await context.UserAccounts.Include(a => a.Employee).SingleAsync();
        Assert.Equal("first.admin", account.UserName);
        Assert.Equal("First Administrator", account.Employee.FullName);
        Assert.Equal(EmployeeRole.Administrator, account.Employee.Role);
    }

    [Theory]
    [InlineData("first.admin")]
    [InlineData("other.admin")]
    public async Task Administrator_IsNotCreatedAgain_OnLaterStarts(string userNameOnSecondStart)
    {
        await using var database = await TestDatabase.CreateAsync();
        using (var first = CreateFactory(database, "first.admin"))
        {
            first.CreateClient().Dispose();
        }

        using var second = CreateFactory(database, userNameOnSecondStart);
        second.CreateClient().Dispose();

        await using var context = database.CreateContext();
        Assert.Equal("first.admin", (await context.UserAccounts.SingleAsync()).UserName);
        Assert.Equal(1, await context.Employees.CountAsync());
    }

    [Fact]
    public async Task ExistingAdministrator_MakesUnusableSettingsIrrelevant()
    {
        await using var database = await TestDatabase.CreateAsync();
        await database.AddAccountAsync(EmployeeRole.Administrator);
        using var factory = new ClinicApiFactory(database.ConnectionString) { AdministratorPassword = "short" };

        factory.CreateClient().Dispose();

        await using var context = database.CreateContext();
        Assert.Equal(1, await context.UserAccounts.CountAsync());
    }

    [Fact]
    public async Task Administrator_IsCreated_WhenOnlyOtherRolesHaveAccounts()
    {
        await using var database = await TestDatabase.CreateAsync();
        await database.AddAccountAsync(EmployeeRole.Veterinarian);
        using var factory = CreateFactory(database, "first.admin");

        factory.CreateClient().Dispose();

        await using var context = database.CreateContext();
        Assert.Equal(1, await context.UserAccounts.CountAsync(a => a.Employee.Role == EmployeeRole.Administrator));
    }

    [Fact]
    public async Task WithoutSettings_ApplicationStartsAndCreatesNothing()
    {
        await using var database = await TestDatabase.CreateAsync();
        var logs = new CapturingLoggerProvider();
        using var factory = new ClinicApiFactory(database.ConnectionString) { Logs = logs };

        factory.CreateClient().Dispose();

        await using var context = database.CreateContext();
        Assert.Equal(0, await context.UserAccounts.CountAsync());
        Assert.Equal(0, await context.Employees.CountAsync());
        Assert.Contains(logs.Entries, e => e.Contains("No administrator account exists"));
    }

    [Theory]
    [InlineData("first.admin", "", "First Administrator")]
    [InlineData("", "a-long-enough-placeholder", "First Administrator")]
    [InlineData("first.admin", "a-long-enough-placeholder", "")]
    public async Task IncompleteSettings_StopTheStart(string userName, string password, string fullName)
    {
        await using var database = await TestDatabase.CreateAsync();
        using var factory = new ClinicApiFactory(database.ConnectionString)
        {
            AdministratorUserName = userName,
            AdministratorPassword = password,
            AdministratorFullName = fullName,
        };

        var error = Assert.ThrowsAny<InvalidOperationException>(() => factory.CreateClient());

        Assert.Contains("Set all of FirstAdministrator:UserName", error.Message);
        await using var context = database.CreateContext();
        Assert.Equal(0, await context.UserAccounts.CountAsync());
    }

    [Theory]
    [InlineData(11)]
    [InlineData(129)]
    public async Task PasswordOfUnacceptableLength_StopsTheStartWithoutRevealingIt(int length)
    {
        await using var database = await TestDatabase.CreateAsync();
        var password = new string('q', length);
        using var factory = new ClinicApiFactory(database.ConnectionString)
        {
            AdministratorUserName = "first.admin",
            AdministratorPassword = password,
            AdministratorFullName = "First Administrator",
        };

        var error = Assert.ThrowsAny<InvalidOperationException>(() => factory.CreateClient());

        Assert.Contains("12 to 128 characters", error.Message);
        Assert.DoesNotContain(password, error.ToString());
        await using var context = database.CreateContext();
        Assert.Equal(0, await context.UserAccounts.CountAsync());
    }

    [Fact]
    public async Task UserNameOfAnotherAccount_StopsTheStartWithoutChangingIt()
    {
        await using var database = await TestDatabase.CreateAsync();
        var veterinarian = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        using var factory = CreateFactory(database, veterinarian.UserName);

        var error = Assert.ThrowsAny<InvalidOperationException>(() => factory.CreateClient());

        Assert.Contains("not an administrator", error.Message);
        await using var context = database.CreateContext();
        var account = await context.UserAccounts.Include(a => a.Employee).SingleAsync();
        Assert.Equal(EmployeeRole.Veterinarian, account.Employee.Role);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WithoutAUsableDatabase_ApplicationStillStarts(bool unreachable)
    {
        // Either nothing listens on port 1, or the database has not been created yet.
        var connection = new SqlConnectionStringBuilder(new TestDatabase().ConnectionString);
        if (unreachable)
        {
            connection.DataSource = "tcp:127.0.0.1,1";
            connection.ConnectTimeout = 2;
        }

        var logs = new CapturingLoggerProvider();
        using var factory = new ClinicApiFactory(connection.ConnectionString)
        {
            Logs = logs,
            AdministratorUserName = "first.admin",
            AdministratorPassword = _password,
            AdministratorFullName = "First Administrator",
        };
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/auth/csrf-token");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(logs.Entries, e => e.Contains("First administrator not checked"));
    }

    private ClinicApiFactory CreateFactory(TestDatabase database, string userName) =>
        new(database.ConnectionString)
        {
            AdministratorUserName = userName,
            AdministratorPassword = _password,
            AdministratorFullName = "First Administrator",
        };
}
