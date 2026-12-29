using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Interfaces.Services;

/// <summary>The only writer of appointment status.</summary>
public interface IAppointmentStateService
{
    Task<Result<AppointmentDetails>> TransitionAsync(
        int id, AppointmentStatus to, string? reason, Actor actor, CancellationToken cancellationToken);

    /// <summary>Takes the appointment one step back. Only an administrator may.</summary>
    Task<Result<AppointmentDetails>> RollbackAsync(int id, Actor actor, CancellationToken cancellationToken);
}
