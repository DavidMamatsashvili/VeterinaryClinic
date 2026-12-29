using VeterinaryClinic.Api.Application.Owners;

namespace VeterinaryClinic.Api.Application.Interfaces.Services;

/// <summary>Manages owner records. Deleting an owner means archiving the record.</summary>
public interface IOwnerService
{
    Task<IReadOnlyList<OwnerDetails>> ListAsync(bool archived, CancellationToken cancellationToken);

    Task<OwnerDetails?> FindAsync(int id, CancellationToken cancellationToken);

    Task<OwnerResult> CreateAsync(OwnerData data, CancellationToken cancellationToken);

    /// <summary>Refused while the owner is archived.</summary>
    Task<OwnerResult> UpdateAsync(int id, OwnerData data, CancellationToken cancellationToken);

    /// <summary>Archiving an archived owner changes nothing.</summary>
    Task<OwnerResult> ArchiveAsync(int id, CancellationToken cancellationToken);

    /// <summary>Restoring an active owner changes nothing.</summary>
    Task<OwnerResult> RestoreAsync(int id, CancellationToken cancellationToken);
}
