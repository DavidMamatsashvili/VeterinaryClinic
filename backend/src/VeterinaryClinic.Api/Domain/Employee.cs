namespace VeterinaryClinic.Api.Domain;

/// <summary>A member of staff. The role belongs to the employee, not to the account.</summary>
public sealed class Employee
{
    public const int FullNameMaxLength = 200;
    public const int SpecializationMaxLength = 100;

    public const int MinimumRating = 1;
    public const int MaximumRating = 5;
    public const int RatingScale = 1;

    public int Id { get; set; }

    public required string FullName { get; set; }

    public required EmployeeRole Role { get; set; }

    /// <summary>Free text, for example "surgeon" or "dentist".</summary>
    public string? Specialization { get; set; }

    /// <summary>From 1 to 5, with at most one decimal place. Nothing is calculated from it.</summary>
    public decimal? Rating { get; set; }

    /// <summary>A deactivated employee cannot sign in and is not offered for new use.</summary>
    public bool IsActive { get; set; } = true;
}
