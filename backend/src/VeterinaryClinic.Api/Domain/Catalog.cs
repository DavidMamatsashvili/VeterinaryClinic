namespace VeterinaryClinic.Api.Domain;

/// <summary>An entry of the price list. Deactivated, never removed.</summary>
public sealed class ClinicService
{
    public int Id { get; set; }

    public required string Code { get; set; }

    public required string Name { get; set; }

    public required int DurationMinutes { get; set; }

    public required decimal Price { get; set; }

    /// <summary>Performing it counts as a vaccination on the pet card.</summary>
    public bool IsVaccination { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>A medication or consumable. Deactivated, never removed.</summary>
public sealed class Medication
{
    public int Id { get; set; }

    public required string Sku { get; set; }

    public required string Name { get; set; }

    public required string DosageForm { get; set; }

    public required decimal PurchasePrice { get; set; }

    public required decimal SalePrice { get; set; }

    public bool IsActive { get; set; } = true;
}
