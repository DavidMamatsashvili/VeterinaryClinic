using System.Globalization;
using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Services;

public sealed class PaymentService(
    IAppointmentRepository appointments,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IPaymentService
{
    public async Task<Result<AppointmentDetails>> GetInvoiceAsync(
        int appointmentId, CancellationToken cancellationToken)
    {
        if (await appointments.FindDetailsAsync(appointmentId, cancellationToken) is not { } appointment)
        {
            return AppointmentChange.NotFound;
        }

        return appointment.Status is AppointmentStatus.Ready or AppointmentStatus.Paid or AppointmentStatus.Closed
            ? Result<AppointmentDetails>.Success(appointment)
            : new Failure(FailureKind.Conflict, "An invoice is available once the appointment is Ready.");
    }

    public Task<Result<AppointmentDetails>> RecordAsync(
        int appointmentId, decimal amount, Actor actor, CancellationToken cancellationToken) =>
        AppointmentChange.RunAsync(appointments, unitOfWork, appointmentId, actor, async appointment =>
        {
            if (appointment.Status != AppointmentStatus.Ready)
            {
                return new Failure(FailureKind.Conflict, "Payments are recorded when the appointment is Ready.");
            }

            if (Money.Check(amount, "Amount") is { } wrong)
            {
                return wrong;
            }

            var (total, paid) = await appointments.GetAmountsAsync(appointmentId, cancellationToken);
            if (amount <= 0 || amount > total - paid)
            {
                return new Failure(
                    FailureKind.Invalid, "The amount must be more than zero and at most the balance.", "Amount");
            }

            Add(appointmentId, amount, paid, actor, null, null);
            return null;
        }, cancellationToken);

    public Task<Result<AppointmentDetails>> ReverseAsync(
        int appointmentId, int paymentId, string reason, Actor actor, CancellationToken cancellationToken) =>
        AppointmentChange.RunAsync(appointments, unitOfWork, appointmentId, actor, async appointment =>
        {
            if (appointment.Status != AppointmentStatus.Ready)
            {
                return new Failure(
                    FailureKind.Conflict, "Payments are reversed while Ready. Roll a Paid appointment back first.");
            }

            var payment = await appointments.FindPaymentAsync(appointmentId, paymentId, cancellationToken);
            if (payment is null)
            {
                return new Failure(FailureKind.NotFound, "Payment not found.");
            }

            if (payment.ReversesPaymentId is not null
                || await appointments.IsReversedAsync(paymentId, cancellationToken))
            {
                return new Failure(FailureKind.Conflict, "This entry cannot be reversed again.");
            }

            var (_, paid) = await appointments.GetAmountsAsync(appointmentId, cancellationToken);
            Add(appointmentId, -payment.Amount, paid, actor, paymentId, reason.Trim());
            return null;
        }, cancellationToken);

    private void Add(int appointmentId, decimal amount, decimal paid, Actor actor, int? reverses, string? reason)
    {
        var now = timeProvider.GetUtcNow();
        appointments.Add(new Payment
        {
            AppointmentId = appointmentId,
            Amount = amount,
            PaidOn = DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime),
            ReversesPaymentId = reverses,
            Reason = reason,
            RecordedById = actor.EmployeeId,
            RecordedAt = now,
        });
        appointments.AddAudit(new AuditEntry
        {
            AppointmentId = appointmentId,
            EmployeeId = actor.EmployeeId,
            At = now,
            Action = reverses is null ? AuditEntry.PaymentRecorded : AuditEntry.PaymentReversed,
            OldValue = paid.ToString("0.00", CultureInfo.InvariantCulture),
            NewValue = (paid + amount).ToString("0.00", CultureInfo.InvariantCulture),
        });
    }
}
