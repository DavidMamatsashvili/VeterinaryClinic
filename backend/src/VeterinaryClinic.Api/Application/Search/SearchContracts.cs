using VeterinaryClinic.Api.Application.Owners;

namespace VeterinaryClinic.Api.Application.Search;

public sealed record PetMatch(int Id, string Name, string? ChipNumber, int OwnerId, string OwnerName);

public sealed record SearchResults(IReadOnlyList<OwnerDetails> Owners, IReadOnlyList<PetMatch> Pets);
