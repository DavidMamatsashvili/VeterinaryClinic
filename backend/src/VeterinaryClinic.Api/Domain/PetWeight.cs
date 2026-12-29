namespace VeterinaryClinic.Api.Domain;

/// <summary>One entry of a pet's weight history. Entries are added, never changed or removed.</summary>
public sealed class PetWeight
{
    public const int KilogramsPrecision = 7;
    public const int KilogramsScale = 3;

    public const decimal MaximumKilograms = 2000;

    public int Id { get; set; }

    public int PetId { get; set; }

    public Pet Pet { get; set; } = null!;

    /// <summary>The visit at which the pet was weighed, if it was at one.</summary>
    public int? AppointmentId { get; set; }

    public required decimal Kilograms { get; set; }

    public required DateOnly MeasuredOn { get; set; }
}
