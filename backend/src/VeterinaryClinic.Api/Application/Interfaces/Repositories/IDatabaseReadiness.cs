namespace VeterinaryClinic.Api.Application.Interfaces.Repositories;

public interface IDatabaseReadiness
{
    /// <returns>True when the database can be reached and all migrations are applied.</returns>
    Task<bool> IsReadyAsync(CancellationToken cancellationToken);
}
