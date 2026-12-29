using System.Data.Common;
using System.Net;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Infrastructure.Persistence;
using VeterinaryClinic.Api.Infrastructure.Repositories;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

/// <summary>
/// SQL Server reports a refused application lock only through a return value, so a change must check it.
/// A session with a LOCK_TIMEOUT gives up on a held lock that way, without raising an error.
/// </summary>
public sealed class AdministratorLockTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private const string GiveUpQuickly = "SET LOCK_TIMEOUT 100";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Lock_IsGranted_WhenFree_AndReleasedWithTheTransaction(bool commit)
    {
        await using var first = database.CreateContext();
        await using var firstTransaction = await first.Database.BeginTransactionAsync();
        Assert.True(await TryLockAsync(first));
        await using var second = await ImpatientContextAsync();

        await using (await second.Database.BeginTransactionAsync())
        {
            Assert.False(await TryLockAsync(second));
        }

        await (commit ? firstTransaction.CommitAsync() : firstTransaction.RollbackAsync());

        await using (await second.Database.BeginTransactionAsync())
        {
            Assert.True(await TryLockAsync(second));
        }
    }

    [Fact]
    public async Task Lock_IsNotGranted_WhenSqlServerRefusesIt()
    {
        await using var holder = database.CreateContext();
        await using var held = await holder.Database.BeginTransactionAsync();
        Assert.True(await TryLockAsync(holder));
        await using var context = await ImpatientContextAsync();
        await using var transaction = await context.Database.BeginTransactionAsync();

        Assert.False(await TryLockAsync(context));
    }

    [Theory]
    [InlineData("deactivate")]
    [InlineData("demote")]
    public async Task AdministratorChange_Fails_AndChangesNothing_WhenTheLockIsNotGranted(string change)
    {
        var acting = await database.AddAccountAsync(EmployeeRole.Administrator);
        var target = await database.AddAccountAsync(EmployeeRole.Administrator);
        var targetId = await database.EmployeeIdAsync(target);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var impatient = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.ConfigureDbContext<ClinicDbContext>(
                options => options.AddInterceptors(new OnConnectionOpened(GiveUpQuickly)))));
        using var admin = await SignedInClient.CreateAsync(impatient, acting);
        using var targetClient = impatient.CreateClient();
        var targetCookie = await targetClient.SignInAndCopyCookieAsync(target);
        Task<HttpResponseMessage> Change() => change == "deactivate"
            ? admin.DeactivateAsync(targetId)
            : admin.SendAsync(HttpMethod.Put, $"/api/employees/{targetId}", TestEmployees.Body("Demoted"));

        await using var holder = database.CreateContext();
        await using var held = await holder.Database.BeginTransactionAsync();
        Assert.True(await TryLockAsync(holder));

        using var refused = await Change();

        await AssertConflictAsync(refused);
        var unchanged = await admin.GetEmployeeAsync(targetId);
        Assert.True(unchanged.IsActive);
        Assert.Equal(Roles.Administrator, unchanged.Role);
        Assert.Equal(HttpStatusCode.OK, await impatient.GetWithCookieAsync(targetCookie));

        await held.RollbackAsync();
        using var allowed = await Change();
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    public async Task RefusedLock_LeavesNoTransactionOpen()
    {
        var acting = await database.AddAccountAsync(EmployeeRole.Administrator);
        var targetId = await database.EmployeeIdAsync(await database.AddAccountAsync(EmployeeRole.Veterinarian));
        using var factory = new ClinicApiFactory(database.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ClinicDbContext>();
        await context.Database.OpenConnectionAsync();
        await context.Database.ExecuteSqlRawAsync(GiveUpQuickly);
        await using var holder = database.CreateContext();
        await using var held = await holder.Database.BeginTransactionAsync();
        Assert.True(await TryLockAsync(holder));
        var service = scope.ServiceProvider.GetRequiredService<IEmployeeService>();

        var result = await service.SetActiveAsync(targetId, false, acting.Id, CancellationToken.None);

        Assert.Equal(FailureKind.Conflict, result.Failure?.Kind);
        Assert.Null(context.Database.CurrentTransaction);
    }

    // The other way a wait ends: the client's command timeout, which raises an error by itself.
    [Fact]
    public async Task AdministratorChange_Fails_WhenTheWaitForTheLockTimesOut()
    {
        var acting = await database.AddAccountAsync(EmployeeRole.Administrator);
        var targetId = await database.EmployeeIdAsync(await database.AddAccountAsync(EmployeeRole.Veterinarian));
        var connection = new SqlConnectionStringBuilder(database.ConnectionString) { CommandTimeout = 2 };
        using var factory = new ClinicApiFactory(connection.ConnectionString);
        using var admin = await SignedInClient.CreateAsync(factory, acting);
        await using var holder = database.CreateContext();
        await using var held = await holder.Database.BeginTransactionAsync();
        Assert.True(await TryLockAsync(holder));

        using var response = await admin.DeactivateAsync(targetId);

        await AssertConflictAsync(response);
        Assert.True((await admin.GetEmployeeAsync(targetId)).IsActive);
    }

    private static Task<bool> TryLockAsync(ClinicDbContext context) =>
        new EmployeeRepository(context).TryLockAdministratorChangesAsync(CancellationToken.None);

    private static async Task AssertConflictAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Another administrator change is in progress", await response.Content.ReadAsStringAsync());
    }

    /// <summary>A context whose connection gives up on a held lock almost at once.</summary>
    private async Task<ClinicDbContext> ImpatientContextAsync()
    {
        var context = database.CreateContext();
        await context.Database.OpenConnectionAsync();
        await context.Database.ExecuteSqlRawAsync(GiveUpQuickly);
        return context;
    }

    private sealed class OnConnectionOpened(string sql) : DbConnectionInterceptor
    {
        public override async Task ConnectionOpenedAsync(
            DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }
}
