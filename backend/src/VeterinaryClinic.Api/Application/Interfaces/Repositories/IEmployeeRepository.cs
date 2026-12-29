using VeterinaryClinic.Api.Application.Employees;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Interfaces.Repositories;

public interface IEmployeeRepository
{
    /// <summary>All employees, ordered by name.</summary>
    Task<IReadOnlyList<EmployeeDetails>> ListDetailsAsync(CancellationToken cancellationToken);

    Task<EmployeeDetails?> FindDetailsAsync(int id, CancellationToken cancellationToken);

    /// <summary>The active employees with a role, ordered by name.</summary>
    Task<IReadOnlyList<Doctor>> ListActiveByRoleAsync(EmployeeRole role, CancellationToken cancellationToken);

    /// <summary>The employee, tracked so that the unit of work saves changes to it.</summary>
    Task<Employee?> FindAsync(int id, CancellationToken cancellationToken);

    void Add(Employee employee);

    /// <summary>
    /// Makes changes to who is an active administrator wait for each other. Call it inside a transaction,
    /// before reading what the change depends on; the next caller waits until that transaction ends.
    /// </summary>
    /// <returns>False when another change holds the lock for too long; do not make the change then.</returns>
    Task<bool> TryLockAdministratorChangesAsync(CancellationToken cancellationToken);
}
