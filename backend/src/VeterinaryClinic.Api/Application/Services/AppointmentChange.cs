using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Services;

/// <summary>
/// The one way an existing appointment is changed: in a transaction that holds the appointment's lock, so
/// that what was checked is still true when it is written. A veterinarian may change only their own.
/// </summary>
internal static class AppointmentChange
{
    public static readonly Failure NotFound = new(FailureKind.NotFound, "Appointment not found.");
    public static readonly Failure NotAssigned =
        new(FailureKind.Forbidden, "The appointment is not assigned to you.");

    public static readonly Failure Busy =
        new(FailureKind.Conflict, "Someone else is changing this. Try again.");

    public static async Task<Result<AppointmentDetails>> RunAsync(
        IAppointmentRepository appointments,
        IUnitOfWork unitOfWork,
        int id,
        Actor actor,
        Func<Appointment, Task<Failure?>> change,
        CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        if (!await appointments.TryLockAsync(id, cancellationToken))
        {
            return Busy;
        }

        var appointment = await appointments.FindAsync(id, cancellationToken);
        if (appointment is null)
        {
            return NotFound;
        }

        if (actor.IsVeterinarian && appointment.DoctorId != actor.EmployeeId)
        {
            return NotAssigned;
        }

        if (await change(appointment) is { } failure)
        {
            return failure;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result<AppointmentDetails>.Success(
            (await appointments.FindDetailsAsync(id, cancellationToken))!.For(actor));
    }
}
