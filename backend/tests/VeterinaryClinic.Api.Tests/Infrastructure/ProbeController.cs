using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Tests.Infrastructure;

[ApiController]
[Route("api/test-probe")]
public sealed class ProbeController : ControllerBase
{
    [HttpGet("administrator")]
    [Authorize(Roles = Roles.Administrator)]
    public IActionResult AdministratorOnly() => Ok();

    [HttpGet("veterinarian")]
    [Authorize(Roles = Roles.Veterinarian)]
    public IActionResult VeterinarianOnly() => Ok();

    // Declares nothing, so the deny-by-default policy applies.
    [HttpGet("undeclared")]
    public IActionResult Undeclared() => Ok();

    [HttpPost("write")]
    [HttpPut("write")]
    [HttpPatch("write")]
    [HttpDelete("write")]
    [Authorize(Roles = Roles.Administrator)]
    public IActionResult Write() => Ok();
}
