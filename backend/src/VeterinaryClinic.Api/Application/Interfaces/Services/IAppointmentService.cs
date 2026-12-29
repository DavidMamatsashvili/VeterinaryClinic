using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Common;

namespace VeterinaryClinic.Api.Application.Interfaces.Services;

/// <summary>Booking and reading appointments. Veterinarians see only what concerns their patients.</summary>
public interface IAppointmentService
{
    /// <summary>A veterinarian is given the appointments assigned to them.</summary>
    Task<IReadOnlyList<AppointmentDetails>> ListAsync(
        AppointmentFilter filter, Actor actor, CancellationToken cancellationToken);

    Task<Result<AppointmentDetails>> FindAsync(int id, Actor actor, CancellationToken cancellationToken);

    Task<Result<AppointmentDetails>> BookAsync(
        int petId, BookingData data, Actor actor, CancellationToken cancellationToken);

    /// <summary>Booking details can change only in Booking.</summary>
    Task<Result<AppointmentDetails>> UpdateAsync(
        int id, BookingData data, Actor actor, CancellationToken cancellationToken);

    /// <summary>The doctor can be assigned until treatment starts.</summary>
    Task<Result<AppointmentDetails>> AssignDoctorAsync(
        int id, int doctorId, Actor actor, CancellationToken cancellationToken);

    /// <summary>Every visit of a pet, latest first, or a refusal when the pet may not be viewed.</summary>
    Task<Result<IReadOnlyList<AppointmentDetails>>> PetHistoryAsync(
        int petId, Actor actor, CancellationToken cancellationToken);

    /// <summary>The visits booked under an owner, latest first.</summary>
    Task<IReadOnlyList<AppointmentDetails>> OwnerHistoryAsync(int ownerId, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<Vaccination>>> VaccinationsAsync(
        int petId, Actor actor, CancellationToken cancellationToken);

    /// <summary>Administrators see every pet, veterinarians the pets of their appointments.</summary>
    Task<bool> CanViewPetAsync(int petId, Actor actor, CancellationToken cancellationToken);
}
