using VeterinaryClinic.Api.Application.Search;

namespace VeterinaryClinic.Api.Application.Interfaces.Services;

public interface ISearchService
{
    /// <summary>Active owners and pets matching part of a name, phone or chip number.</summary>
    Task<SearchResults> SearchAsync(string term, CancellationToken cancellationToken);
}
