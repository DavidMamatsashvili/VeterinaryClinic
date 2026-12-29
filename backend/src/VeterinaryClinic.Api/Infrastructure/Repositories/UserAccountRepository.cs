using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Infrastructure.Persistence;

namespace VeterinaryClinic.Api.Infrastructure.Repositories;

public sealed class UserAccountRepository(ClinicDbContext database) : IUserAccountRepository
{
    public Task<UserAccount?> FindByUserNameAsync(string userName, CancellationToken cancellationToken) =>
        database.UserAccounts
            .Include(a => a.Employee)
            .SingleOrDefaultAsync(a => a.UserName == userName, cancellationToken);

    public Task<UserAccount?> FindByEmployeeIdAsync(int employeeId, CancellationToken cancellationToken) =>
        database.UserAccounts.SingleOrDefaultAsync(a => a.EmployeeId == employeeId, cancellationToken);

    public Task<bool> UserNameExistsAsync(string userName, CancellationToken cancellationToken) =>
        database.UserAccounts.AnyAsync(a => a.UserName == userName, cancellationToken);

    public Task<bool> EmployeeHasAccountAsync(int employeeId, CancellationToken cancellationToken) =>
        database.UserAccounts.AnyAsync(a => a.EmployeeId == employeeId, cancellationToken);

    public Task<bool> BelongsToEmployeeAsync(int accountId, int employeeId, CancellationToken cancellationToken) =>
        database.UserAccounts.AnyAsync(a => a.Id == accountId && a.EmployeeId == employeeId, cancellationToken);

    public Task<bool> ExistsWithRoleAsync(EmployeeRole role, CancellationToken cancellationToken) =>
        database.UserAccounts.AnyAsync(a => a.Employee.Role == role, cancellationToken);

    public Task<bool> ExistsActiveWithRoleAsync(EmployeeRole role, CancellationToken cancellationToken) =>
        database.UserAccounts.AnyAsync(a => a.Employee.IsActive && a.Employee.Role == role, cancellationToken);

    public Task<bool> IsActiveWithPasswordHashAsync(
        int accountId, string passwordHash, CancellationToken cancellationToken) =>
        database.UserAccounts.AnyAsync(
            a => a.Id == accountId && a.PasswordHash == passwordHash && a.Employee.IsActive, cancellationToken);

    public Task ReplacePasswordHashAsync(
        int accountId, string expectedHash, string newHash, CancellationToken cancellationToken) =>
        database.UserAccounts
            .Where(a => a.Id == accountId && a.PasswordHash == expectedHash)
            .ExecuteUpdateAsync(a => a.SetProperty(x => x.PasswordHash, newHash), cancellationToken);

    public void Add(UserAccount account) => database.UserAccounts.Add(account);

    public async Task RecordFailedSignInAsync(
        int accountId, int limit, DateTimeOffset lockUntil, CancellationToken cancellationToken)
    {
        // Counted in the database, so that simultaneous guesses are not lost.
        await database.UserAccounts
            .Where(a => a.Id == accountId)
            .ExecuteUpdateAsync(a => a.SetProperty(x => x.FailedSignIns, x => x.FailedSignIns + 1), cancellationToken);
        await database.UserAccounts
            .Where(a => a.Id == accountId && a.FailedSignIns >= limit)
            .ExecuteUpdateAsync(
                a => a.SetProperty(x => x.LockedUntil, lockUntil).SetProperty(x => x.FailedSignIns, 0),
                cancellationToken);
    }

    public Task ClearFailedSignInsAsync(int accountId, CancellationToken cancellationToken) =>
        database.UserAccounts
            .Where(a => a.Id == accountId)
            .ExecuteUpdateAsync(
                a => a.SetProperty(x => x.FailedSignIns, 0).SetProperty(x => x.LockedUntil, (DateTimeOffset?)null),
                cancellationToken);
}
