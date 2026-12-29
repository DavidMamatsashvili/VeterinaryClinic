using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinaryClinic.Api.Application.Authentication;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Presentation.Security;

namespace VeterinaryClinic.Api.Presentation;

public sealed class SignInRequest
{
    [Required, MaxLength(UserAccount.UserNameMaxLength)]
    public string UserName { get; set; } = string.Empty;

    [Required, MaxLength(AuthenticationSettings.MaximumPasswordLength)]
    public string Password { get; set; } = string.Empty;
}

public sealed record CurrentUserResponse(string UserName, string FullName, string Role);

public sealed record CsrfTokenResponse(string Token);

[ApiController]
[Route("api/auth")]
public sealed class AuthController(ISessionService sessions, IAntiforgery antiforgery) : ControllerBase
{
    /// <summary>
    /// Returns the token to send in the X-CSRF-TOKEN header. It is bound to the signed-in user, so fetch
    /// a new one after signing in or out.
    /// </summary>
    [HttpGet("csrf-token")]
    [AllowAnonymous]
    public CsrfTokenResponse GetCsrfToken() => new(antiforgery.GetAndStoreTokens(HttpContext).RequestToken!);

    [HttpPost("sign-in")]
    [AllowAnonymous]
    public async Task<ActionResult<CurrentUserResponse>> SignInAsync(
        SignInRequest request, CancellationToken cancellationToken)
    {
        var result = await sessions.SignInAsync(
            request.UserName, request.Password, User.FindSessionId(), cancellationToken);
        if (result is null)
        {
            // The same answer for an unknown user name and a wrong password.
            return Problem(title: "Invalid user name or password.", statusCode: StatusCodes.Status401Unauthorized);
        }

        await HttpContext.SignInAsync(SessionClaims.CookiePrincipal(result.SessionId));
        return new CurrentUserResponse(result.User.UserName, result.User.FullName, result.User.Role.ToString());
    }

    [HttpPost("sign-out")]
    [Authorize]
    public async Task<IActionResult> SignOutSessionAsync(CancellationToken cancellationToken)
    {
        await sessions.EndAsync(User.FindSessionId()!.Value, cancellationToken);
        await HttpContext.SignOutAsync();
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize(Roles = Roles.Administrator + "," + Roles.Veterinarian)]
    public CurrentUserResponse GetCurrentUser() =>
        new(User.Identity!.Name!, User.GetFullName(), User.FindFirstValue(ClaimTypes.Role)!);
}
