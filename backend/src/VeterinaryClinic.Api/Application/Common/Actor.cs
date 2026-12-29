using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Common;

/// <summary>The signed-in employee on whose behalf something is done.</summary>
public sealed record Actor(int AccountId, int EmployeeId, EmployeeRole Role)
{
    public bool IsVeterinarian => Role == EmployeeRole.Veterinarian;
}
