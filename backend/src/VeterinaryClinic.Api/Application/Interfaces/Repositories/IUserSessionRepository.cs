using VeterinaryClinic.Api.Application.Authentication;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Interfaces.Repositories;

/// <summary>Server-side sessions. The delete methods take effect immediately, without the unit of work.</summary>
public interface IUserSessionRepository
{
    void Add(UserSession session);

    /// <returns>The user of a session that has not expired and whose employee is active, otherwise null.</returns>
    Task<SessionUser?> FindActiveUserAsync(Guid sessionId, DateTimeOffset now, CancellationToken cancellationToken);

    Task DeleteAsync(Guid sessionId, CancellationToken cancellationToken);

    Task DeleteExpiredAsync(int accountId, DateTimeOffset now, CancellationToken cancellationToken);

    Task DeleteByAccountAsync(int accountId, Guid exceptSessionId, CancellationToken cancellationToken);

    Task DeleteByEmployeeAsync(int employeeId, CancellationToken cancellationToken);
}
