namespace VeterinaryClinic.Api.Domain;

public enum PetSpecies
{
    Dog = 1,
    Cat = 2,
    Other = 3,
}

public enum PetSex
{
    Female = 1,
    Male = 2,
    Unknown = 3,
}

/// <summary>
/// A patient. It has exactly one owner, changed only by a transfer. A pet is archived, never removed, so that
/// its medical history stays intact.
/// </summary>
public sealed class Pet
{
    public const int NameMaxLength = 100;
    public const int BreedMaxLength = 100;
    public const int ColoringMaxLength = 100;
    public const int ChipNumberMaxLength = 50;

    public int Id { get; set; }

    public int OwnerId { get; set; }

    public Owner Owner { get; set; } = null!;

    public required string Name { get; set; }

    public required PetSpecies Species { get; set; }

    public required PetSex Sex { get; set; }

    public string? Breed { get; set; }

    public DateOnly? DateOfBirth { get; set; }

    public string? Coloring { get; set; }

    /// <summary>Chip or tattoo number.</summary>
    public string? ChipNumber { get; set; }

    /// <summary>When the pet was archived, or null while it is active.</summary>
    public DateTimeOffset? ArchivedAt { get; set; }
}
