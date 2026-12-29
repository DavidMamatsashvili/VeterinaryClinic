namespace VeterinaryClinic.Api.Application.Interfaces.Services;

public interface IFirstAdministratorSeeder
{
    /// <summary>Creates the first administrator from the settings if no administrator account exists.</summary>
    Task SeedAsync(CancellationToken cancellationToken);
}
