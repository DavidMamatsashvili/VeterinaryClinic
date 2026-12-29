using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Presentation.Security;

namespace VeterinaryClinic.Api.Presentation;

public sealed class LineItemRequest
{
    public int? ServiceId { get; set; }

    public int? MedicationId { get; set; }

    [Required, Range(typeof(decimal), "0.001", "100000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? Quantity { get; set; }

    public int? PerformerId { get; set; }
}

public sealed class QuantityRequest
{
    [Required, Range(typeof(decimal), "0.001", "100000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? Quantity { get; set; }
}

public sealed class PrescriptionRequest
{
    [Required]
    public int? MedicationId { get; set; }

    [Required, MaxLength(200)]
    public string Dosage { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string Frequency { get; set; } = string.Empty;

    [Required, Range(1, 3650)]
    public int? DurationDays { get; set; }

    public PrescriptionData ToData() => new(MedicationId!.Value, Dosage, Frequency, DurationDays!.Value);
}

public sealed class NoteRequest
{
    [Required, MaxLength(2000)]
    public string Text { get; set; } = string.Empty;
}

[ApiController]
[Route("api/appointments/{id:int}")]
[Authorize(Roles = Roles.Administrator + "," + Roles.Veterinarian)]
public sealed class VisitItemsController(IVisitRecordService records) : ControllerBase
{
    [HttpPost("items")]
    public async Task<ActionResult<AppointmentDetails>> AddItemAsync(
        int id, LineItemRequest request, CancellationToken cancellationToken) =>
        this.Respond(await records.AddItemAsync(
            id,
            new LineItemData(request.ServiceId, request.MedicationId, request.Quantity!.Value, request.PerformerId),
            User.ToActor(),
            cancellationToken));

    [HttpPut("items/{itemId:int}")]
    public async Task<ActionResult<AppointmentDetails>> ChangeItemAsync(
        int id, int itemId, QuantityRequest request, CancellationToken cancellationToken) =>
        this.Respond(await records.ChangeItemAsync(
            id, itemId, request.Quantity!.Value, User.ToActor(), cancellationToken));

    [HttpDelete("items/{itemId:int}")]
    public async Task<ActionResult<AppointmentDetails>> RemoveItemAsync(
        int id, int itemId, CancellationToken cancellationToken) =>
        this.Respond(await records.RemoveItemAsync(id, itemId, User.ToActor(), cancellationToken));

    [HttpPost("correction-notes")]
    [Authorize(Roles = Roles.Administrator)]
    public async Task<ActionResult<AppointmentDetails>> AddCorrectionNoteAsync(
        int id, NoteRequest request, CancellationToken cancellationToken) =>
        this.Respond(await records.AddCorrectionNoteAsync(id, request.Text, User.ToActor(), cancellationToken));

    [HttpPost("prescriptions")]
    [Authorize(Roles = Roles.Veterinarian)]
    public async Task<ActionResult<AppointmentDetails>> AddPrescriptionAsync(
        int id, PrescriptionRequest request, CancellationToken cancellationToken) =>
        this.Respond(await records.SavePrescriptionAsync(id, null, request.ToData(), User.ToActor(), cancellationToken));

    [HttpPut("prescriptions/{prescriptionId:int}")]
    [Authorize(Roles = Roles.Veterinarian)]
    public async Task<ActionResult<AppointmentDetails>> UpdatePrescriptionAsync(
        int id, int prescriptionId, PrescriptionRequest request, CancellationToken cancellationToken) =>
        this.Respond(await records.SavePrescriptionAsync(
            id, prescriptionId, request.ToData(), User.ToActor(), cancellationToken));

    [HttpDelete("prescriptions/{prescriptionId:int}")]
    [Authorize(Roles = Roles.Veterinarian)]
    public async Task<ActionResult<AppointmentDetails>> RemovePrescriptionAsync(
        int id, int prescriptionId, CancellationToken cancellationToken) =>
        this.Respond(await records.RemovePrescriptionAsync(id, prescriptionId, User.ToActor(), cancellationToken));
}
