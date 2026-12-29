using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Application.Owners;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Services;

public sealed class OwnerService(
    IOwnerRepository owners,
    IAppointmentRepository appointments,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IOwnerService
{
    private static readonly Failure OwnerNotFound = new(FailureKind.NotFound, "Owner not found.");

    public Task<IReadOnlyList<OwnerDetails>> ListAsync(bool archived, CancellationToken cancellationToken) =>
        owners.ListDetailsAsync(archived, cancellationToken);

    public Task<OwnerDetails?> FindAsync(int id, CancellationToken cancellationToken) =>
        owners.FindDetailsAsync(id, cancellationToken);

    public async Task<OwnerResult> CreateAsync(OwnerData data, CancellationToken cancellationToken)
    {
        var owner = new Owner { FullName = data.FullName.Trim(), Phone = data.Phone.Trim() };
        Apply(data, owner);
        owners.Add(owner);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ResultOf(owner);
    }

    public async Task<OwnerResult> UpdateAsync(int id, OwnerData data, CancellationToken cancellationToken)
    {
        var owner = await owners.FindAsync(id, cancellationToken);
        if (owner is null)
        {
            return OwnerNotFound;
        }

        if (owner.ArchivedAt is not null)
        {
            return new Failure(FailureKind.Conflict, "An archived owner cannot be changed. Restore the owner first.");
        }

        Apply(data, owner);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ResultOf(owner);
    }

    public async Task<OwnerResult> ArchiveAsync(int id, CancellationToken cancellationToken)
    {
        // Locked, so that nothing can be booked between the check and the change.
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        if (!await appointments.TryLockSchedulingAsync(cancellationToken))
        {
            return AppointmentChange.Busy;
        }

        if (await appointments.HasOpenForOwnerAsync(id, cancellationToken))
        {
            return new Failure(FailureKind.Conflict, "An owner with open appointments cannot be archived.");
        }

        var result = await SetArchivedAsync(id, true, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public Task<OwnerResult> RestoreAsync(int id, CancellationToken cancellationToken) =>
        SetArchivedAsync(id, false, cancellationToken);

    private async Task<OwnerResult> SetArchivedAsync(int id, bool archived, CancellationToken cancellationToken)
    {
        var owner = await owners.FindAsync(id, cancellationToken);
        if (owner is null)
        {
            return OwnerNotFound;
        }

        if (owner.ArchivedAt is not null != archived)
        {
            owner.ArchivedAt = archived ? timeProvider.GetUtcNow() : null;
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return ResultOf(owner);
    }

    private static void Apply(OwnerData data, Owner owner)
    {
        owner.FullName = data.FullName.Trim();
        owner.Phone = data.Phone.Trim();
        owner.Email = string.IsNullOrWhiteSpace(data.Email) ? null : data.Email.Trim();
    }

    private static OwnerResult ResultOf(Owner owner) =>
        new(new OwnerDetails(owner.Id, owner.FullName, owner.Phone, owner.Email, owner.ArchivedAt), null);
}
