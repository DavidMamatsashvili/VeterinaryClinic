using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Interfaces.Repositories;

/// <summary>Sign-in accounts. User names are given normalized.</summary>
public interface IUserAccountRepository
{
    /// <summary>The account with its employee, tracked.</summary>
    Task<UserAccount?> FindByUserNameAsync(string userName, CancellationToken cancellationToken);

    /// <summary>The employee's account, tracked.</summary>
    Task<UserAccount?> FindByEmployeeIdAsync(int employeeId, CancellationToken cancellationToken);

    Task<bool> UserNameExistsAsync(string userName, CancellationToken cancellationToken);

    Task<bool> EmployeeHasAccountAsync(int employeeId, CancellationToken cancellationToken);

    Task<bool> BelongsToEmployeeAsync(int accountId, int employeeId, CancellationToken cancellationToken);

    /// <summary>Whether any account, active or not, belongs to an employee with the role.</summary>
    Task<bool> ExistsWithRoleAsync(EmployeeRole role, CancellationToken cancellationToken);

    Task<bool> ExistsActiveWithRoleAsync(EmployeeRole role, CancellationToken cancellationToken);

    /// <summary>Whether the account still has this password hash and its employee is active.</summary>
    Task<bool> IsActiveWithPasswordHashAsync(
        int accountId, string passwordHash, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces the hash only if it is still the expected one. Takes effect immediately, without the unit of work.
    /// </summary>
    Task ReplacePasswordHashAsync(
        int accountId, string expectedHash, string newHash, CancellationToken cancellationToken);

    void Add(UserAccount account);

    /// <summary>Counts a wrong password and locks the account at the limit. Takes effect immediately.</summary>
    Task RecordFailedSignInAsync(
        int accountId, int limit, DateTimeOffset lockUntil, CancellationToken cancellationToken);

    /// <summary>Forgets earlier wrong passwords. Takes effect immediately.</summary>
    Task ClearFailedSignInsAsync(int accountId, CancellationToken cancellationToken);
}
