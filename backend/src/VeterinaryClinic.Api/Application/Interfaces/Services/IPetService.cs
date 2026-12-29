using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Application.Pets;

namespace VeterinaryClinic.Api.Application.Interfaces.Services;

/// <summary>
/// Manages pets, their weight histories and ownership. Deleting a pet means archiving it, and an archived
/// pet cannot be changed until it is restored.
/// </summary>
public interface IPetService
{
    /// <returns>Null when there is no such owner.</returns>
    Task<IReadOnlyList<PetDetails>?> ListByOwnerAsync(
        int ownerId, bool archived, CancellationToken cancellationToken);

    Task<PetDetails?> FindAsync(int id, CancellationToken cancellationToken);

    /// <summary>Registers a pet under an active owner.</summary>
    Task<PetResult> RegisterAsync(int ownerId, PetData data, CancellationToken cancellationToken);

    Task<PetResult> UpdateAsync(int id, PetData data, CancellationToken cancellationToken);

    /// <summary>Moves the pet to another active owner. Its history moves with it.</summary>
    Task<PetResult> TransferAsync(int id, int newOwnerId, CancellationToken cancellationToken);

    /// <summary>Archiving an archived pet changes nothing.</summary>
    Task<PetResult> ArchiveAsync(int id, CancellationToken cancellationToken);

    /// <summary>Restoring an active pet changes nothing.</summary>
    Task<PetResult> RestoreAsync(int id, CancellationToken cancellationToken);

    /// <returns>The history, latest first, or null when there is no such pet.</returns>
    Task<IReadOnlyList<WeightEntry>?> ListWeightsAsync(int petId, CancellationToken cancellationToken);

    /// <returns>Null on success.</returns>
    Task<Failure?> AddWeightAsync(
        int petId, decimal kilograms, DateOnly measuredOn, CancellationToken cancellationToken);
}
