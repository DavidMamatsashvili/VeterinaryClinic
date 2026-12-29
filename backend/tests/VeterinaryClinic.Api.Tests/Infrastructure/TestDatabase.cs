using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Infrastructure.Persistence;

namespace VeterinaryClinic.Api.Tests.Infrastructure;

/// <summary>A migrated throwaway database on the configured server. The development database is never touched.</summary>
public sealed class TestDatabase : IAsyncLifetime, IAsyncDisposable
{
    public string ConnectionString { get; } = new SqlConnectionStringBuilder(ConfiguredConnectionString())
    {
        InitialCatalog = $"VeterinaryClinic_Tests_{Guid.NewGuid():N}",
    }.ConnectionString;

    /// <summary>
    /// Reads the server to use the way the application does in development, but without starting the
    /// application, which would connect to the development database.
    /// </summary>
    public static string ConfiguredConnectionString() =>
        new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.Development.json")
            .AddUserSecrets(typeof(Program).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build()
            .GetConnectionString("DefaultConnection")!;

    public static async Task<TestDatabase> CreateAsync()
    {
        var database = new TestDatabase();
        await database.InitializeAsync();
        return database;
    }

    public ClinicDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<ClinicDbContext>().UseSqlServer(ConnectionString).Options);

    /// <summary>Adds an employee with an account. The password is generated, so none is written in the code.</summary>
    public async Task<TestAccount> AddAccountAsync(EmployeeRole role)
    {
        var userName = $"user-{Guid.NewGuid():N}";
        var password = NewPassword();
        var account = new UserAccount
        {
            UserName = userName,
            Employee = new Employee { FullName = $"Test {role}", Role = role },
        };
        account.PasswordHash = new PasswordHasher<UserAccount>().HashPassword(account, password);

        await using var context = CreateContext();
        context.UserAccounts.Add(account);
        await context.SaveChangesAsync();

        return new TestAccount(account.Id, userName, password);
    }

    public static string NewPassword() => $"pw-{Guid.NewGuid():N}";

    public async Task InitializeAsync()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync() => await DisposeAsync();

    public async ValueTask DisposeAsync()
    {
        await using var context = CreateContext();
        await context.Database.EnsureDeletedAsync();
    }
}

public sealed record TestAccount(int Id, string UserName, string Password);
