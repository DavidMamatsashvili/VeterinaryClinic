using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using VeterinaryClinic.Api.Application.Authentication;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Services;

public sealed class FirstAdministratorSeeder(
    IDatabaseReadiness databaseReadiness,
    IUserAccountRepository accounts,
    IUnitOfWork unitOfWork,
    IPasswordHasher<UserAccount> passwordHasher,
    IOptions<FirstAdministratorSettings> firstAdministrator,
    IOptions<AuthenticationSettings> authentication,
    ILogger<FirstAdministratorSeeder> logger) : IFirstAdministratorSeeder
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        // The application still starts without a usable database, so that the health endpoint can report it.
        if (!await databaseReadiness.IsReadyAsync(cancellationToken))
        {
            logger.LogWarning(
                "First administrator not checked: the database is unreachable or not migrated. " +
                "Apply the migrations and restart.");
            return;
        }

        if (await accounts.ExistsWithRoleAsync(EmployeeRole.Administrator, cancellationToken))
        {
            return;
        }

        var settings = firstAdministrator.Value;
        if (string.IsNullOrEmpty(settings.UserName)
            && string.IsNullOrEmpty(settings.Password)
            && string.IsNullOrEmpty(settings.FullName))
        {
            logger.LogWarning(
                "No administrator account exists and FirstAdministrator is not configured, so nobody can " +
                "administer the application. See README.md.");
            return;
        }

        var account = CreateAccount(settings);

        if (await accounts.UserNameExistsAsync(account.UserName, cancellationToken))
        {
            throw new InvalidOperationException(
                "FirstAdministrator:UserName belongs to an existing account that is not an administrator.");
        }

        account.PasswordHash = passwordHasher.HashPassword(account, settings.Password!);
        accounts.Add(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Created the first administrator account.");
    }

    // Error messages name the setting and never include its value.
    private UserAccount CreateAccount(FirstAdministratorSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.UserName)
            || string.IsNullOrWhiteSpace(settings.Password)
            || string.IsNullOrWhiteSpace(settings.FullName))
        {
            throw new InvalidOperationException(
                "Set all of FirstAdministrator:UserName, FirstAdministrator:Password and FirstAdministrator:FullName.");
        }

        var userName = UserAccount.NormalizeUserName(settings.UserName);
        var fullName = settings.FullName.Trim();

        if (userName.Length > UserAccount.UserNameMaxLength)
        {
            throw new InvalidOperationException(
                $"FirstAdministrator:UserName must be at most {UserAccount.UserNameMaxLength} characters.");
        }

        if (fullName.Length > Employee.FullNameMaxLength)
        {
            throw new InvalidOperationException(
                $"FirstAdministrator:FullName must be at most {Employee.FullNameMaxLength} characters.");
        }

        if (!authentication.Value.IsAcceptablePassword(settings.Password))
        {
            throw new InvalidOperationException(
                $"FirstAdministrator:Password must be {authentication.Value.MinimumPasswordLength} to " +
                $"{AuthenticationSettings.MaximumPasswordLength} characters.");
        }

        return new UserAccount
        {
            UserName = userName,
            Employee = new Employee { FullName = fullName, Role = EmployeeRole.Administrator },
        };
    }
}
