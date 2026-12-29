using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Appointments;

public sealed record AppointmentDetails(
    int Id,
    DateTime StartsAt,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<AppointmentStatus>))]
    AppointmentStatus Status,
    string Complaint,
    int PetId,
    string PetName,
    int OwnerId,
    string OwnerName,
    string AdministratorName,
    int? DoctorId,
    string? DoctorName,
    string? Anamnesis,
    string? Diagnosis,
    string? ExaminationNotes,
    string? CancellationReason,
    bool HasStarted)
{
    public IReadOnlyList<LineItemDetails> Items { get; init; } = [];

    public IReadOnlyList<PrescriptionDetails> Prescriptions { get; init; } = [];

    public IReadOnlyList<PaymentDetails> Payments { get; init; } = [];

    public IReadOnlyList<AttachmentDetails> Attachments { get; init; } = [];

    public IReadOnlyList<CorrectionNoteDetails> CorrectionNotes { get; init; } = [];

    public int DurationMinutes { get; init; }

    /// <summary>False when the assigned doctor can no longer treat and another may be assigned.</summary>
    public bool DoctorAvailable { get; init; } = true;

    public bool AssignedToViewer { get; init; }

    public bool AmountsHidden { get; init; }

    public decimal? Total => AmountsHidden ? null : Items.Sum(i => i.Amount ?? 0);

    public decimal? Paid => AmountsHidden ? null : Payments.Sum(p => p.Amount);

    public decimal? Balance => Total - Paid;

    /// <summary>The appointment as this person may see it: veterinarians get no financial data.</summary>
    public AppointmentDetails For(Actor actor) => !actor.IsVeterinarian
        ? this
        : this with
        {
            AssignedToViewer = DoctorId == actor.EmployeeId,
            AmountsHidden = true,
            Items = [.. Items.Select(i => i with { UnitPrice = null })],
            Payments = [],
            CorrectionNotes = [],
        };
}

public sealed record LineItemDetails(
    int Id, int? ServiceId, int? MedicationId, string Name, decimal Quantity, decimal? UnitPrice, string PerformerName)
{
    public decimal? Amount => UnitPrice is { } price ? Domain.LineItem.Amount(Quantity, price) : null;
}

public sealed record LineItemData(int? ServiceId, int? MedicationId, decimal Quantity, int? PerformerId);

public sealed record PrescriptionDetails(
    int Id, int MedicationId, string MedicationName, string Dosage, string Frequency, int DurationDays);

public sealed record PrescriptionData(int MedicationId, string Dosage, string Frequency, int DurationDays);

/// <summary>A payment, or with <see cref="ReversesPaymentId"/> the reversal of one.</summary>
public sealed record PaymentDetails(
    int Id, decimal Amount, DateOnly PaidOn, int? ReversesPaymentId, string? Reason, string? RecordedBy);

public sealed record CorrectionNoteDetails(int Id, string Text, string RecordedBy, DateTimeOffset At);

public sealed record AttachmentDetails(int Id, string FileName, string ContentType);

public sealed record Vaccination(DateTime Date, string Name, int AppointmentId, string PerformerName);

public sealed record AppointmentFilter(
    AppointmentStatus? Status = null,
    DateOnly? Date = null,
    int? DoctorId = null,
    int? PetId = null,
    string? PetName = null,
    int? OwnerId = null);

public sealed record BookingData(DateTime StartsAt, string Complaint, int? DoctorId, int DurationMinutes);

public sealed record ClinicalData(string Complaint, string? Anamnesis, string? Diagnosis, string? ExaminationNotes);
