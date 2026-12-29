namespace VeterinaryClinic.Api.Domain;

public enum EmployeeRole
{
    Administrator = 1,
    Veterinarian = 2,
}

/// <summary>Role names for authorization declarations, for example <c>[Authorize(Roles = Roles.Administrator)]</c>.</summary>
public static class Roles
{
    public const string Administrator = nameof(EmployeeRole.Administrator);
    public const string Veterinarian = nameof(EmployeeRole.Veterinarian);
}
