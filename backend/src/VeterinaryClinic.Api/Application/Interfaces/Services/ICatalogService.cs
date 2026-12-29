using VeterinaryClinic.Api.Application.Catalogs;
using VeterinaryClinic.Api.Application.Common;

namespace VeterinaryClinic.Api.Application.Interfaces.Services;

public interface ICatalogService
{
    /// <summary>Veterinarians are given no prices.</summary>
    Task<IReadOnlyList<ServiceDetails>> ListServicesAsync(Actor actor, CancellationToken cancellationToken);

    Task<IReadOnlyList<MedicationDetails>> ListMedicationsAsync(Actor actor, CancellationToken cancellationToken);

    /// <summary>Creates a price list entry, or updates the one with the id.</summary>
    Task<Result<ServiceDetails>> SaveServiceAsync(int? id, ServiceData data, CancellationToken cancellationToken);

    Task<Result<MedicationDetails>> SaveMedicationAsync(
        int? id, MedicationData data, CancellationToken cancellationToken);

    Task<Result<ServiceDetails>> SetServiceActiveAsync(int id, bool isActive, CancellationToken cancellationToken);

    Task<Result<MedicationDetails>> SetMedicationActiveAsync(
        int id, bool isActive, CancellationToken cancellationToken);
}
