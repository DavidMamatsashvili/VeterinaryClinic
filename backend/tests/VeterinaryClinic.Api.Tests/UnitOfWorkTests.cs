using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Tests.Infrastructure;

namespace VeterinaryClinic.Api.Tests;

/// <summary>The persistence behaviour services rely on, resolved through dependency injection.</summary>
public sealed class UnitOfWorkTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    [Fact]
    public async Task TrySaveChanges_SavesNothing_WhenAUniqueValueIsTaken()
    {
        var existing = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var accounts = scope.ServiceProvider.GetRequiredService<IUserAccountRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var name = TestEmployees.UniqueName();
        accounts.Add(new UserAccount
        {
            UserName = existing.UserName,
            Employee = new Employee { FullName = name, Role = EmployeeRole.Veterinarian },
        });

        var saved = await unitOfWork.TrySaveChangesAsync(CancellationToken.None);
        await unitOfWork.SaveChangesAsync(CancellationToken.None); // Nothing is left pending.

        Assert.False(saved);
        await using var context = database.CreateContext();
        Assert.False(await context.Employees.AnyAsync(e => e.FullName == name));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Transaction_KeepsChangesOfSeveralRepositoriesOnlyWhenCommitted(bool commit)
    {
        var account = await database.AddAccountAsync(EmployeeRole.Veterinarian);
        using var factory = new ClinicApiFactory(database.ConnectionString);
        using var client = factory.CreateClient();
        await client.SignInAndCopyCookieAsync(account);
        var name = TestEmployees.UniqueName();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await using var transaction = await unitOfWork.BeginTransactionAsync(CancellationToken.None);
            scope.ServiceProvider.GetRequiredService<IEmployeeRepository>()
                .Add(new Employee { FullName = name, Role = EmployeeRole.Veterinarian });
            await unitOfWork.SaveChangesAsync(CancellationToken.None);
            await scope.ServiceProvider.GetRequiredService<IUserSessionRepository>()
                .DeleteByAccountAsync(account.Id, Guid.Empty, CancellationToken.None);
            if (commit)
            {
                await transaction.CommitAsync(CancellationToken.None);
            }
        }

        await using var context = database.CreateContext();
        Assert.Equal(commit, await context.Employees.AnyAsync(e => e.FullName == name));
        Assert.Equal(!commit, await context.UserSessions.AnyAsync(s => s.UserAccountId == account.Id));
    }

    [Fact]
    public async Task AdministratorLock_IsRefusedOutsideATransaction()
    {
        using var factory = new ClinicApiFactory(database.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var employees = scope.ServiceProvider.GetRequiredService<IEmployeeRepository>();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => employees.TryLockAdministratorChangesAsync(CancellationToken.None));
    }
}
