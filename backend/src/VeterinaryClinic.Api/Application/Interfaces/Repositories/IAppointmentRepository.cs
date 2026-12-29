using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Interfaces.Repositories;

/// <summary>Appointments and their audit trail. There is no way to remove either.</summary>
public interface IAppointmentRepository
{
    /// <summary>Matching appointments, latest first.</summary>
    Task<IReadOnlyList<AppointmentDetails>> ListAsync(AppointmentFilter filter, CancellationToken cancellationToken);

    Task<AppointmentDetails?> FindDetailsAsync(int id, CancellationToken cancellationToken);

    Task<Appointment?> FindAsync(int id, CancellationToken cancellationToken);

    void Add(Appointment appointment);

    void AddAudit(AuditEntry entry);

    Task<IReadOnlyList<LineItem>> ListItemsAsync(int appointmentId, CancellationToken cancellationToken);

    Task<Prescription?> FindPrescriptionAsync(int appointmentId, int id, CancellationToken cancellationToken);

    /// <summary>Total of the line items minus the payments, as stored.</summary>
    Task<(decimal Total, decimal Paid)> GetAmountsAsync(int appointmentId, CancellationToken cancellationToken);

    void Add(LineItem item);

    void Add(Prescription prescription);

    void Add(Payment payment);

    void Add(Attachment attachment);

    Task<Attachment?> FindAttachmentAsync(int appointmentId, int id, CancellationToken cancellationToken);

    /// <summary>Vaccination items of a pet's visits, latest first.</summary>
    Task<IReadOnlyList<Vaccination>> ListVaccinationsAsync(int petId, CancellationToken cancellationToken);

    /// <summary>Items and prescriptions of an unfinished visit may be taken back; visits may not.</summary>
    void Remove(LineItem item);

    void Remove(Prescription prescription);

    /// <summary>Open means neither closed nor cancelled.</summary>
    Task<bool> HasOpenForOwnerAsync(int ownerId, CancellationToken cancellationToken);

    Task<bool> HasOpenForPetAsync(int petId, CancellationToken cancellationToken);

    Task<bool> IsDoctorOfPetAsync(int doctorId, int petId, CancellationToken cancellationToken);

    /// <summary>Serializes booking with archiving and transfer, until the transaction ends.</summary>
    Task<bool> TryLockSchedulingAsync(CancellationToken cancellationToken);

    /// <summary>Whether the doctor has another appointment, not cancelled, during that time.</summary>
    Task<bool> HasOverlapAsync(
        int doctorId, DateTime startsAt, int durationMinutes, int? exceptId, CancellationToken cancellationToken);

    /// <summary>Items, prescriptions, attachments, weights or payments recorded for the visit.</summary>
    Task<bool> HasRecordsAsync(int appointmentId, CancellationToken cancellationToken);

    Task<Payment?> FindPaymentAsync(int appointmentId, int id, CancellationToken cancellationToken);

    Task<bool> IsReversedAsync(int paymentId, CancellationToken cancellationToken);

    void Add(CorrectionNote note);

    /// <summary>Serializes changes to one appointment, until the transaction ends.</summary>
    Task<bool> TryLockAsync(int id, CancellationToken cancellationToken);
}
