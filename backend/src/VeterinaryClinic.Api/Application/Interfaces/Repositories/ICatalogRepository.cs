using VeterinaryClinic.Api.Application.Catalogs;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Interfaces.Repositories;

/// <summary>The price list and the medications. Entries are never removed.</summary>
public interface ICatalogRepository
{
    Task<IReadOnlyList<ServiceDetails>> ListServicesAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<MedicationDetails>> ListMedicationsAsync(CancellationToken cancellationToken);

    Task<ClinicService?> FindServiceAsync(int id, CancellationToken cancellationToken);

    Task<Medication?> FindMedicationAsync(int id, CancellationToken cancellationToken);

    void Add(ClinicService service);

    void Add(Medication medication);
}
