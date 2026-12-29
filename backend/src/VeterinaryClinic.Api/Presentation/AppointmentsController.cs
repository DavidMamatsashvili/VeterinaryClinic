using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Presentation.Security;

namespace VeterinaryClinic.Api.Presentation;

public class AppointmentRequest
{
    [Required]
    public DateTime? StartsAt { get; set; }

    [Required, MaxLength(2000)]
    public string Complaint { get; set; } = string.Empty;

    public int? DoctorId { get; set; }

    [Range(5, 480)]
    public int? DurationMinutes { get; set; }

    public BookingData ToData() =>
        new(StartsAt!.Value, Complaint, DoctorId, DurationMinutes ?? Appointment.DefaultDurationMinutes);
}

public sealed class BookRequest : AppointmentRequest
{
    [Required]
    public int? PetId { get; set; }
}

public sealed class DoctorRequest
{
    [Required]
    public int? DoctorId { get; set; }
}

public sealed class TransitionRequest
{
    [Required]
    public string To { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Reason { get; set; }
}

[ApiController]
[Route("api/appointments")]
[Authorize(Roles = Roles.Administrator + "," + Roles.Veterinarian)]
public sealed class AppointmentsController(IAppointmentService appointments, IAppointmentStateService states)
    : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<AppointmentDetails>> ListAsync(
        [FromQuery] AppointmentStatus? status,
        [FromQuery] DateOnly? date,
        [FromQuery] int? doctorId,
        [FromQuery] int? petId,
        [FromQuery] string? pet,
        CancellationToken cancellationToken) =>
        appointments.ListAsync(
            new AppointmentFilter(status, date, doctorId, petId, pet), User.ToActor(), cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<AppointmentDetails>> GetAsync(int id, CancellationToken cancellationToken) =>
        this.Respond(await appointments.FindAsync(id, User.ToActor(), cancellationToken));

    [HttpPost]
    [Authorize(Roles = Roles.Administrator)]
    public async Task<ActionResult<AppointmentDetails>> BookAsync(
        BookRequest request, CancellationToken cancellationToken) =>
        this.Respond(await appointments.BookAsync(
            request.PetId!.Value, request.ToData(), User.ToActor(), cancellationToken));

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Administrator)]
    public async Task<ActionResult<AppointmentDetails>> UpdateAsync(
        int id, AppointmentRequest request, CancellationToken cancellationToken) =>
        this.Respond(await appointments.UpdateAsync(id, request.ToData(), User.ToActor(), cancellationToken));

    [HttpPut("{id:int}/doctor")]
    [Authorize(Roles = Roles.Administrator)]
    public async Task<ActionResult<AppointmentDetails>> AssignDoctorAsync(
        int id, DoctorRequest request, CancellationToken cancellationToken) =>
        this.Respond(await appointments.AssignDoctorAsync(
            id, request.DoctorId!.Value, User.ToActor(), cancellationToken));

    [HttpPost("{id:int}/rollback")]
    [Authorize(Roles = Roles.Administrator)]
    public async Task<ActionResult<AppointmentDetails>> RollbackAsync(int id, CancellationToken cancellationToken) =>
        this.Respond(await states.RollbackAsync(id, User.ToActor(), cancellationToken));

    [HttpPost("{id:int}/transitions")]
    public async Task<ActionResult<AppointmentDetails>> TransitionAsync(
        int id, TransitionRequest request, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<AppointmentStatus>(request.To, out var to) || !Enum.IsDefined(to)
            || to.ToString() != request.To)
        {
            return this.Refused(new Failure(FailureKind.Invalid, "Unknown status.", "To"));
        }

        return this.Respond(await states.TransitionAsync(
            id, to, request.Reason, User.ToActor(), cancellationToken));
    }
}
