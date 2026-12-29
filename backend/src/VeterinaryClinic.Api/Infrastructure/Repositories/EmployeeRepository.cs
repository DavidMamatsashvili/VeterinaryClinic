
using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Application.Employees;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Infrastructure.Persistence;

namespace VeterinaryClinic.Api.Infrastructure.Repositories;

public sealed class EmployeeRepository(ClinicDbContext database) : IEmployeeRepository
{
    /// <summary>Name of the SQL Server application lock that serializes administrator changes.</summary>
    public const string AdministratorLock = "VeterinaryClinic.Administrators";

    public async Task<IReadOnlyList<EmployeeDetails>> ListDetailsAsync(CancellationToken cancellationToken) =>
        await Details(database.Employees.OrderBy(e => e.FullName).ThenBy(e => e.Id)).ToListAsync(cancellationToken);

    public Task<EmployeeDetails?> FindDetailsAsync(int id, CancellationToken cancellationToken) =>
        Details(database.Employees.Where(e => e.Id == id)).SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Doctor>> ListActiveByRoleAsync(
        EmployeeRole role, CancellationToken cancellationToken) =>
        await database.Employees
            .Where(e => e.IsActive && e.Role == role)
            .OrderBy(e => e.FullName)
            .ThenBy(e => e.Id)
            .Select(e => new Doctor(e.Id, e.FullName, e.Specialization))
            .ToListAsync(cancellationToken);

    public Task<Employee?> FindAsync(int id, CancellationToken cancellationToken) =>
        database.Employees.SingleOrDefaultAsync(e => e.Id == id, cancellationToken);

    public void Add(Employee employee) => database.Employees.Add(employee);

    public Task<bool> TryLockAdministratorChangesAsync(CancellationToken cancellationToken) =>
        DatabaseLock.TryAcquireAsync(database, AdministratorLock, cancellationToken);

    private IQueryable<EmployeeDetails> Details(IQueryable<Employee> employees) =>
        employees.Select(e => new EmployeeDetails(
            e.Id,
            e.FullName,
            e.Role,
            e.Specialization,
            e.Rating,
            e.IsActive,
            database.UserAccounts.Where(a => a.EmployeeId == e.Id).Select(a => a.UserName).FirstOrDefault()));
}
