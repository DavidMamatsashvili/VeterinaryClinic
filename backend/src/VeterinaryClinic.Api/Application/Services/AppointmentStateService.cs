using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;
using Status = VeterinaryClinic.Api.Domain.AppointmentStatus;

namespace VeterinaryClinic.Api.Application.Services;

/// <summary>
/// The appointment lifecycle of TASK.md section 4. Every allowed edge is listed here with the role that may
/// take it and its guard; any other pair is refused. A veterinarian must also be the assigned doctor.
/// </summary>
public sealed class AppointmentStateService(
    IAppointmentRepository appointments,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IAppointmentStateService
{
    private delegate Failure? Guard(Appointment appointment, string? reason);

    private static readonly Dictionary<(Status From, Status To), (EmployeeRole Role, Guard Guard)> Forward = new()
    {
        // Guard: none.
        [(Status.Booking, Status.CheckIn)] = (EmployeeRole.Administrator, None),
        // Guard: none beyond the role, which needs an assigned doctor.
        [(Status.CheckIn, Status.InProgress)] = (EmployeeRole.Veterinarian, None),
        // Guard: none.
        [(Status.InProgress, Status.OnHold)] = (EmployeeRole.Veterinarian, None),
        [(Status.OnHold, Status.InProgress)] = (EmployeeRole.Veterinarian, None),
        [(Status.InProgress, Status.Ready)] = (EmployeeRole.Veterinarian, None),
        // Guard: a reason, and treatment never started.
        // A started visit, begun by mistake, only while nothing clinical is recorded (checked below).
        [(Status.Booking, Status.Cancelled)] = (EmployeeRole.Administrator, Cancellable),
        [(Status.CheckIn, Status.Cancelled)] = (EmployeeRole.Administrator, Cancellable),
        [(Status.InProgress, Status.Cancelled)] = (EmployeeRole.Administrator, Cancellable),
        [(Status.OnHold, Status.Cancelled)] = (EmployeeRole.Administrator, Cancellable),
        // Guard: the balance is zero.
        [(Status.Ready, Status.Paid)] = (EmployeeRole.Administrator, None),
        // Guard: none. Closed has no edge out.
        [(Status.Paid, Status.Closed)] = (EmployeeRole.Administrator, None),
    };

    // Rollbacks, separate from the forward edges: one step, for an administrator, always audited. Closed and
    // Cancelled cannot be left. Payments, items and records stay as they are.
    private static readonly Dictionary<Status, Status> Back = new()
    {
        [Status.CheckIn] = Status.Booking,
        [Status.InProgress] = Status.CheckIn,
        [Status.OnHold] = Status.InProgress,
        [Status.Ready] = Status.InProgress,
        [Status.Paid] = Status.Ready,
    };

    public Task<Result<AppointmentDetails>> RollbackAsync(
        int id, Actor actor, CancellationToken cancellationToken) =>
        AppointmentChange.RunAsync(appointments, unitOfWork, id, actor, appointment =>
        {
            var from = appointment.Status;
            if (actor.Role != EmployeeRole.Administrator)
            {
                return Task.FromResult<Failure?>(
                    new(FailureKind.Forbidden, "Only the Administrator can roll back."));
            }

            if (!Back.TryGetValue(from, out var to))
            {
                return Task.FromResult<Failure?>(
                    new(FailureKind.Conflict, $"An appointment in {from} cannot be rolled back."));
            }

            appointment.Status = to;
            Audit(appointment, actor, AuditEntry.Rollback, from, to);
            return Task.FromResult<Failure?>(null);
        }, cancellationToken);

    public Task<Result<AppointmentDetails>> TransitionAsync(
        int id, Status to, string? reason, Actor actor, CancellationToken cancellationToken) =>
        AppointmentChange.RunAsync(appointments, unitOfWork, id, actor, async appointment =>
        {
            var from = appointment.Status;
            if (!Forward.TryGetValue((from, to), out var edge))
            {
                return new(FailureKind.Conflict, $"An appointment cannot go from {from} to {to}.");
            }

            if (edge.Role != actor.Role)
            {
                return new(FailureKind.Forbidden, $"Only the {edge.Role} can do this.");
            }

            // Guard of every veterinarian edge: the assigned doctor.
            if (edge.Role == EmployeeRole.Veterinarian && appointment.DoctorId != actor.EmployeeId)
            {
                return AppointmentChange.NotAssigned;
            }

            if (edge.Guard(appointment, reason) is { } refusal)
            {
                return refusal;
            }

            if (to == Status.Cancelled && appointment.HasStarted
                && (appointment.Anamnesis ?? appointment.Diagnosis ?? appointment.ExaminationNotes) is not null
                    | await appointments.HasRecordsAsync(appointment.Id, cancellationToken))
            {
                return new(FailureKind.Conflict, "A started visit with clinical records cannot be cancelled.");
            }

            // The zero-balance guard reads the amounts under the same lock as payments and items.
            if (to == Status.Paid)
            {
                var (total, paid) = await appointments.GetAmountsAsync(appointment.Id, cancellationToken);
                if (total != paid)
                {
                    return new(FailureKind.Conflict, "An appointment with a balance cannot be Paid.");
                }
            }

            appointment.Status = to;
            appointment.HasStarted |= to == Status.InProgress;
            appointment.CancellationReason = to == Status.Cancelled ? reason!.Trim() : null;
            Audit(appointment, actor, AuditEntry.StatusChange, from, to);
            return null;
        }, cancellationToken);

    private void Audit(Appointment appointment, Actor actor, string action, Status from, Status to) =>
        appointments.AddAudit(new AuditEntry
        {
            AppointmentId = appointment.Id,
            EmployeeId = actor.EmployeeId,
            At = timeProvider.GetUtcNow(),
            Action = action,
            OldValue = from.ToString(),
            NewValue = to.ToString(),
        });

    private static Failure? None(Appointment appointment, string? reason) => null;

    private static Failure? Cancellable(Appointment appointment, string? reason)
    {

        return string.IsNullOrWhiteSpace(reason)
            ? new(FailureKind.Invalid, "A reason is required to cancel.", "Reason")
            : null;
    }
}
