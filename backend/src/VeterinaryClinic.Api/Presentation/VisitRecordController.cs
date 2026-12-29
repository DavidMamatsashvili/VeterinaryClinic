using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Presentation.Security;

namespace VeterinaryClinic.Api.Presentation;

public sealed class ClinicalRequest
{
    [Required, MaxLength(2000)]
    public string Complaint { get; set; } = string.Empty;

    [MaxLength(4000)]
    public string? Anamnesis { get; set; }

    [MaxLength(4000)]
    public string? Diagnosis { get; set; }

    [MaxLength(4000)]
    public string? ExaminationNotes { get; set; }

    public ClinicalData ToData() => new(Complaint, Anamnesis, Diagnosis, ExaminationNotes);
}

public sealed class VisitWeightRequest
{
    [Required]
    [Range(typeof(decimal), "0.001", "2000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? Kilograms { get; set; }
}

[ApiController]
[Route("api/appointments/{id:int}")]
[Authorize(Roles = Roles.Veterinarian)]
public sealed class VisitRecordController(IVisitRecordService records) : ControllerBase
{
    [HttpPut("clinical")]
    public async Task<ActionResult<AppointmentDetails>> SaveClinicalAsync(
        int id, ClinicalRequest request, CancellationToken cancellationToken) =>
        this.Respond(await records.SaveClinicalAsync(id, request.ToData(), User.ToActor(), cancellationToken));

    [HttpPost("weight")]
    public async Task<ActionResult<AppointmentDetails>> AddWeightAsync(
        int id, VisitWeightRequest request, CancellationToken cancellationToken) =>
        this.Respond(await records.AddWeightAsync(id, request.Kilograms!.Value, User.ToActor(), cancellationToken));
}
