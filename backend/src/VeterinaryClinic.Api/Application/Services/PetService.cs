using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Application.Pets;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Services;

public sealed class PetService(
    IPetRepository pets,
    IOwnerRepository owners,
    IAppointmentRepository appointments,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IPetService
{
    private static readonly Failure PetNotFound = new(FailureKind.NotFound, "Pet not found.");
    private static readonly Failure PetIsArchived =
        new(FailureKind.Conflict, "An archived pet cannot be changed. Restore the pet first.");

    public async Task<IReadOnlyList<PetDetails>?> ListByOwnerAsync(
        int ownerId, bool archived, CancellationToken cancellationToken) =>
        await owners.FindDetailsAsync(ownerId, cancellationToken) is null
            ? null
            : await pets.ListByOwnerAsync(ownerId, archived, cancellationToken);

    public Task<PetDetails?> FindAsync(int id, CancellationToken cancellationToken) =>
        pets.FindDetailsAsync(id, cancellationToken);

    public async Task<PetResult> RegisterAsync(int ownerId, PetData data, CancellationToken cancellationToken)
    {
        // The lock that archiving takes, so that the owner cannot be archived between check and save.
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        if (!await appointments.TryLockSchedulingAsync(cancellationToken))
        {
            return AppointmentChange.Busy;
        }

        if (await CheckNewOwnerAsync(ownerId, cancellationToken) is { } wrongOwner)
        {
            return wrongOwner;
        }

        if (CheckDateOfBirth(data.DateOfBirth) is { } wrongDate)
        {
            return wrongDate;
        }

        var pet = new Pet { OwnerId = ownerId, Name = data.Name.Trim(), Species = data.Species, Sex = data.Sex };
        Apply(data, pet);
        pets.Add(pet);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await ResultAsync(pet.Id, cancellationToken);
    }

    public async Task<PetResult> UpdateAsync(int id, PetData data, CancellationToken cancellationToken)
    {
        // The lock that archiving takes, so that the pet cannot be archived between check and save.
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        if (!await appointments.TryLockSchedulingAsync(cancellationToken))
        {
            return AppointmentChange.Busy;
        }

        var pet = await pets.FindAsync(id, cancellationToken);
        if (pet is null)
        {
            return PetNotFound;
        }

        if (pet.ArchivedAt is not null)
        {
            return PetIsArchived;
        }

        if (CheckDateOfBirth(data.DateOfBirth) is { } wrongDate)
        {
            return wrongDate;
        }

        if (data.DateOfBirth > await pets.FindFirstWeightDateAsync(id, cancellationToken))
        {
            return new Failure(
                FailureKind.Invalid,
                "Date of birth cannot be later than the first recorded weight.",
                nameof(PetData.DateOfBirth));
        }

        Apply(data, pet);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await ResultAsync(id, cancellationToken);
    }

    public async Task<PetResult> TransferAsync(int id, int newOwnerId, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        if (!await appointments.TryLockSchedulingAsync(cancellationToken))
        {
            return AppointmentChange.Busy;
        }

        var pet = await pets.FindAsync(id, cancellationToken);
        if (pet is null)
        {
            return PetNotFound;
        }

        if (pet.ArchivedAt is not null)
        {
            return PetIsArchived;
        }

        if (pet.OwnerId != newOwnerId)
        {
            if (await CheckNewOwnerAsync(newOwnerId, cancellationToken) is { } wrongOwner)
            {
                return wrongOwner;
            }

            // Open appointments stay booked under the previous owner, so they are finished first.
            if (await appointments.HasOpenForPetAsync(id, cancellationToken))
            {
                return new Failure(FailureKind.Conflict, "A pet with open appointments cannot be transferred.");
            }

            pet.OwnerId = newOwnerId;
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return await ResultAsync(id, cancellationToken);
    }

    public async Task<PetResult> ArchiveAsync(int id, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        if (!await appointments.TryLockSchedulingAsync(cancellationToken))
        {
            return AppointmentChange.Busy;
        }

        if (await appointments.HasOpenForPetAsync(id, cancellationToken))
        {
            return new Failure(FailureKind.Conflict, "A pet with open appointments cannot be archived.");
        }

        var result = await SetArchivedAsync(id, true, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public Task<PetResult> RestoreAsync(int id, CancellationToken cancellationToken) =>
        SetArchivedAsync(id, false, cancellationToken);

    public async Task<IReadOnlyList<WeightEntry>?> ListWeightsAsync(int petId, CancellationToken cancellationToken) =>
        await pets.FindDetailsAsync(petId, cancellationToken) is null
            ? null
            : await pets.ListWeightsAsync(petId, cancellationToken);

    public async Task<Failure?> AddWeightAsync(
        int petId, decimal kilograms, DateOnly measuredOn, CancellationToken cancellationToken)
    {
        // Locked against archiving, as an edit is.
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        if (!await appointments.TryLockSchedulingAsync(cancellationToken))
        {
            return AppointmentChange.Busy;
        }

        var pet = await pets.FindAsync(petId, cancellationToken);
        if (pet is null)
        {
            return PetNotFound;
        }

        if (pet.ArchivedAt is not null)
        {
            return PetIsArchived;
        }

        // Refused rather than rounded, so that what is stored is what was entered.
        if (decimal.Round(kilograms, PetWeight.KilogramsScale) != kilograms)
        {
            return new Failure(FailureKind.Invalid, "Weight can have at most three decimal places.", "Kilograms");
        }

        if (measuredOn > Today())
        {
            return new Failure(FailureKind.Invalid, "The weighing date cannot be in the future.", "MeasuredOn");
        }

        if (measuredOn < pet.DateOfBirth)
        {
            return new Failure(
                FailureKind.Invalid, "The weighing date cannot be before the date of birth.", "MeasuredOn");
        }

        pets.AddWeight(new PetWeight { PetId = petId, Kilograms = kilograms, MeasuredOn = measuredOn });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return null;
    }

    private async Task<PetResult> SetArchivedAsync(int id, bool archived, CancellationToken cancellationToken)
    {
        var pet = await pets.FindAsync(id, cancellationToken);
        if (pet is null)
        {
            return PetNotFound;
        }

        if (pet.ArchivedAt is not null != archived)
        {
            pet.ArchivedAt = archived ? timeProvider.GetUtcNow() : null;
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return await ResultAsync(id, cancellationToken);
    }

    /// <returns>Why a pet cannot be placed with this owner, or null when it can.</returns>
    private async Task<Failure?> CheckNewOwnerAsync(int ownerId, CancellationToken cancellationToken)
    {
        var owner = await owners.FindDetailsAsync(ownerId, cancellationToken);
        if (owner is null)
        {
            return new Failure(FailureKind.Invalid, "Owner not found.", "OwnerId");
        }

        return owner.ArchivedAt is null
            ? null
            : new Failure(FailureKind.Conflict, "An archived owner cannot be given a pet. Restore the owner first.");
    }

    // The clinic has one time zone, so today is the server's local date.
    private DateOnly Today() => DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);

    private Failure? CheckDateOfBirth(DateOnly? dateOfBirth) =>
        dateOfBirth > Today()
            ? new Failure(FailureKind.Invalid, "Date of birth cannot be in the future.", nameof(PetData.DateOfBirth))
            : null;

    private static void Apply(PetData data, Pet pet)
    {
        pet.Name = data.Name.Trim();
        pet.Species = data.Species;
        pet.Sex = data.Sex;
        pet.Breed = Optional(data.Breed);
        pet.DateOfBirth = data.DateOfBirth;
        pet.Coloring = Optional(data.Coloring);
        pet.ChipNumber = Optional(data.ChipNumber);
    }

    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private async Task<PetResult> ResultAsync(int id, CancellationToken cancellationToken) =>
        new(await pets.FindDetailsAsync(id, cancellationToken), null);
}
