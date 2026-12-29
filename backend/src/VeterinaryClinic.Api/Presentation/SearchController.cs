using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Application.Search;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Presentation;

[ApiController]
[Route("api/search")]
[Authorize(Roles = Roles.Administrator)]
public sealed class SearchController(ISearchService search) : ControllerBase
{
    [HttpGet]
    public Task<SearchResults> SearchAsync(
        [FromQuery, Required, MaxLength(200)] string q, CancellationToken cancellationToken) =>
        search.SearchAsync(q, cancellationToken);
}
