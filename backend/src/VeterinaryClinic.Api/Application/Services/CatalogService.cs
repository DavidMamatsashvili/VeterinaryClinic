using VeterinaryClinic.Api.Application.Catalogs;
using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Services;

public sealed class CatalogService(ICatalogRepository catalog, IUnitOfWork unitOfWork) : ICatalogService
{
    private static readonly Failure ServiceNotFound = new(FailureKind.NotFound, "Service not found.");
    private static readonly Failure MedicationNotFound = new(FailureKind.NotFound, "Medication not found.");

    public async Task<IReadOnlyList<ServiceDetails>> ListServicesAsync(
        Actor actor, CancellationToken cancellationToken)
    {
        var list = await catalog.ListServicesAsync(cancellationToken);
        return actor.IsVeterinarian ? [.. list.Select(s => s with { Price = null })] : list;
    }

    public async Task<IReadOnlyList<MedicationDetails>> ListMedicationsAsync(
        Actor actor, CancellationToken cancellationToken)
    {
        var list = await catalog.ListMedicationsAsync(cancellationToken);
        return actor.IsVeterinarian
            ? [.. list.Select(m => m with { PurchasePrice = null, SalePrice = null })]
            : list;
    }

    public async Task<Result<ServiceDetails>> SaveServiceAsync(
        int? id, ServiceData data, CancellationToken cancellationToken)
    {
        if (Money.Check(data.Price, "Price") is { } wrong)
        {
            return wrong;
        }

        var service = id is null
            ? new ClinicService { Code = "", Name = "", DurationMinutes = 0, Price = 0 }
            : await catalog.FindServiceAsync(id.Value, cancellationToken);
        if (service is null)
        {
            return ServiceNotFound;
        }

        service.Code = data.Code.Trim();
        service.Name = data.Name.Trim();
        service.DurationMinutes = data.DurationMinutes;
        service.Price = data.Price;
        service.IsVaccination = data.IsVaccination;
        if (id is null)
        {
            catalog.Add(service);
        }

        return await unitOfWork.TrySaveChangesAsync(cancellationToken)
            ? Result<ServiceDetails>.Success(Details(service))
            : new Failure(FailureKind.Conflict, "The code is already used.");
    }

    public async Task<Result<MedicationDetails>> SaveMedicationAsync(
        int? id, MedicationData data, CancellationToken cancellationToken)
    {
        if ((Money.Check(data.PurchasePrice, "PurchasePrice") ?? Money.Check(data.SalePrice, "SalePrice")) is { } wrong)
        {
            return wrong;
        }

        var medication = id is null
            ? new Medication { Sku = "", Name = "", DosageForm = "", PurchasePrice = 0, SalePrice = 0 }
            : await catalog.FindMedicationAsync(id.Value, cancellationToken);
        if (medication is null)
        {
            return MedicationNotFound;
        }

        medication.Sku = data.Sku.Trim();
        medication.Name = data.Name.Trim();
        medication.DosageForm = data.DosageForm.Trim();
        medication.PurchasePrice = data.PurchasePrice;
        medication.SalePrice = data.SalePrice;
        if (id is null)
        {
            catalog.Add(medication);
        }

        return await unitOfWork.TrySaveChangesAsync(cancellationToken)
            ? Result<MedicationDetails>.Success(Details(medication))
            : new Failure(FailureKind.Conflict, "The SKU is already used.");
    }

    public async Task<Result<ServiceDetails>> SetServiceActiveAsync(
        int id, bool isActive, CancellationToken cancellationToken)
    {
        if (await catalog.FindServiceAsync(id, cancellationToken) is not { } service)
        {
            return ServiceNotFound;
        }

        service.IsActive = isActive;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<ServiceDetails>.Success(Details(service));
    }

    public async Task<Result<MedicationDetails>> SetMedicationActiveAsync(
        int id, bool isActive, CancellationToken cancellationToken)
    {
        if (await catalog.FindMedicationAsync(id, cancellationToken) is not { } medication)
        {
            return MedicationNotFound;
        }

        medication.IsActive = isActive;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<MedicationDetails>.Success(Details(medication));
    }

    private static ServiceDetails Details(ClinicService s) =>
        new(s.Id, s.Code, s.Name, s.DurationMinutes, s.Price, s.IsVaccination, s.IsActive);

    private static MedicationDetails Details(Medication m) =>
        new(m.Id, m.Sku, m.Name, m.DosageForm, m.PurchasePrice, m.SalePrice, m.IsActive);
}
