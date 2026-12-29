namespace VeterinaryClinic.Api.Domain;

/// <summary>Sign-in account of exactly one employee. Pet owners have no accounts.</summary>
public sealed class UserAccount
{
    public const int UserNameMaxLength = 64;

    public int Id { get; set; }

    /// <summary>Stored normalized; see <see cref="NormalizeUserName"/>.</summary>
    public required string UserName { get; set; }

    /// <summary>Salted hash. The password itself is never stored.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>Wrong passwords since the last success or lockout.</summary>
    public int FailedSignIns { get; set; }

    public DateTimeOffset? LockedUntil { get; set; }

    public int EmployeeId { get; set; }

    public Employee Employee { get; set; } = null!;

    public static string NormalizeUserName(string userName) => userName.Trim().ToLowerInvariant();
}
