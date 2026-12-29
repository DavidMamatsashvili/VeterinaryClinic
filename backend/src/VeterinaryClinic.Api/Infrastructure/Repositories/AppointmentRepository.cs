using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Infrastructure.Persistence;

namespace VeterinaryClinic.Api.Infrastructure.Repositories;

public sealed class AppointmentRepository(ClinicDbContext database) : IAppointmentRepository
{
    public async Task<IReadOnlyList<AppointmentDetails>> ListAsync(
        AppointmentFilter filter, CancellationToken cancellationToken)
    {
        IQueryable<Appointment> query = database.Appointments;
        if (filter.Status is { } status)
        {
            query = query.Where(a => a.Status == status);
        }

        if (filter.Date is { } date)
        {
            var start = date.ToDateTime(TimeOnly.MinValue);
            // The last representable day has no day after it.
            var end = date == DateOnly.MaxValue ? DateTime.MaxValue : start.AddDays(1);
            query = query.Where(a => a.StartsAt >= start && a.StartsAt < end);
        }

        if (filter.DoctorId is { } doctorId)
        {
            query = query.Where(a => a.DoctorId == doctorId);
        }

        if (filter.PetId is { } petId)
        {
            query = query.Where(a => a.PetId == petId);
        }

        if (!string.IsNullOrWhiteSpace(filter.PetName))
        {
            query = query.Where(a => a.Pet.Name.Contains(filter.PetName.Trim()));
        }

        if (filter.OwnerId is { } ownerId)
        {
            query = query.Where(a => a.OwnerId == ownerId);
        }

        return await Details(query.OrderByDescending(a => a.StartsAt).ThenByDescending(a => a.Id))
            .ToListAsync(cancellationToken);
    }

    public Task<AppointmentDetails?> FindDetailsAsync(int id, CancellationToken cancellationToken) =>
        Details(database.Appointments.Where(a => a.Id == id)).SingleOrDefaultAsync(cancellationToken);

    public Task<Appointment?> FindAsync(int id, CancellationToken cancellationToken) =>
        database.Appointments.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

    public void Add(Appointment appointment) => database.Appointments.Add(appointment);

    public void AddAudit(AuditEntry entry) => database.AuditEntries.Add(entry);

    public async Task<IReadOnlyList<LineItem>> ListItemsAsync(int appointmentId, CancellationToken cancellationToken) =>
        await database.LineItems.Where(i => i.AppointmentId == appointmentId).ToListAsync(cancellationToken);

    public Task<Prescription?> FindPrescriptionAsync(
        int appointmentId, int id, CancellationToken cancellationToken) =>
        database.Prescriptions.SingleOrDefaultAsync(
            p => p.Id == id && p.AppointmentId == appointmentId, cancellationToken);

    public async Task<(decimal Total, decimal Paid)> GetAmountsAsync(
        int appointmentId, CancellationToken cancellationToken)
    {
        var lines = await database.LineItems
            .Where(i => i.AppointmentId == appointmentId)
            .Select(i => new { i.Quantity, i.UnitPrice })
            .ToListAsync(cancellationToken);
        var paid = await database.Payments
            .Where(p => p.AppointmentId == appointmentId)
            .SumAsync(p => p.Amount, cancellationToken);
        return (lines.Sum(l => LineItem.Amount(l.Quantity, l.UnitPrice)), paid);
    }

    public void Add(LineItem item) => database.LineItems.Add(item);

    public void Add(Prescription prescription) => database.Prescriptions.Add(prescription);

    public void Add(Payment payment) => database.Payments.Add(payment);

    public void Add(Attachment attachment) => database.Attachments.Add(attachment);

    public Task<Attachment?> FindAttachmentAsync(int appointmentId, int id, CancellationToken cancellationToken) =>
        database.Attachments.SingleOrDefaultAsync(
            a => a.Id == id && a.AppointmentId == appointmentId, cancellationToken);

    public async Task<IReadOnlyList<Vaccination>> ListVaccinationsAsync(
        int petId, CancellationToken cancellationToken) =>
        await (
            from item in database.LineItems
            join appointment in database.Appointments on item.AppointmentId equals appointment.Id
            where item.IsVaccination && appointment.PetId == petId
                && appointment.Status != AppointmentStatus.Cancelled
            orderby appointment.StartsAt descending, item.Id descending
            select new Vaccination(appointment.StartsAt, item.Name, appointment.Id, item.Performer.FullName))
            .ToListAsync(cancellationToken);

    public void Remove(LineItem item) => database.LineItems.Remove(item);

    public void Remove(Prescription prescription) => database.Prescriptions.Remove(prescription);

    public Task<bool> HasOpenForOwnerAsync(int ownerId, CancellationToken cancellationToken) =>
        Open().AnyAsync(a => a.OwnerId == ownerId, cancellationToken);

    public Task<bool> HasOpenForPetAsync(int petId, CancellationToken cancellationToken) =>
        Open().AnyAsync(a => a.PetId == petId, cancellationToken);

