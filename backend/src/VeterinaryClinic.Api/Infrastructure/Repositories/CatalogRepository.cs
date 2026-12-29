using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Application.Catalogs;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Infrastructure.Persistence;

namespace VeterinaryClinic.Api.Infrastructure.Repositories;

public sealed class CatalogRepository(ClinicDbContext database) : ICatalogRepository
{
    public async Task<IReadOnlyList<ServiceDetails>> ListServicesAsync(CancellationToken cancellationToken) =>
        await database.Services
            .OrderBy(s => s.Name)
            .ThenBy(s => s.Id)
            .Select(s => new ServiceDetails(
                s.Id, s.Code, s.Name, s.DurationMinutes, s.Price, s.IsVaccination, s.IsActive))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MedicationDetails>> ListMedicationsAsync(CancellationToken cancellationToken) =>
        await database.Medications
            .OrderBy(m => m.Name)
            .ThenBy(m => m.Id)
            .Select(m => new MedicationDetails(
                m.Id, m.Sku, m.Name, m.DosageForm, m.PurchasePrice, m.SalePrice, m.IsActive))
            .ToListAsync(cancellationToken);

    public Task<ClinicService?> FindServiceAsync(int id, CancellationToken cancellationToken) =>
        database.Services.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);

    public Task<Medication?> FindMedicationAsync(int id, CancellationToken cancellationToken) =>
        database.Medications.SingleOrDefaultAsync(m => m.Id == id, cancellationToken);

    public void Add(ClinicService service) => database.Services.Add(service);

    public void Add(Medication medication) => database.Medications.Add(medication);
}
