using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinaryClinic.Api.Application.Authentication;
using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Application.Employees;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Presentation.Security;

namespace VeterinaryClinic.Api.Presentation;

public class EmployeeRequest
{
    [Required, MaxLength(Employee.FullNameMaxLength)]
    public string FullName { get; set; } = string.Empty;

    [Required, AllowedValues(Roles.Administrator, Roles.Veterinarian)]
    public string Role { get; set; } = string.Empty;

    [MaxLength(Employee.SpecializationMaxLength)]
    public string? Specialization { get; set; }

    [Range(
        typeof(decimal), "1", "5",
        ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? Rating { get; set; }

    public EmployeeData ToData() => new(FullName, Enum.Parse<EmployeeRole>(Role), Specialization, Rating);
}

public sealed class AccountRequest
{
    [Required, MaxLength(UserAccount.UserNameMaxLength)]
    public string UserName { get; set; } = string.Empty;

    [Required, MaxLength(AuthenticationSettings.MaximumPasswordLength)]
    public string Password { get; set; } = string.Empty;

    public AccountData ToData() => new(UserName, Password);
}

public sealed class CreateEmployeeRequest : EmployeeRequest
{
    /// <summary>Left out for an employee who does not sign in.</summary>
    public AccountRequest? Account { get; set; }
}

public sealed class PasswordResetRequest
{
    [Required, MaxLength(AuthenticationSettings.MaximumPasswordLength)]
    public string Password { get; set; } = string.Empty;
}

public sealed record EmployeeResponse(
    int Id,
    string FullName,
    string Role,
    string? Specialization,
    decimal? Rating,
    bool IsActive,
    string? UserName)
{
    public static EmployeeResponse From(EmployeeDetails e) =>
        new(e.Id, e.FullName, e.Role.ToString(), e.Specialization, e.Rating, e.IsActive, e.UserName);
}

[ApiController]
[Route("api/employees")]
[Authorize(Roles = Roles.Administrator)]
public sealed class EmployeesController(IEmployeeService employees) : ControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<EmployeeResponse>> ListAsync(CancellationToken cancellationToken) =>
        (await employees.ListAsync(cancellationToken)).Select(EmployeeResponse.From);

    [HttpGet("doctors")]
    public Task<IReadOnlyList<Doctor>> ListDoctorsAsync(CancellationToken cancellationToken) =>
        employees.ListDoctorsAsync(cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<EmployeeResponse>> GetAsync(int id, CancellationToken cancellationToken) =>
        await employees.FindAsync(id, cancellationToken) is { } employee
            ? EmployeeResponse.From(employee)
            : NotFound();

    [HttpPost]
    public async Task<ActionResult<EmployeeResponse>> CreateAsync(
        CreateEmployeeRequest request, CancellationToken cancellationToken)
    {
        var result = await employees.CreateAsync(request.ToData(), request.Account?.ToData(), cancellationToken);
        // Here the password is a field of the nested account.
        return result.Failure is { } failure
            ? this.Refused(failure.Field == "Password" ? failure with { Field = "Account.Password" } : failure)
            : Created($"/api/employees/{result.Employee!.Id}", EmployeeResponse.From(result.Employee));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<EmployeeResponse>> UpdateAsync(
        int id, EmployeeRequest request, CancellationToken cancellationToken) =>
        Respond(await employees.UpdateAsync(id, request.ToData(), ActingAccountId, cancellationToken));

    [HttpPost("{id:int}/activate")]
    public async Task<ActionResult<EmployeeResponse>> ActivateAsync(int id, CancellationToken cancellationToken) =>
        Respond(await employees.SetActiveAsync(id, true, ActingAccountId, cancellationToken));

    [HttpPost("{id:int}/deactivate")]
    public async Task<ActionResult<EmployeeResponse>> DeactivateAsync(int id, CancellationToken cancellationToken) =>
        Respond(await employees.SetActiveAsync(id, false, ActingAccountId, cancellationToken));

    [HttpPost("{id:int}/account")]
    public async Task<ActionResult<EmployeeResponse>> CreateAccountAsync(
        int id, AccountRequest request, CancellationToken cancellationToken) =>
        Respond(await employees.CreateAccountAsync(id, request.ToData(), cancellationToken));

    [HttpPut("{id:int}/account/password")]
    public async Task<IActionResult> ResetPasswordAsync(
        int id, PasswordResetRequest request, CancellationToken cancellationToken)
    {
        var failure = await employees.ResetPasswordAsync(
            id, request.Password, User.FindSessionId()!.Value, cancellationToken);
        return failure is null ? NoContent() : this.Refused(failure);
    }

    private int ActingAccountId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private ActionResult<EmployeeResponse> Respond(EmployeeResult result) =>
        result.Failure is { } failure ? this.Refused(failure) : EmployeeResponse.From(result.Employee!);
}
