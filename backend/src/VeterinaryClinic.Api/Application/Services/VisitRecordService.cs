using System.Globalization;
using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Services;

public sealed class VisitRecordService(
    IAppointmentRepository appointments,
    IPetRepository pets,
    ICatalogRepository catalog,
    IEmployeeRepository employees,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IVisitRecordService
{
    private static readonly Failure ItemNotFound = new(FailureKind.NotFound, "Item not found.");
    private static readonly Failure PrescriptionNotFound = new(FailureKind.NotFound, "Prescription not found.");

    private static readonly Failure Finished = new(
        FailureKind.Conflict, "Records can be made from check-in until the appointment is closed or cancelled.");

    public Task<Result<AppointmentDetails>> AddCorrectionNoteAsync(
        int id, string text, Actor actor, CancellationToken cancellationToken) =>
        AppointmentChange.RunAsync(appointments, unitOfWork, id, actor, appointment =>
        {
            if (appointment.Status != AppointmentStatus.Closed)
            {
                return Task.FromResult<Failure?>(
                    new(FailureKind.Conflict, "Correction notes are for closed appointments."));
            }

            appointments.Add(new CorrectionNote
            {
                AppointmentId = id,
                Text = text.Trim(),
                RecordedById = actor.EmployeeId,
                At = timeProvider.GetUtcNow(),
            });
            return Task.FromResult<Failure?>(null);
        }, cancellationToken);

    public Task<Result<AppointmentDetails>> SaveClinicalAsync(
        int id, ClinicalData data, Actor actor, CancellationToken cancellationToken) =>
        AppointmentChange.RunAsync(appointments, unitOfWork, id, actor, appointment =>
        {
            if (!appointment.AcceptsRecords)
            {
                return Task.FromResult<Failure?>(Finished);
            }

            appointment.Complaint = data.Complaint.Trim();
            appointment.Anamnesis = Optional(data.Anamnesis);
            appointment.Diagnosis = Optional(data.Diagnosis);
            appointment.ExaminationNotes = Optional(data.ExaminationNotes);
            return Task.FromResult<Failure?>(null);
        }, cancellationToken);

    public Task<Result<AppointmentDetails>> AddItemAsync(
        int id, LineItemData data, Actor actor, CancellationToken cancellationToken) =>
        ChangeItemsAsync(id, actor, async (items, performingDoctor) =>
        {
            if (CheckQuantity(data.Quantity) is { } wrong)
            {
                return wrong;
            }

            decimal price;
            string name;
            var vaccination = false;
            if (data is { ServiceId: { } serviceId, MedicationId: null })
            {
                if (await catalog.FindServiceAsync(serviceId, cancellationToken) is not { IsActive: true } service)
                {
                    return new Failure(FailureKind.Invalid, "Choose an active service.", "ServiceId");
                }

                (name, price, vaccination) = (service.Name, service.Price, service.IsVaccination);
            }
            else if (data is { MedicationId: { } medicationId, ServiceId: null })
            {
                if (await catalog.FindMedicationAsync(medicationId, cancellationToken) is not { IsActive: true } med)
                {
                    return new Failure(FailureKind.Invalid, "Choose an active medication.", "MedicationId");
                }

                (name, price) = (med.Name, med.SalePrice);
            }
            else
            {
                return new Failure(FailureKind.Invalid, "Choose either a service or a medication.", "ServiceId");
            }

            // A veterinarian records their own work; what an administrator enters is the doctor's.
            var performerId = data.PerformerId
                ?? (actor.IsVeterinarian ? actor.EmployeeId : performingDoctor ?? actor.EmployeeId);
            if (await employees.FindAsync(performerId, cancellationToken) is not { IsActive: true })
            {
                return new Failure(FailureKind.Invalid, "The performer must be an active employee.", "PerformerId");
            }

            var item = new LineItem
            {
                AppointmentId = id,
                ServiceId = data.ServiceId,
                MedicationId = data.MedicationId,
                Name = name,
                IsVaccination = vaccination,
                Quantity = data.Quantity,
                UnitPrice = price,
                PerformerId = performerId,
            };
            appointments.Add(item);
            items.Add(item);
            return null;
        }, cancellationToken);

    public Task<Result<AppointmentDetails>> ChangeItemAsync(
        int id, int itemId, decimal quantity, Actor actor, CancellationToken cancellationToken) =>
        ChangeItemsAsync(id, actor, (items, _) =>
        {
            var item = items.SingleOrDefault(i => i.Id == itemId);
            if (item is null)
            {
                return Task.FromResult<Failure?>(ItemNotFound);
            }

            if (CheckQuantity(quantity) is { } wrong)
            {
                return Task.FromResult<Failure?>(wrong);
            }

            item.Quantity = quantity;
            return Task.FromResult<Failure?>(null);
        }, cancellationToken);

    public Task<Result<AppointmentDetails>> RemoveItemAsync(
        int id, int itemId, Actor actor, CancellationToken cancellationToken) =>
        ChangeItemsAsync(id, actor, (items, _) =>
        {
            var item = items.SingleOrDefault(i => i.Id == itemId);
            if (item is null)
            {
                return Task.FromResult<Failure?>(ItemNotFound);
            }

            appointments.Remove(item);
            items.Remove(item);
            return Task.FromResult<Failure?>(null);
        }, cancellationToken);

    public Task<Result<AppointmentDetails>> SavePrescriptionAsync(
        int id, int? prescriptionId, PrescriptionData data, Actor actor, CancellationToken cancellationToken) =>
        AppointmentChange.RunAsync(appointments, unitOfWork, id, actor, async appointment =>
        {
            if (!appointment.AcceptsRecords)
            {
                return Finished;
            }

            var prescription = prescriptionId is null
                ? new Prescription { AppointmentId = id, Dosage = "", Frequency = "", DurationDays = 0 }
                : await appointments.FindPrescriptionAsync(id, prescriptionId.Value, cancellationToken);
            if (prescription is null)
            {
                return PrescriptionNotFound;
            }

            // A prescription keeps its drug even after the medication is deactivated.
            if (prescription.MedicationId != data.MedicationId
                && await catalog.FindMedicationAsync(data.MedicationId, cancellationToken) is not { IsActive: true })
            {
                return new Failure(FailureKind.Invalid, "Choose an active medication.", "MedicationId");
            }

            prescription.MedicationId = data.MedicationId;
            prescription.Dosage = data.Dosage.Trim();
            prescription.Frequency = data.Frequency.Trim();
            prescription.DurationDays = data.DurationDays;
            if (prescriptionId is null)
            {
                appointments.Add(prescription);
            }

            return null;
        }, cancellationToken);

    public Task<Result<AppointmentDetails>> RemovePrescriptionAsync(
        int id, int prescriptionId, Actor actor, CancellationToken cancellationToken) =>
        AppointmentChange.RunAsync(appointments, unitOfWork, id, actor, async appointment =>
        {
            if (!appointment.AcceptsRecords)
            {
                return Finished;
            }

            var prescription = await appointments.FindPrescriptionAsync(id, prescriptionId, cancellationToken);
            if (prescription is null)
            {
                return PrescriptionNotFound;
            }

            appointments.Remove(prescription);
            return null;
        }, cancellationToken);

    // Every change of items goes through here, so that the total is checked and audited with it.
    private Task<Result<AppointmentDetails>> ChangeItemsAsync(
        int id, Actor actor, Func<List<LineItem>, int?, Task<Failure?>> change, CancellationToken cancellationToken) =>
        AppointmentChange.RunAsync(appointments, unitOfWork, id, actor, async appointment =>
        {
            if (appointment.Status is not (AppointmentStatus.InProgress or AppointmentStatus.OnHold))
            {
                return new Failure(FailureKind.Conflict, "Items can change only during treatment.");
            }

            var (before, paid) = await appointments.GetAmountsAsync(id, cancellationToken);
            List<LineItem> items = [.. await appointments.ListItemsAsync(id, cancellationToken)];
            if (await change(items, appointment.DoctorId) is { } failure)
            {
                return failure;
            }

            var after = items.Sum(i => LineItem.Amount(i.Quantity, i.UnitPrice));
            if (after < paid)
            {
                // A veterinarian is told nothing about money.
                return new Failure(FailureKind.Conflict, actor.IsVeterinarian
                    ? "This item cannot be removed or reduced. Ask an administrator."
                    : "The total cannot fall below what has been paid.");
            }

            if (after != before)
            {
                appointments.AddAudit(new AuditEntry
                {
                    AppointmentId = id,
                    EmployeeId = actor.EmployeeId,
                    At = timeProvider.GetUtcNow(),
                    Action = AuditEntry.TotalChange,
                    OldValue = before.ToString("0.00", CultureInfo.InvariantCulture),
                    NewValue = after.ToString("0.00", CultureInfo.InvariantCulture),
                });
            }

            return null;
        }, cancellationToken);

    private static Failure? CheckQuantity(decimal quantity) =>
        quantity <= 0 || decimal.Round(quantity, 3) != quantity
            ? new Failure(FailureKind.Invalid, "Quantity must be positive, with at most three decimals.", "Quantity")
            : null;

    public Task<Result<AppointmentDetails>> AddWeightAsync(
        int id, decimal kilograms, Actor actor, CancellationToken cancellationToken) =>
        AppointmentChange.RunAsync(appointments, unitOfWork, id, actor, appointment =>
        {
            if (!appointment.AcceptsRecords)
            {
                return Task.FromResult<Failure?>(Finished);
            }

            if (decimal.Round(kilograms, PetWeight.KilogramsScale) != kilograms)
            {
                return Task.FromResult<Failure?>(
                    new(FailureKind.Invalid, "Weight can have at most three decimal places.", "Kilograms"));
            }

            pets.AddWeight(new PetWeight
            {
                PetId = appointment.PetId,
                AppointmentId = appointment.Id,
                Kilograms = kilograms,
                MeasuredOn = DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime),
            });
            return Task.FromResult<Failure?>(null);
        }, cancellationToken);


    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
