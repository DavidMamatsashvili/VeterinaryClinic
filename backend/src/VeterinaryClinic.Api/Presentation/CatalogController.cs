using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinaryClinic.Api.Application.Catalogs;
using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Presentation.Security;

namespace VeterinaryClinic.Api.Presentation;

public static class Amounts
{
    public const string Maximum = "9999999999.99";
}

public sealed class ServiceRequest
{
    [Required, MaxLength(32)]
    public string Code { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required, Range(1, 1440)]
    public int? DurationMinutes { get; set; }

    [Required, Range(typeof(decimal), "0", Amounts.Maximum, ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? Price { get; set; }

    public bool IsVaccination { get; set; }

    public ServiceData ToData() => new(Code, Name, DurationMinutes!.Value, Price!.Value, IsVaccination);
}

public sealed class MedicationRequest
{
    [Required, MaxLength(32)]
    public string Sku { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string DosageForm { get; set; } = string.Empty;

    [Required, Range(typeof(decimal), "0", Amounts.Maximum, ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? PurchasePrice { get; set; }

    [Required, Range(typeof(decimal), "0", Amounts.Maximum, ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? SalePrice { get; set; }

    public MedicationData ToData() => new(Sku, Name, DosageForm, PurchasePrice!.Value, SalePrice!.Value);
}

/// <summary>Administrators manage the catalogs; veterinarians read them to record work.</summary>
[ApiController]
[Route("api")]
[Authorize(Roles = Roles.Administrator + "," + Roles.Veterinarian)]
public sealed class CatalogController(ICatalogService catalog) : ControllerBase
{
    [HttpGet("services")]
    public Task<IReadOnlyList<ServiceDetails>> ListServicesAsync(CancellationToken cancellationToken) =>
        catalog.ListServicesAsync(User.ToActor(), cancellationToken);

    [HttpGet("medications")]
    public Task<IReadOnlyList<MedicationDetails>> ListMedicationsAsync(CancellationToken cancellationToken) =>
        catalog.ListMedicationsAsync(User.ToActor(), cancellationToken);

    [HttpPost("services")]
    [Authorize(Roles = Roles.Administrator)]
    public async Task<ActionResult<ServiceDetails>> CreateServiceAsync(ServiceRequest request, CancellationToken cancellationToken) =>
        Respond(await catalog.SaveServiceAsync(null, request.ToData(), cancellationToken));

    [HttpPut("services/{id:int}")]
    [Authorize(Roles = Roles.Administrator)]
    public async Task<ActionResult<ServiceDetails>> UpdateServiceAsync(int id, ServiceRequest request, CancellationToken cancellationToken) =>
        Respond(await catalog.SaveServiceAsync(id, request.ToData(), cancellationToken));

    [HttpPost("services/{id:int}/{state:regex(^(activate|deactivate)$)}")]
    [Authorize(Roles = Roles.Administrator)]
    public async Task<ActionResult<ServiceDetails>> SetServiceActiveAsync(int id, string state, CancellationToken cancellationToken) =>
        Respond(await catalog.SetServiceActiveAsync(id, state == "activate", cancellationToken));

    [HttpPost("medications")]
    [Authorize(Roles = Roles.Administrator)]
    public async Task<ActionResult<MedicationDetails>> CreateMedicationAsync(MedicationRequest request, CancellationToken cancellationToken) =>
        Respond(await catalog.SaveMedicationAsync(null, request.ToData(), cancellationToken));

    [HttpPut("medications/{id:int}")]
    [Authorize(Roles = Roles.Administrator)]
    public async Task<ActionResult<MedicationDetails>> UpdateMedicationAsync(int id, MedicationRequest request, CancellationToken cancellationToken) =>
        Respond(await catalog.SaveMedicationAsync(id, request.ToData(), cancellationToken));

    [HttpPost("medications/{id:int}/{state:regex(^(activate|deactivate)$)}")]
    [Authorize(Roles = Roles.Administrator)]
    public async Task<ActionResult<MedicationDetails>> SetMedicationActiveAsync(int id, string state, CancellationToken cancellationToken) =>
        Respond(await catalog.SetMedicationActiveAsync(id, state == "activate", cancellationToken));

    private ActionResult<T> Respond<T>(Result<T> result) =>
        result.Failure is { } failure ? this.Refused(failure) : result.Value!;
}
