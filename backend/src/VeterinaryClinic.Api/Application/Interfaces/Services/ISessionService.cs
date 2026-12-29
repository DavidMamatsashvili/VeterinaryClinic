using VeterinaryClinic.Api.Application.Authentication;

namespace VeterinaryClinic.Api.Application.Interfaces.Services;

/// <summary>Starts, checks and ends server-side sessions.</summary>
public interface ISessionService
{
    /// <param name="previousSessionId">
    /// The session the caller already holds, which the new one replaces. It is ended only when sign-in succeeds.
    /// </param>
    /// <returns>The new session, or null when the credentials are wrong or the employee is deactivated.</returns>
    Task<SignInResult?> SignInAsync(
        string userName, string password, Guid? previousSessionId, CancellationToken cancellationToken);

    /// <returns>The session's user, or null when the session has ended or expired.</returns>
    Task<SessionUser?> FindUserAsync(Guid sessionId, CancellationToken cancellationToken);

    Task EndAsync(Guid sessionId, CancellationToken cancellationToken);
}
