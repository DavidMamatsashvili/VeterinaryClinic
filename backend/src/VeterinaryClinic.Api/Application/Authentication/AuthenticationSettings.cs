namespace VeterinaryClinic.Api.Application.Authentication;

/// <summary>The "Authentication" configuration section.</summary>
public sealed class AuthenticationSettings
{
    public const string SectionName = "Authentication";

    public const int LowestAllowedMinimumPasswordLength = 8;
    public const int MaximumPasswordLength = 128;

    /// <summary>How long a session lasts after sign-in. Activity does not extend it.</summary>
    public TimeSpan SessionLifetime { get; set; } = TimeSpan.FromHours(8);

    public int MinimumPasswordLength { get; set; } = 12;

    /// <summary>This many wrong passwords in a row lock the account for <see cref="LockoutDuration"/>.</summary>
    public int MaxFailedSignIns { get; set; } = 5;

    public TimeSpan LockoutDuration { get; set; } = TimeSpan.FromMinutes(15);

    public bool IsAcceptablePassword(string password) =>
        !string.IsNullOrWhiteSpace(password)
        && password.Length >= MinimumPasswordLength
        && password.Length <= MaximumPasswordLength;
}
