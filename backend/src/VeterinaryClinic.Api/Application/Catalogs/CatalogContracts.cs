namespace VeterinaryClinic.Api.Application.Catalogs;

public sealed record ServiceDetails(
    int Id, string Code, string Name, int DurationMinutes, decimal? Price, bool IsVaccination, bool IsActive);

public sealed record ServiceData(string Code, string Name, int DurationMinutes, decimal Price, bool IsVaccination);

public sealed record MedicationDetails(
    int Id, string Sku, string Name, string DosageForm, decimal? PurchasePrice, decimal? SalePrice, bool IsActive);

public sealed record MedicationData(
    string Sku, string Name, string DosageForm, decimal PurchasePrice, decimal SalePrice);
