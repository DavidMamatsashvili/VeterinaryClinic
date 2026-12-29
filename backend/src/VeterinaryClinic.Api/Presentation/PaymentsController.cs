using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Presentation.Security;

namespace VeterinaryClinic.Api.Presentation;

public sealed class PaymentRequest
{
    [Required, Range(typeof(decimal), "0.01", Amounts.Maximum, ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? Amount { get; set; }
}

public sealed class ReversalRequest
{
    [Required, MaxLength(500)]
    public string Reason { get; set; } = string.Empty;
}

[ApiController]
[Route("api/appointments/{id:int}")]
[Authorize(Roles = Roles.Administrator)]
public sealed class PaymentsController(IPaymentService payments) : ControllerBase
{
    [HttpPost("payments/{paymentId:int}/reversal")]
    public async Task<ActionResult<AppointmentDetails>> ReverseAsync(
        int id, int paymentId, ReversalRequest request, CancellationToken cancellationToken) =>
        this.Respond(await payments.ReverseAsync(id, paymentId, request.Reason, User.ToActor(), cancellationToken));

    [HttpGet("invoice")]
    public async Task<ActionResult<AppointmentDetails>> InvoiceAsync(int id, CancellationToken cancellationToken) =>
        this.Respond(await payments.GetInvoiceAsync(id, cancellationToken));

    [HttpPost("payments")]
    public async Task<ActionResult<AppointmentDetails>> RecordAsync(
        int id, PaymentRequest request, CancellationToken cancellationToken) =>
        this.Respond(await payments.RecordAsync(id, request.Amount!.Value, User.ToActor(), cancellationToken));
}
