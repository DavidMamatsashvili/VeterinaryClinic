using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Presentation.Security;

namespace VeterinaryClinic.Api.Presentation;

/// <summary>Visit history. It stays readable when the pet or owner is archived.</summary>
[ApiController]
[Route("api")]
[Authorize(Roles = Roles.Administrator + "," + Roles.Veterinarian)]
public sealed class HistoryController(IAppointmentService appointments) : ControllerBase
{
    [HttpGet("pets/{id:int}/history")]
    public async Task<ActionResult<IReadOnlyList<AppointmentDetails>>> PetAsync(
        int id, CancellationToken cancellationToken)
    {
        var result = await appointments.PetHistoryAsync(id, User.ToActor(), cancellationToken);
        return result.Failure is { } failure ? this.Refused(failure) : Ok(result.Value);
    }

    [HttpGet("pets/{id:int}/vaccinations")]
    public async Task<ActionResult<IReadOnlyList<Vaccination>>> VaccinationsAsync(
        int id, CancellationToken cancellationToken)
    {
        var result = await appointments.VaccinationsAsync(id, User.ToActor(), cancellationToken);
        return result.Failure is { } failure ? this.Refused(failure) : Ok(result.Value);
    }

    [HttpGet("owners/{id:int}/history")]
    [Authorize(Roles = Roles.Administrator)]
    public Task<IReadOnlyList<AppointmentDetails>> OwnerAsync(int id, CancellationToken cancellationToken) =>
        appointments.OwnerHistoryAsync(id, cancellationToken);
}
