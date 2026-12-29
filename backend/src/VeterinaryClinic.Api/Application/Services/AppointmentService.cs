using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Services;

public sealed class AppointmentService(
    IAppointmentRepository appointments,
    IPetRepository pets,
    IEmployeeRepository employees,
    IUnitOfWork unitOfWork) : IAppointmentService
{
    public async Task<IReadOnlyList<AppointmentDetails>> ListAsync(
        AppointmentFilter filter, Actor actor, CancellationToken cancellationToken) =>
        Seen(
            await appointments.ListAsync(
                actor.IsVeterinarian ? filter with { DoctorId = actor.EmployeeId } : filter, cancellationToken),
            actor);

    private static IReadOnlyList<AppointmentDetails> Seen(IReadOnlyList<AppointmentDetails> list, Actor actor) =>
        [.. list.Select(a => a.For(actor))];

    public async Task<Result<AppointmentDetails>> FindAsync(
        int id, Actor actor, CancellationToken cancellationToken)
    {
        if (await appointments.FindDetailsAsync(id, cancellationToken) is not { } appointment)
        {
            return AppointmentChange.NotFound;
        }

        // A patient's other visits are part of the history a veterinarian needs.
        // The assigned visit itself can always be read; the pet's other visits need a live assignment.
        return appointment.DoctorId == actor.EmployeeId
            || await CanViewPetAsync(appointment.PetId, actor, cancellationToken)
                ? Result<AppointmentDetails>.Success(appointment.For(actor))
                : AppointmentChange.NotAssigned;
    }

    public async Task<Result<IReadOnlyList<AppointmentDetails>>> PetHistoryAsync(
        int petId, Actor actor, CancellationToken cancellationToken) =>
        await CanViewPetAsync(petId, actor, cancellationToken)
            ? Result<IReadOnlyList<AppointmentDetails>>.Success(
                Seen(await appointments.ListAsync(new AppointmentFilter(PetId: petId), cancellationToken), actor))
            : AppointmentChange.NotAssigned;

    public Task<IReadOnlyList<AppointmentDetails>> OwnerHistoryAsync(
        int ownerId, CancellationToken cancellationToken) =>
        appointments.ListAsync(new AppointmentFilter(OwnerId: ownerId), cancellationToken);

    public async Task<Result<IReadOnlyList<Vaccination>>> VaccinationsAsync(
        int petId, Actor actor, CancellationToken cancellationToken) =>
        await CanViewPetAsync(petId, actor, cancellationToken)
            ? Result<IReadOnlyList<Vaccination>>.Success(
                await appointments.ListVaccinationsAsync(petId, cancellationToken))
            : AppointmentChange.NotAssigned;

    public async Task<bool> CanViewPetAsync(int petId, Actor actor, CancellationToken cancellationToken) =>
        !actor.IsVeterinarian
        || await appointments.IsDoctorOfPetAsync(actor.EmployeeId, petId, cancellationToken);

    public async Task<Result<AppointmentDetails>> BookAsync(
        int petId, BookingData data, Actor actor, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        if (!await appointments.TryLockSchedulingAsync(cancellationToken))
        {
            return AppointmentChange.Busy;
        }

        var pet = await pets.FindDetailsAsync(petId, cancellationToken);
        if (pet is null)
        {
            return new Failure(FailureKind.Invalid, "Pet not found.", "PetId");
        }

        if (pet.ArchivedAt is not null || pet.Owner.IsArchived)
        {
            return new Failure(
                FailureKind.Conflict, "An appointment needs an active pet with an active owner.");
        }

        if (data.DoctorId is { } doctorId && await CheckDoctorAsync(doctorId, cancellationToken) is { } wrong)
        {
            return wrong;
        }

        if (data.DoctorId is { } chosen
            && await appointments.HasOverlapAsync(chosen, data.StartsAt, data.DurationMinutes, null, cancellationToken))
        {
            return Overlap;
        }

        var appointment = new Appointment
        {
            PetId = petId,
            OwnerId = pet.Owner.Id,
            AdministratorId = actor.EmployeeId,
            StartsAt = data.StartsAt,
            DurationMinutes = data.DurationMinutes,
            Complaint = data.Complaint.Trim(),
            DoctorId = data.DoctorId,
        };
        appointments.Add(appointment);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result<AppointmentDetails>.Success(
            (await appointments.FindDetailsAsync(appointment.Id, cancellationToken))!);
    }

    public Task<Result<AppointmentDetails>> UpdateAsync(
        int id, BookingData data, Actor actor, CancellationToken cancellationToken) =>
        AppointmentChange.RunAsync(appointments, unitOfWork, id, actor, async appointment =>
        {
            if (appointment.Status != AppointmentStatus.Booking)
            {
                return new Failure(FailureKind.Conflict, "Booking details can change only in Booking.");
            }

            if (data.DoctorId is { } doctorId && await CheckDoctorAsync(doctorId, cancellationToken) is { } wrong)
            {
                return wrong;
            }

            if (data.DoctorId is { } chosen && await CheckSlotAsync(
                chosen, data.StartsAt, data.DurationMinutes, id, cancellationToken) is { } taken)
            {
                return taken;
            }

            appointment.StartsAt = data.StartsAt;
            appointment.DurationMinutes = data.DurationMinutes;
            appointment.Complaint = data.Complaint.Trim();
            appointment.DoctorId = data.DoctorId;
            return null;
        }, cancellationToken);

    public Task<Result<AppointmentDetails>> AssignDoctorAsync(
        int id, int doctorId, Actor actor, CancellationToken cancellationToken) =>
        AppointmentChange.RunAsync(appointments, unitOfWork, id, actor, async appointment =>
        {
            // During treatment only to replace a doctor who can no longer treat.
            var replaceable = appointment.Status is AppointmentStatus.Booking or AppointmentStatus.CheckIn
                || (appointment.Status is AppointmentStatus.InProgress or AppointmentStatus.OnHold
                        or AppointmentStatus.Ready
                    && (appointment.DoctorId is not { } current
                        || await CheckDoctorAsync(current, cancellationToken) is not null));
            if (!replaceable)
            {
                return new Failure(FailureKind.Conflict, "The doctor can be changed only before treatment.");
            }

            if (await CheckDoctorAsync(doctorId, cancellationToken) is { } wrong)
            {
                return wrong;
            }

            if (await CheckSlotAsync(
                doctorId, appointment.StartsAt, appointment.DurationMinutes, id, cancellationToken) is { } taken)
            {
                return taken;
            }

            appointment.DoctorId = doctorId;
            return null;
        }, cancellationToken);

    private static readonly Failure Overlap =
        new(FailureKind.Conflict, "The doctor already has an appointment at that time.");

    // Under the scheduling lock, so that two bookings cannot both find the slot free.
    private async Task<Failure?> CheckSlotAsync(
        int doctorId, DateTime startsAt, int minutes, int id, CancellationToken cancellationToken)
    {
        if (!await appointments.TryLockSchedulingAsync(cancellationToken))
        {
            return AppointmentChange.Busy;
        }

        return await appointments.HasOverlapAsync(doctorId, startsAt, minutes, id, cancellationToken)
            ? Overlap
            : null;
    }

    private async Task<Failure?> CheckDoctorAsync(int doctorId, CancellationToken cancellationToken) =>
        await employees.FindAsync(doctorId, cancellationToken) is
        { IsActive: true, Role: EmployeeRole.Veterinarian }
            ? null
            : new Failure(FailureKind.Invalid, "The doctor must be an active veterinarian.", "DoctorId");
}
