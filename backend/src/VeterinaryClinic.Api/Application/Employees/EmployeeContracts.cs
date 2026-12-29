using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Employees;

/// <summary>An employee as administrators see it. It carries no password or password hash.</summary>
public sealed record EmployeeDetails(
    int Id,
    string FullName,
    EmployeeRole Role,
    string? Specialization,
    decimal? Rating,
    bool IsActive,
    string? UserName);

public sealed record Doctor(int Id, string FullName, string? Specialization);

/// <summary>The editable attributes of an employee.</summary>
public sealed record EmployeeData(string FullName, EmployeeRole Role, string? Specialization, decimal? Rating);

public sealed record AccountData(string UserName, string Password);

/// <summary>Either the employee after a change, or why nothing changed.</summary>
public sealed record EmployeeResult(EmployeeDetails? Employee, Failure? Failure)
{
    public static implicit operator EmployeeResult(Failure failure) => new(null, failure);
}
