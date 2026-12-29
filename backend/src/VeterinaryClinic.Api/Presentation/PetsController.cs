using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Application.Pets;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Presentation;

public class PetRequest
{
    [Required, MaxLength(Pet.NameMaxLength)]
    public string Name { get; set; } = string.Empty;

    [Required, AllowedValues(nameof(PetSpecies.Dog), nameof(PetSpecies.Cat), nameof(PetSpecies.Other))]
    public string Species { get; set; } = string.Empty;

    [Required, AllowedValues(nameof(PetSex.Female), nameof(PetSex.Male), nameof(PetSex.Unknown))]
    public string Sex { get; set; } = string.Empty;

    [MaxLength(Pet.BreedMaxLength)]
    public string? Breed { get; set; }

    public DateOnly? DateOfBirth { get; set; }

    [MaxLength(Pet.ColoringMaxLength)]
    public string? Coloring { get; set; }

    [MaxLength(Pet.ChipNumberMaxLength)]
    public string? ChipNumber { get; set; }

    public PetData ToData() => new(
        Name, Enum.Parse<PetSpecies>(Species), Enum.Parse<PetSex>(Sex), Breed, DateOfBirth, Coloring, ChipNumber);
}

public sealed class RegisterPetRequest : PetRequest
{
    [Required]
    public int? OwnerId { get; set; }
}

public sealed class TransferPetRequest
{
    [Required]
    public int? OwnerId { get; set; }
}

public sealed class WeightRequest
{
    [Required]
    [Range(
        typeof(decimal), "0.001", "2000",
        ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? Kilograms { get; set; }

    [Required]
    public DateOnly? MeasuredOn { get; set; }
}

public sealed record PetResponse(
    int Id,
    string Name,
    string Species,
    string Sex,
    string? Breed,
    DateOnly? DateOfBirth,
    string? Coloring,
    string? ChipNumber,
    DateTimeOffset? ArchivedAt,
    PetOwner Owner,
    WeightEntry? CurrentWeight)
{
    public static PetResponse From(PetDetails p) => new(
        p.Id, p.Name, p.Species.ToString(), p.Sex.ToString(), p.Breed, p.DateOfBirth, p.Coloring, p.ChipNumber,
        p.ArchivedAt, p.Owner, p.CurrentWeight);
}

[ApiController]
[Route("api/pets")]
[Authorize(Roles = Roles.Administrator)]
public sealed class PetsController(IPetService pets) : ControllerBase
{
    /// <summary>An owner's active pets, or with <c>archived=true</c> the archived ones.</summary>
    [HttpGet("/api/owners/{ownerId:int}/pets")]
    public async Task<ActionResult<IEnumerable<PetResponse>>> ListByOwnerAsync(
        int ownerId, [FromQuery] bool archived, CancellationToken cancellationToken) =>
        await pets.ListByOwnerAsync(ownerId, archived, cancellationToken) is { } list
            ? Ok(list.Select(PetResponse.From))
            : NotFound();


    [HttpPost]
    public async Task<ActionResult<PetResponse>> RegisterAsync(
        RegisterPetRequest request, CancellationToken cancellationToken)
    {
        var result = await pets.RegisterAsync(request.OwnerId!.Value, request.ToData(), cancellationToken);
        return result.Failure is { } failure
            ? this.Refused(failure)
            : Created($"/api/pets/{result.Pet!.Id}", PetResponse.From(result.Pet));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<PetResponse>> UpdateAsync(
        int id, PetRequest request, CancellationToken cancellationToken) =>
        Respond(await pets.UpdateAsync(id, request.ToData(), cancellationToken));

    [HttpPost("{id:int}/transfer")]
    public async Task<ActionResult<PetResponse>> TransferAsync(
        int id, TransferPetRequest request, CancellationToken cancellationToken) =>
        Respond(await pets.TransferAsync(id, request.OwnerId!.Value, cancellationToken));

    /// <summary>Archives the pet. Nothing is removed.</summary>
    [HttpDelete("{id:int}")]
    public async Task<ActionResult<PetResponse>> ArchiveAsync(int id, CancellationToken cancellationToken) =>
        Respond(await pets.ArchiveAsync(id, cancellationToken));

    [HttpPost("{id:int}/restore")]
    public async Task<ActionResult<PetResponse>> RestoreAsync(int id, CancellationToken cancellationToken) =>
        Respond(await pets.RestoreAsync(id, cancellationToken));


    [HttpPost("{id:int}/weights")]
    public async Task<IActionResult> AddWeightAsync(
        int id, WeightRequest request, CancellationToken cancellationToken)
    {
        var failure = await pets.AddWeightAsync(
            id, request.Kilograms!.Value, request.MeasuredOn!.Value, cancellationToken);
        return failure is null ? NoContent() : this.Refused(failure);
    }

    private ActionResult<PetResponse> Respond(PetResult result) =>
        result.Failure is { } failure ? this.Refused(failure) : PetResponse.From(result.Pet!);
}
