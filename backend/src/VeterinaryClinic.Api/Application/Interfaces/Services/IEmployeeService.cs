using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Application.Employees;

namespace VeterinaryClinic.Api.Application.Interfaces.Services;

/// <summary>
/// Manages employees and their accounts. Employees are never physically removed; they are deactivated.
/// </summary>
public interface IEmployeeService
{
    Task<IReadOnlyList<EmployeeDetails>> ListAsync(CancellationToken cancellationToken);

    Task<EmployeeDetails?> FindAsync(int id, CancellationToken cancellationToken);

    /// <summary>The employees who may be selected as an appointment's doctor.</summary>
    Task<IReadOnlyList<Doctor>> ListDoctorsAsync(CancellationToken cancellationToken);

    Task<EmployeeResult> CreateAsync(EmployeeData data, AccountData? account, CancellationToken cancellationToken);

    Task<EmployeeResult> UpdateAsync(
        int id, EmployeeData data, int actingAccountId, CancellationToken cancellationToken);

    Task<EmployeeResult> SetActiveAsync(
        int id, bool isActive, int actingAccountId, CancellationToken cancellationToken);

    Task<EmployeeResult> CreateAccountAsync(int id, AccountData data, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces the password and ends the account's sessions, except the one making the request.
    /// </summary>
    /// <returns>Null on success.</returns>
    Task<Failure?> ResetPasswordAsync(
        int id, string password, Guid currentSessionId, CancellationToken cancellationToken);
}
