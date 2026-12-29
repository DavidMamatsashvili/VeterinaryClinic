using VeterinaryClinic.Api.Application.Files;
using VeterinaryClinic.Api.Application.Pets;
using VeterinaryClinic.Api.Application.Search;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Interfaces.Repositories;

/// <summary>Pets and their weight histories. There is no way to remove either.</summary>
public interface IPetRepository
{
    /// <summary>Either the active or the archived pets of an owner, ordered by name.</summary>
    Task<IReadOnlyList<PetDetails>> ListByOwnerAsync(int ownerId, bool archived, CancellationToken cancellationToken);

    /// <summary>The pet, whether archived or not.</summary>
    Task<PetDetails?> FindDetailsAsync(int id, CancellationToken cancellationToken);

    /// <summary>The pet, tracked so that the unit of work saves changes to it.</summary>
    Task<Pet?> FindAsync(int id, CancellationToken cancellationToken);

    void Add(Pet pet);

    /// <summary>Active pets whose name or chip number contains the term.</summary>
    Task<IReadOnlyList<PetMatch>> SearchAsync(string term, int limit, CancellationToken cancellationToken);

    /// <summary>The weight history, latest first.</summary>
    Task<IReadOnlyList<WeightEntry>> ListWeightsAsync(int petId, CancellationToken cancellationToken);

    Task<DateOnly?> FindFirstWeightDateAsync(int petId, CancellationToken cancellationToken);

    void AddWeight(PetWeight weight);

    Task<IReadOnlyList<PhotoDetails>> ListPhotosAsync(int petId, CancellationToken cancellationToken);

    Task<PetPhoto?> FindPhotoAsync(int petId, int id, CancellationToken cancellationToken);

    void AddPhoto(PetPhoto photo);
}
