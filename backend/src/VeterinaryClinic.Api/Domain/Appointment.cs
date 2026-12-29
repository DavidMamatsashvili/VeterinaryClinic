namespace VeterinaryClinic.Api.Domain;

public enum AppointmentStatus
{
    Booking = 1,
    CheckIn,
    InProgress,
    OnHold,
    Ready,
    Paid,
    Closed,
    Cancelled,
}

/// <summary>A visit. Only the state service writes <see cref="Status"/>.</summary>
public sealed class Appointment
{
    public int Id { get; set; }

    public int PetId { get; set; }

    public Pet Pet { get; set; } = null!;

    /// <summary>The owner the visit was booked under. It stays when the pet is transferred.</summary>
    public int OwnerId { get; set; }

    public Owner Owner { get; set; } = null!;

    /// <summary>Clinic local time.</summary>
    public required DateTime StartsAt { get; set; }

    public required string Complaint { get; set; }

    public const int DefaultDurationMinutes = 30;

    public int DurationMinutes { get; set; } = DefaultDurationMinutes;

    /// <summary>Clinical entries are made from check-in until the visit is closed or cancelled.</summary>
    public bool AcceptsRecords =>
        Status is not (AppointmentStatus.Booking or AppointmentStatus.Closed or AppointmentStatus.Cancelled);

    public AppointmentStatus Status { get; set; } = AppointmentStatus.Booking;

    public int AdministratorId { get; set; }

    public Employee Administrator { get; set; } = null!;

    public int? DoctorId { get; set; }

    public Employee? Doctor { get; set; }

    public string? Anamnesis { get; set; }

    public string? Diagnosis { get; set; }

    public string? ExaminationNotes { get; set; }

    public string? CancellationReason { get; set; }

    /// <summary>True once treatment has begun; such an appointment can no longer be cancelled.</summary>
    public bool HasStarted { get; set; }
}

/// <summary>A service or medication used at a visit, with the price of the moment it was added.</summary>
public sealed class LineItem
{
    public int Id { get; set; }

    public int AppointmentId { get; set; }

    public int? ServiceId { get; set; }

    public ClinicService? Service { get; set; }

    public int? MedicationId { get; set; }

    public Medication? Medication { get; set; }

    /// <summary>Copied when added, so that later catalog changes do not rewrite invoices or history.</summary>
    public required string Name { get; set; }

    public bool IsVaccination { get; set; }

    public required decimal Quantity { get; set; }

    public required decimal UnitPrice { get; set; }

    public int PerformerId { get; set; }

    public Employee Performer { get; set; } = null!;

    /// <summary>Each line is rounded to cents, and the total is the sum of the rounded lines.</summary>
    public static decimal Amount(decimal quantity, decimal unitPrice) =>
        Math.Round(quantity * unitPrice, 2, MidpointRounding.AwayFromZero);
}

public sealed class Prescription
{
    public int Id { get; set; }

    public int AppointmentId { get; set; }

    public int MedicationId { get; set; }

    public Medication Medication { get; set; } = null!;

    public required string Dosage { get; set; }

    public required string Frequency { get; set; }

    public required int DurationDays { get; set; }
}

/// <summary>Money received for a visit. Recorded once and not changed.</summary>
public sealed class Payment
{
    public int Id { get; set; }

    public int AppointmentId { get; set; }

    public required decimal Amount { get; set; }

    public required DateOnly PaidOn { get; set; }

    /// <summary>Set on a reversal, which carries the negative amount of the payment it cancels.</summary>
    public int? ReversesPaymentId { get; set; }

    public string? Reason { get; set; }

    public int? RecordedById { get; set; }

    public Employee? RecordedBy { get; set; }

    public DateTimeOffset? RecordedAt { get; set; }
}

/// <summary>An administrator's note about an error found after closing. The visit itself stays as it was.</summary>
public sealed class CorrectionNote
{
    public int Id { get; set; }

    public int AppointmentId { get; set; }

    public required string Text { get; set; }

    public int RecordedById { get; set; }

    public Employee RecordedBy { get; set; } = null!;

    public DateTimeOffset At { get; set; }
}

/// <summary>A photo, scan or test result. The file is stored outside the database and never removed.</summary>
public sealed class Attachment
{
    public int Id { get; set; }

    public int AppointmentId { get; set; }

    public required string FileName { get; set; }

    public required string ContentType { get; set; }

    public required string StoredName { get; set; }

    public DateTimeOffset UploadedAt { get; set; }
}

public sealed class PetPhoto
{
    public int Id { get; set; }

    public int PetId { get; set; }

    public required string ContentType { get; set; }

    public required string StoredName { get; set; }

    public DateTimeOffset UploadedAt { get; set; }
}

/// <summary>Who changed a status or an amount, and when. Entries are only added.</summary>
public sealed class AuditEntry
{
    public const string StatusChange = "Status";
    public const string Rollback = "Rollback";
    public const string TotalChange = "Total";
    public const string PaymentRecorded = "Payment";
    public const string PaymentReversed = "Reversal";

    public int Id { get; set; }

    public int AppointmentId { get; set; }

    public Appointment Appointment { get; set; } = null!;

    public int EmployeeId { get; set; }

    public DateTimeOffset At { get; set; }

    public required string Action { get; set; }

    public required string OldValue { get; set; }

    public required string NewValue { get; set; }
}
