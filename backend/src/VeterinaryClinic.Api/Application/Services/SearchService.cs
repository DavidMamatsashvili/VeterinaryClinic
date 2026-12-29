using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Application.Search;

namespace VeterinaryClinic.Api.Application.Services;

public sealed class SearchService(IOwnerRepository owners, IPetRepository pets) : ISearchService
{
    private const int Limit = 50;

    public async Task<SearchResults> SearchAsync(string term, CancellationToken cancellationToken)
    {
        term = term.Trim();
        return term.Length == 0
            ? new SearchResults([], [])
            : new SearchResults(
                await owners.SearchAsync(term, Limit, cancellationToken),
                await pets.SearchAsync(term, Limit, cancellationToken));
    }
}
