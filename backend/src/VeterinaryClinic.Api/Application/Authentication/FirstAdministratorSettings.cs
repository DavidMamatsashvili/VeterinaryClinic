namespace VeterinaryClinic.Api.Application.Authentication;

/// <summary>
/// The "FirstAdministrator" configuration section. Supply it with .NET user secrets or environment
/// variables, never in a tracked file.
/// </summary>
public sealed class FirstAdministratorSettings
{
    public const string SectionName = "FirstAdministrator";

    public string? UserName { get; set; }

    public string? Password { get; set; }

    public string? FullName { get; set; }
}
