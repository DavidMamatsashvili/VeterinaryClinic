namespace VeterinaryClinic.Api.Domain;

/// <summary>
/// A client of the clinic. Owners have no accounts. An owner is archived, never removed, so that pets and
/// medical history stay intact.
/// </summary>
public sealed class Owner
{
    public const int FullNameMaxLength = 200;
    public const int PhoneMaxLength = 32;
    public const int EmailMaxLength = 254;

    public int Id { get; set; }

    public required string FullName { get; set; }

    public required string Phone { get; set; }

    public string? Email { get; set; }

    /// <summary>When the owner was archived, or null while the owner is active.</summary>
    public DateTimeOffset? ArchivedAt { get; set; }
}
