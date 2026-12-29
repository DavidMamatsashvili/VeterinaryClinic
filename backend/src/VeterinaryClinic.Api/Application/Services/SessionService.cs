using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using VeterinaryClinic.Api.Application.Authentication;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;
using SignInResult = VeterinaryClinic.Api.Application.Authentication.SignInResult;

namespace VeterinaryClinic.Api.Application.Services;

public sealed class SessionService(
    IUserAccountRepository accounts,
    IUserSessionRepository sessions,
    IUnitOfWork unitOfWork,
    IPasswordHasher<UserAccount> passwordHasher,
    IOptions<AuthenticationSettings> settings,
    TimeProvider timeProvider) : ISessionService
{
    // Verified against when the user name is unknown, so that both failures cost the same work.
    private static string? _decoyHash;

    public async Task<SignInResult?> SignInAsync(
        string userName, string password, Guid? previousSessionId, CancellationToken cancellationToken)
    {
        var normalized = UserAccount.NormalizeUserName(userName);
        var account = await accounts.FindByUserNameAsync(normalized, cancellationToken);

        if (account is null)
        {
            var decoy = new UserAccount { UserName = normalized };
            _decoyHash ??= passwordHasher.HashPassword(decoy, Guid.NewGuid().ToString("N"));
            passwordHasher.VerifyHashedPassword(decoy, _decoyHash, password);
            return null;
        }

        var verifiedHash = account.PasswordHash;
        var verification = passwordHasher.VerifyHashedPassword(account, verifiedHash, password);
        // Checked after the password, so that a deactivated account answers like a wrong password.
        // A locked account answers like a wrong password, also to the right one.
        if (account.LockedUntil > timeProvider.GetUtcNow() || !account.Employee.IsActive)
        {
            return null;
        }

        if (verification == PasswordVerificationResult.Failed)
        {
            await accounts.RecordFailedSignInAsync(
                account.Id,
                settings.Value.MaxFailedSignIns,
                timeProvider.GetUtcNow() + settings.Value.LockoutDuration,
                cancellationToken);
            return null;
        }

        if (account.FailedSignIns > 0 || account.LockedUntil is not null)
        {
            await accounts.ClearFailedSignInsAsync(account.Id, cancellationToken);
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            var rehashed = passwordHasher.HashPassword(account, password);
            // Conditional, so that it cannot overwrite a password reset made in the meantime.
            await accounts.ReplacePasswordHashAsync(account.Id, verifiedHash, rehashed, cancellationToken);
            verifiedHash = rehashed;
        }

        var now = timeProvider.GetUtcNow();
        await sessions.DeleteExpiredAsync(account.Id, now, cancellationToken);

        var session = new UserSession
        {
            Id = Guid.NewGuid(),
            UserAccountId = account.Id,
            CreatedAt = now,
            ExpiresAt = now + settings.Value.SessionLifetime,
        };
        sessions.Add(session);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // A password reset or deactivation may have happened while the password was being checked, too
        // early to end this session. Looking again after storing it closes that gap.
        if (!await accounts.IsActiveWithPasswordHashAsync(account.Id, verifiedHash, cancellationToken))
        {
            await EndAsync(session.Id, cancellationToken);
            return null;
        }

        // The browser is about to overwrite its cookie, so end the session the old one pointed to.
        if (previousSessionId is { } previous)
        {
            await EndAsync(previous, cancellationToken);
        }

        return new SignInResult(
            session.Id,
            new SessionUser(
                account.Id, account.EmployeeId, account.UserName, account.Employee.FullName, account.Employee.Role));
    }

    public Task<SessionUser?> FindUserAsync(Guid sessionId, CancellationToken cancellationToken) =>
        sessions.FindActiveUserAsync(sessionId, timeProvider.GetUtcNow(), cancellationToken);

    public Task EndAsync(Guid sessionId, CancellationToken cancellationToken) =>
        sessions.DeleteAsync(sessionId, cancellationToken);
}
