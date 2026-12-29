using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Common;

namespace VeterinaryClinic.Api.Application.Interfaces.Services;

public interface IPaymentService
{
    /// <summary>The invoice: a view of the visit's items, total and payments, from Ready onwards.</summary>
    Task<Result<AppointmentDetails>> GetInvoiceAsync(int appointmentId, CancellationToken cancellationToken);

    /// <summary>
    /// Cancels a wrongly recorded payment with a separate negative entry, while the appointment is Ready.
    /// The original is never changed.
    /// </summary>
    Task<Result<AppointmentDetails>> ReverseAsync(
        int appointmentId, int paymentId, string reason, Actor actor, CancellationToken cancellationToken);

    /// <summary>Records money received today for an appointment in Ready, up to its balance.</summary>
    Task<Result<AppointmentDetails>> RecordAsync(
        int appointmentId, decimal amount, Actor actor, CancellationToken cancellationToken);
}
