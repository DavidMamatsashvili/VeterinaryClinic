using VeterinaryClinic.Api.Application.Owners;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Interfaces.Repositories;

/// <summary>Owners. There is no way to remove one.</summary>
public interface IOwnerRepository
{
    /// <summary>Either the active or the archived owners, ordered by name.</summary>
    Task<IReadOnlyList<OwnerDetails>> ListDetailsAsync(bool archived, CancellationToken cancellationToken);

    /// <summary>The owner, whether archived or not.</summary>
    Task<OwnerDetails?> FindDetailsAsync(int id, CancellationToken cancellationToken);

    /// <summary>The owner, tracked so that the unit of work saves changes to it.</summary>
    Task<Owner?> FindAsync(int id, CancellationToken cancellationToken);

    void Add(Owner owner);

    /// <summary>Active owners whose name or phone contains the term; phone separators are ignored.</summary>
    Task<IReadOnlyList<OwnerDetails>> SearchAsync(string term, int limit, CancellationToken cancellationToken);
}