    public Task<bool> IsDoctorOfPetAsync(int doctorId, int petId, CancellationToken cancellationToken) =>
        database.Appointments.AnyAsync(
            a => a.DoctorId == doctorId && a.PetId == petId && a.Status != AppointmentStatus.Cancelled,
            cancellationToken);

    public Task<bool> HasOverlapAsync(
        int doctorId, DateTime startsAt, int durationMinutes, int? exceptId, CancellationToken cancellationToken)
    {
        var endsAt = startsAt.AddMinutes(durationMinutes);
        return database.Appointments.AnyAsync(
            a => a.DoctorId == doctorId && a.Id != exceptId && a.Status != AppointmentStatus.Cancelled
                && a.StartsAt < endsAt && a.StartsAt.AddMinutes(a.DurationMinutes) > startsAt,
            cancellationToken);
    }

    public async Task<bool> HasRecordsAsync(int appointmentId, CancellationToken cancellationToken) =>
        await database.LineItems.AnyAsync(i => i.AppointmentId == appointmentId, cancellationToken)
        || await database.Prescriptions.AnyAsync(p => p.AppointmentId == appointmentId, cancellationToken)
        || await database.Attachments.AnyAsync(a => a.AppointmentId == appointmentId, cancellationToken)
        || await database.PetWeights.AnyAsync(w => w.AppointmentId == appointmentId, cancellationToken)
        || await database.Payments.AnyAsync(p => p.AppointmentId == appointmentId, cancellationToken);

    public Task<Payment?> FindPaymentAsync(int appointmentId, int id, CancellationToken cancellationToken) =>
        database.Payments.SingleOrDefaultAsync(
            p => p.Id == id && p.AppointmentId == appointmentId, cancellationToken);

    public Task<bool> IsReversedAsync(int paymentId, CancellationToken cancellationToken) =>
        database.Payments.AnyAsync(p => p.ReversesPaymentId == paymentId, cancellationToken);

    public void Add(CorrectionNote note) => database.CorrectionNotes.Add(note);

    public Task<bool> TryLockSchedulingAsync(CancellationToken cancellationToken) =>
        DatabaseLock.TryAcquireAsync(database, "VeterinaryClinic.Scheduling", cancellationToken);

    public Task<bool> TryLockAsync(int id, CancellationToken cancellationToken) =>
        DatabaseLock.TryAcquireAsync(database, $"VeterinaryClinic.Appointment.{id}", cancellationToken);

    private IQueryable<Appointment> Open() =>
        database.Appointments.Where(a =>
            a.Status != AppointmentStatus.Closed && a.Status != AppointmentStatus.Cancelled);

    private IQueryable<AppointmentDetails> Details(IQueryable<Appointment> appointments) =>
        appointments.AsSplitQuery().Select(a => new AppointmentDetails(
            a.Id, a.StartsAt, a.Status, a.Complaint, a.PetId, a.Pet.Name, a.OwnerId, a.Owner.FullName,
            a.Administrator.FullName, a.DoctorId, a.Doctor!.FullName, a.Anamnesis, a.Diagnosis,
            a.ExaminationNotes, a.CancellationReason, a.HasStarted)
        {
            Items = database.LineItems
                .Where(i => i.AppointmentId == a.Id)
                .OrderBy(i => i.Id)
                .Select(i => new LineItemDetails(
                    i.Id, i.ServiceId, i.MedicationId, i.Name, i.Quantity, i.UnitPrice, i.Performer.FullName))
                .ToList(),
            Attachments = database.Attachments
                .Where(f => f.AppointmentId == a.Id)
                .OrderBy(f => f.Id)
                .Select(f => new AttachmentDetails(f.Id, f.FileName, f.ContentType))
                .ToList(),
            Prescriptions = database.Prescriptions
                .Where(p => p.AppointmentId == a.Id)
                .OrderBy(p => p.Id)
                .Select(p => new PrescriptionDetails(
                    p.Id, p.MedicationId, p.Medication.Name, p.Dosage, p.Frequency, p.DurationDays))
                .ToList(),
            Payments = database.Payments
                .Where(p => p.AppointmentId == a.Id)
                .OrderBy(p => p.Id)
                .Select(p => new PaymentDetails(
                    p.Id, p.Amount, p.PaidOn, p.ReversesPaymentId, p.Reason, p.RecordedBy!.FullName))
                .ToList(),
            CorrectionNotes = database.CorrectionNotes
                .Where(n => n.AppointmentId == a.Id)
                .OrderBy(n => n.Id)
                .Select(n => new CorrectionNoteDetails(n.Id, n.Text, n.RecordedBy.FullName, n.At))
                .ToList(),
            DurationMinutes = a.DurationMinutes,
            DoctorAvailable = a.DoctorId == null
                || (a.Doctor!.IsActive && a.Doctor.Role == EmployeeRole.Veterinarian),
        });
}
