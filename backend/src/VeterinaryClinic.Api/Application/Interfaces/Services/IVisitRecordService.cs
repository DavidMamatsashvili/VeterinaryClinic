using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Common;

namespace VeterinaryClinic.Api.Application.Interfaces.Services;

/// <summary>
/// What is recorded about a visit. Only the assigned veterinarian writes the clinical record, and nothing
/// changes once the appointment is closed or cancelled.
/// </summary>
public interface IVisitRecordService
{
    Task<Result<AppointmentDetails>> SaveClinicalAsync(
        int id, ClinicalData data, Actor actor, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a service or medication at its current price, performed by the actor unless another employee is
    /// named. Only in InProgress and OnHold, as is changing or removing one.
    /// </summary>
    Task<Result<AppointmentDetails>> AddItemAsync(
        int id, LineItemData data, Actor actor, CancellationToken cancellationToken);

    /// <summary>Changes the quantity of an item; its price stays.</summary>
    Task<Result<AppointmentDetails>> ChangeItemAsync(
        int id, int itemId, decimal quantity, Actor actor, CancellationToken cancellationToken);

    Task<Result<AppointmentDetails>> RemoveItemAsync(
        int id, int itemId, Actor actor, CancellationToken cancellationToken);

    /// <summary>Adds a prescription, or replaces the one with the id. It adds no charge.</summary>
    Task<Result<AppointmentDetails>> SavePrescriptionAsync(
        int id, int? prescriptionId, PrescriptionData data, Actor actor, CancellationToken cancellationToken);

    Task<Result<AppointmentDetails>> RemovePrescriptionAsync(
        int id, int prescriptionId, Actor actor, CancellationToken cancellationToken);

    /// <summary>Notes an error found after closing; nothing recorded earlier changes.</summary>
    Task<Result<AppointmentDetails>> AddCorrectionNoteAsync(
        int id, string text, Actor actor, CancellationToken cancellationToken);

    /// <summary>Adds today's weight to the pet's history, linked to the visit.</summary>
    Task<Result<AppointmentDetails>> AddWeightAsync(
        int id, decimal kilograms, Actor actor, CancellationToken cancellationToken);
}
