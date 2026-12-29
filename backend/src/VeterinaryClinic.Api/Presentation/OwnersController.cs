using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Application.Owners;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Presentation;

public sealed class OwnerRequest
{
    // 5 to 15 digits, with an optional leading + and the usual separators.
    private const string PhonePattern = @"^(?=(?:[^0-9]*[0-9]){5,15}[^0-9]*$)\+?[0-9 ().-]+$";

    private string _phone = string.Empty;
    private string? _email;

    [Required, MaxLength(Owner.FullNameMaxLength)]
    public string FullName { get; set; } = string.Empty;

    // Trimmed before validation, so that surrounding spaces do not decide the outcome.
    [Required, MaxLength(Owner.PhoneMaxLength)]
    [RegularExpression(PhonePattern, ErrorMessage = "Phone must have 5 to 15 digits and may use spaces, +, ( ) . -")]
    public string Phone
    {
        get => _phone;
        set => _phone = value?.Trim() ?? string.Empty;
    }

    // A blank email means none.
    [MaxLength(Owner.EmailMaxLength), EmailAddress]
    public string? Email
    {
        get => _email;
        set => _email = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    public OwnerData ToData() => new(FullName, Phone, Email);
}

[ApiController]
[Route("api/owners")]
[Authorize(Roles = Roles.Administrator)]
public sealed class OwnersController(IOwnerService owners) : ControllerBase
{
    /// <summary>The active owners, or with <c>archived=true</c> the archived ones.</summary>
    [HttpGet]
    public Task<IReadOnlyList<OwnerDetails>> ListAsync(
        [FromQuery] bool archived, CancellationToken cancellationToken) =>
        owners.ListAsync(archived, cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<OwnerDetails>> GetAsync(int id, CancellationToken cancellationToken) =>
        await owners.FindAsync(id, cancellationToken) is { } owner ? owner : NotFound();

    [HttpPost]
    public async Task<ActionResult<OwnerDetails>> CreateAsync(
        OwnerRequest request, CancellationToken cancellationToken)
    {
        var result = await owners.CreateAsync(request.ToData(), cancellationToken);
        return result.Failure is { } failure
            ? this.Refused(failure)
            : Created($"/api/owners/{result.Owner!.Id}", result.Owner);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<OwnerDetails>> UpdateAsync(
        int id, OwnerRequest request, CancellationToken cancellationToken) =>
        Respond(await owners.UpdateAsync(id, request.ToData(), cancellationToken));

    /// <summary>Archives the owner. Nothing is removed.</summary>
    [HttpDelete("{id:int}")]
    public async Task<ActionResult<OwnerDetails>> ArchiveAsync(int id, CancellationToken cancellationToken) =>
        Respond(await owners.ArchiveAsync(id, cancellationToken));

    [HttpPost("{id:int}/restore")]
    public async Task<ActionResult<OwnerDetails>> RestoreAsync(int id, CancellationToken cancellationToken) =>
        Respond(await owners.RestoreAsync(id, cancellationToken));

    private ActionResult<OwnerDetails> Respond(OwnerResult result) =>
        result.Failure is { } failure ? this.Refused(failure) : result.Owner!;
}
