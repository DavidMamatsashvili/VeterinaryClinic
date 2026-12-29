using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Application.Pets;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Presentation.Security;

namespace VeterinaryClinic.Api.Presentation;

/// <summary>What veterinarians may also read, for the patients of their appointments.</summary>
[ApiController]
[Route("api/pets/{id:int}")]
[Authorize(Roles = Roles.Administrator + "," + Roles.Veterinarian)]
public sealed class PetRecordsController(IPetService pets, IAppointmentService appointments) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PetResponse>> GetAsync(int id, CancellationToken cancellationToken)
    {
        if (!await appointments.CanViewPetAsync(id, User.ToActor(), cancellationToken))
        {
            return Forbid();
        }

        return await pets.FindAsync(id, cancellationToken) is { } pet ? PetResponse.From(pet) : NotFound();
    }

    [HttpGet("weights")]
    public async Task<ActionResult<IReadOnlyList<WeightEntry>>> ListWeightsAsync(
        int id, CancellationToken cancellationToken)
    {
        if (!await appointments.CanViewPetAsync(id, User.ToActor(), cancellationToken))
        {
            return Forbid();
        }

        return await pets.ListWeightsAsync(id, cancellationToken) is { } weights ? Ok(weights) : NotFound();
    }
}
