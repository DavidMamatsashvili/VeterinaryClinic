using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Application.Authentication;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Infrastructure.Persistence;

namespace VeterinaryClinic.Api.Infrastructure.Repositories;

public sealed class UserSessionRepository(ClinicDbContext database) : IUserSessionRepository
{
    public void Add(UserSession session) => database.UserSessions.Add(session);

    public Task<SessionUser?> FindActiveUserAsync(
        Guid sessionId, DateTimeOffset now, CancellationToken cancellationToken) =>
        database.UserSessions
            .Where(s => s.Id == sessionId && s.ExpiresAt > now && s.UserAccount.Employee.IsActive)
            .Select(s => new SessionUser(
                s.UserAccount.Id,
                s.UserAccount.EmployeeId,
                s.UserAccount.UserName,
                s.UserAccount.Employee.FullName,
                s.UserAccount.Employee.Role))
            .SingleOrDefaultAsync(cancellationToken);

    public Task DeleteAsync(Guid sessionId, CancellationToken cancellationToken) =>
        database.UserSessions.Where(s => s.Id == sessionId).ExecuteDeleteAsync(cancellationToken);

    public Task DeleteExpiredAsync(int accountId, DateTimeOffset now, CancellationToken cancellationToken) =>
        database.UserSessions
            .Where(s => s.UserAccountId == accountId && s.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);

    public Task DeleteByAccountAsync(int accountId, Guid exceptSessionId, CancellationToken cancellationToken) =>
        database.UserSessions
            .Where(s => s.UserAccountId == accountId && s.Id != exceptSessionId)
            .ExecuteDeleteAsync(cancellationToken);

    public Task DeleteByEmployeeAsync(int employeeId, CancellationToken cancellationToken) =>
        database.UserSessions
            .Where(s => s.UserAccount.EmployeeId == employeeId)
            .ExecuteDeleteAsync(cancellationToken);
}
