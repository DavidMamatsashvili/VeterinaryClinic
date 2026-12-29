using Microsoft.EntityFrameworkCore;
using VeterinaryClinic.Api.Application.Files;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Application.Pets;
using VeterinaryClinic.Api.Application.Search;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Infrastructure.Persistence;

namespace VeterinaryClinic.Api.Infrastructure.Repositories;

public sealed class PetRepository(ClinicDbContext database) : IPetRepository
{
    public async Task<IReadOnlyList<PetDetails>> ListByOwnerAsync(
        int ownerId, bool archived, CancellationToken cancellationToken) =>
        await Details(database.Pets
                .Where(p => p.OwnerId == ownerId && p.ArchivedAt != null == archived)
                .OrderBy(p => p.Name)
                .ThenBy(p => p.Id))
            .ToListAsync(cancellationToken);

    public Task<PetDetails?> FindDetailsAsync(int id, CancellationToken cancellationToken) =>
        Details(database.Pets.Where(p => p.Id == id)).SingleOrDefaultAsync(cancellationToken);

    public Task<Pet?> FindAsync(int id, CancellationToken cancellationToken) =>
        database.Pets.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    public void Add(Pet pet) => database.Pets.Add(pet);

    public async Task<IReadOnlyList<PetMatch>> SearchAsync(
        string term, int limit, CancellationToken cancellationToken) =>
        await database.Pets
            .Where(p => p.ArchivedAt == null && (p.Name.Contains(term) || p.ChipNumber!.Contains(term)))
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Take(limit)
            .Select(p => new PetMatch(p.Id, p.Name, p.ChipNumber, p.OwnerId, p.Owner.FullName))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<WeightEntry>> ListWeightsAsync(int petId, CancellationToken cancellationToken) =>
        await LatestFirst(petId)
            .Select(w => new WeightEntry(w.Id, w.MeasuredOn, w.Kilograms, w.AppointmentId))
            .ToListAsync(cancellationToken);

    public Task<DateOnly?> FindFirstWeightDateAsync(int petId, CancellationToken cancellationToken) =>
        database.PetWeights
            .Where(w => w.PetId == petId)
            .MinAsync(w => (DateOnly?)w.MeasuredOn, cancellationToken);

    public void AddWeight(PetWeight weight) => database.PetWeights.Add(weight);

    public async Task<IReadOnlyList<PhotoDetails>> ListPhotosAsync(int petId, CancellationToken cancellationToken) =>
        await database.PetPhotos
            .Where(p => p.PetId == petId)
            .OrderByDescending(p => p.Id)
            .Select(p => new PhotoDetails(p.Id, p.UploadedAt))
            .ToListAsync(cancellationToken);

    public Task<PetPhoto?> FindPhotoAsync(int petId, int id, CancellationToken cancellationToken) =>
        database.PetPhotos.SingleOrDefaultAsync(p => p.Id == id && p.PetId == petId, cancellationToken);

    public void AddPhoto(PetPhoto photo) => database.PetPhotos.Add(photo);

    // The latest date; of two entries for one day, the one recorded later.
    private IQueryable<PetWeight> LatestFirst(int petId) =>
        database.PetWeights
            .Where(w => w.PetId == petId)
            .OrderByDescending(w => w.MeasuredOn)
            .ThenByDescending(w => w.Id);

    private IQueryable<PetDetails> Details(IQueryable<Pet> pets) =>
        pets.Select(p => new PetDetails(
            p.Id,
            p.Name,
            p.Species,
            p.Sex,
            p.Breed,
            p.DateOfBirth,
            p.Coloring,
            p.ChipNumber,
            p.ArchivedAt,
            new PetOwner(p.OwnerId, p.Owner.FullName, p.Owner.ArchivedAt != null),
            database.PetWeights
                .Where(w => w.PetId == p.Id)
                .OrderByDescending(w => w.MeasuredOn)
                .ThenByDescending(w => w.Id)
                .Select(w => new WeightEntry(w.Id, w.MeasuredOn, w.Kilograms, w.AppointmentId))
                .FirstOrDefault()));
}
