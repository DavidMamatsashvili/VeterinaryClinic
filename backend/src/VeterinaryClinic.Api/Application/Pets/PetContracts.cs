using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Pets;

public sealed record PetOwner(int Id, string FullName, bool IsArchived);

public sealed record WeightEntry(int Id, DateOnly MeasuredOn, decimal Kilograms, int? AppointmentId = null);

public sealed record PetDetails(
    int Id,
    string Name,
    PetSpecies Species,
    PetSex Sex,
    string? Breed,
    DateOnly? DateOfBirth,
    string? Coloring,
    string? ChipNumber,
    DateTimeOffset? ArchivedAt,
    PetOwner Owner,
    WeightEntry? CurrentWeight);

/// <summary>The editable attributes of a pet. The owner is not one of them.</summary>
public sealed record PetData(
    string Name,
    PetSpecies Species,
    PetSex Sex,
    string? Breed,
    DateOnly? DateOfBirth,
    string? Coloring,
    string? ChipNumber);

/// <summary>Either the pet after a change, or why nothing changed.</summary>
public sealed record PetResult(PetDetails? Pet, Failure? Failure)
{
    public static implicit operator PetResult(Failure failure) => new(null, failure);
}
