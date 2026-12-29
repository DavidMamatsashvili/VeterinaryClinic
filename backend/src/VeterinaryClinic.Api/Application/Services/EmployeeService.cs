using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using VeterinaryClinic.Api.Application.Authentication;
using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Application.Employees;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Services;

public sealed class EmployeeService(
    IEmployeeRepository employees,
    IUserAccountRepository accounts,
    IUserSessionRepository sessions,
    IUnitOfWork unitOfWork,
    IPasswordHasher<UserAccount> passwordHasher,
    IOptions<AuthenticationSettings> settings) : IEmployeeService
{
    private static readonly Failure EmployeeNotFound = new(FailureKind.NotFound, "Employee not found.");
    private static readonly Failure UserNameTaken = new(FailureKind.Conflict, "The user name is already taken.");
    private static readonly Failure AdministratorChangeInProgress =
        new(FailureKind.Conflict, "Another administrator change is in progress. Try again.");

    public Task<IReadOnlyList<EmployeeDetails>> ListAsync(CancellationToken cancellationToken) =>
        employees.ListDetailsAsync(cancellationToken);

    public Task<EmployeeDetails?> FindAsync(int id, CancellationToken cancellationToken) =>
        employees.FindDetailsAsync(id, cancellationToken);

    public Task<IReadOnlyList<Doctor>> ListDoctorsAsync(CancellationToken cancellationToken) =>
        employees.ListActiveByRoleAsync(EmployeeRole.Veterinarian, cancellationToken);

    public async Task<EmployeeResult> CreateAsync(
        EmployeeData data, AccountData? accountData, CancellationToken cancellationToken)
    {
        if (CheckRating(data.Rating) is { } invalidRating)
        {
            return invalidRating;
        }

        var employee = new Employee { FullName = data.FullName.Trim(), Role = data.Role };
        Apply(data, employee);

        if (accountData is null)
        {
            employees.Add(employee);
        }
        else
        {
            var (account, failure) = await NewAccountAsync(accountData, employee, cancellationToken);
            if (failure is not null)
            {
                return failure;
            }

            accounts.Add(account!);
        }

        // One save, so that the employee is not created when the account cannot be.
        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return UserNameTaken;
        }

        return await ResultAsync(employee.Id, cancellationToken);
    }

    public async Task<EmployeeResult> UpdateAsync(
        int id, EmployeeData data, int actingAccountId, CancellationToken cancellationToken)
    {
        if (CheckRating(data.Rating) is { } invalidRating)
        {
            return invalidRating;
        }

        await using var transaction = await BeginAdministratorChangeAsync(cancellationToken);
        if (transaction is null)
        {
            return AdministratorChangeInProgress;
        }

        var employee = await employees.FindAsync(id, cancellationToken);
        if (employee is null)
        {
            return EmployeeNotFound;
        }

        var roleChanges = employee.Role != data.Role;
        if (roleChanges && await accounts.BelongsToEmployeeAsync(actingAccountId, id, cancellationToken))
        {
            return new Failure(FailureKind.Conflict, "You cannot change your own role.");
        }

        var removesAdministrator = roleChanges && employee.Role == EmployeeRole.Administrator;
        Apply(data, employee);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (removesAdministrator && !await HasActiveAdministratorAsync(cancellationToken))
        {
            return LastAdministrator(); // Leaving without a commit rolls the change back.
        }

        await transaction.CommitAsync(cancellationToken);
        return await ResultAsync(id, cancellationToken);
    }

    public async Task<EmployeeResult> SetActiveAsync(
        int id, bool isActive, int actingAccountId, CancellationToken cancellationToken)
    {
        await using var transaction = await BeginAdministratorChangeAsync(cancellationToken);
        if (transaction is null)
        {
            return AdministratorChangeInProgress;
        }

        var employee = await employees.FindAsync(id, cancellationToken);
        if (employee is null)
        {
            return EmployeeNotFound;
        }

        if (!isActive && await accounts.BelongsToEmployeeAsync(actingAccountId, id, cancellationToken))
        {
            return new Failure(FailureKind.Conflict, "You cannot deactivate yourself.");
        }

        if (employee.IsActive != isActive)
        {
            employee.IsActive = isActive;
            await unitOfWork.SaveChangesAsync(cancellationToken);

            if (!isActive && employee.Role == EmployeeRole.Administrator
                && !await HasActiveAdministratorAsync(cancellationToken))
            {
                return LastAdministrator();
            }

            // Also on reactivation, so that no earlier session can come back to life.
            await sessions.DeleteByEmployeeAsync(id, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return await ResultAsync(id, cancellationToken);
    }

    public async Task<EmployeeResult> CreateAccountAsync(
        int id, AccountData data, CancellationToken cancellationToken)
    {
        var employee = await employees.FindAsync(id, cancellationToken);
        if (employee is null)
        {
            return EmployeeNotFound;
        }

        var alreadyHasAccount = new Failure(FailureKind.Conflict, "The employee already has an account.");
        if (await accounts.EmployeeHasAccountAsync(id, cancellationToken))
        {
            return alreadyHasAccount;
        }

        var (account, failure) = await NewAccountAsync(data, employee, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        accounts.Add(account!);
        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            // A concurrent request took either the name or this employee's one account.
            return await accounts.EmployeeHasAccountAsync(id, cancellationToken)
                ? alreadyHasAccount
                : UserNameTaken;
        }

        return await ResultAsync(id, cancellationToken);
    }

    public async Task<Failure?> ResetPasswordAsync(
        int id, string password, Guid currentSessionId, CancellationToken cancellationToken)
    {
        if (CheckPassword(password) is { } invalid)
        {
            return invalid;
        }

        var account = await accounts.FindByEmployeeIdAsync(id, cancellationToken);
        if (account is null)
        {
            return new Failure(FailureKind.NotFound, "The employee has no account.");
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        // The account row first: its lock holds back a sign-in that is storing a session right now.
        account.PasswordHash = passwordHasher.HashPassword(account, password);
        (account.FailedSignIns, account.LockedUntil) = (0, null);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await sessions.DeleteByAccountAsync(account.Id, currentSessionId, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return null;
    }

    private async Task<EmployeeResult> ResultAsync(int id, CancellationToken cancellationToken) =>
        new(await FindAsync(id, cancellationToken), null);

    private static void Apply(EmployeeData data, Employee employee)
    {
        employee.FullName = data.FullName.Trim();
        employee.Role = data.Role;
        employee.Specialization = string.IsNullOrWhiteSpace(data.Specialization) ? null : data.Specialization.Trim();
        employee.Rating = data.Rating;
    }

    // Refused rather than rounded, so that what is stored is what was entered.
    private static Failure? CheckRating(decimal? rating) =>
        rating is { } value && decimal.Round(value, Employee.RatingScale) != value
            ? new Failure(FailureKind.Invalid, "Rating can have at most one decimal place.", "Rating")
            : null;

    private Failure? CheckPassword(string password) =>
        settings.Value.IsAcceptablePassword(password)
            ? null
            : new Failure(
                FailureKind.Invalid,
                $"Password must be {settings.Value.MinimumPasswordLength} to " +
                $"{AuthenticationSettings.MaximumPasswordLength} characters.",
                "Password");

    private async Task<(UserAccount? Account, Failure? Failure)> NewAccountAsync(
        AccountData data, Employee employee, CancellationToken cancellationToken)
    {
        if (CheckPassword(data.Password) is { } invalid)
        {
            return (null, invalid);
        }

        var userName = UserAccount.NormalizeUserName(data.UserName);
        if (await accounts.UserNameExistsAsync(userName, cancellationToken))
        {
            return (null, UserNameTaken);
        }

        var account = new UserAccount { UserName = userName, Employee = employee };
        account.PasswordHash = passwordHasher.HashPassword(account, data.Password);
        return (account, null);
    }

    // Without the lock, two administrators removing each other at the same time would each still see the other.
    /// <returns>Null when another administrator change holds the lock.</returns>
    private async Task<ITransaction?> BeginAdministratorChangeAsync(CancellationToken cancellationToken)
    {
        var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            if (await employees.TryLockAdministratorChangesAsync(cancellationToken))
            {
                return transaction;
            }
        }
        catch
        {
            // The caller never receives the transaction, so it has to be ended here.
            await transaction.DisposeAsync();
            throw;
        }

        await transaction.DisposeAsync();
        return null;
    }

    private Task<bool> HasActiveAdministratorAsync(CancellationToken cancellationToken) =>
        accounts.ExistsActiveWithRoleAsync(EmployeeRole.Administrator, cancellationToken);

    private static Failure LastAdministrator() =>
        new(FailureKind.Conflict, "At least one active administrator with an account must remain.");
}
