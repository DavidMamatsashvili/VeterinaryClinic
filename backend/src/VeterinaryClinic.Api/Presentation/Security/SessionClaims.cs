using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using VeterinaryClinic.Api.Application.Authentication;
using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Presentation.Security;

/// <summary>Translates between sessions and claims. The cookie itself carries only the session id.</summary>
public static class SessionClaims
{
    private const string SessionId = "session_id";
    private const string FullName = "full_name";
    private const string EmployeeId = "employee_id";

    public static Actor ToActor(this ClaimsPrincipal principal) => new(
        int.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!),
        int.Parse(principal.FindFirstValue(EmployeeId)!),
        Enum.Parse<EmployeeRole>(principal.FindFirstValue(ClaimTypes.Role)!));

    public static ClaimsPrincipal CookiePrincipal(Guid sessionId) =>
        new(new ClaimsIdentity([new Claim(SessionId, sessionId.ToString())], CookieAuthenticationDefaults.AuthenticationScheme));

    public static ClaimsPrincipal RequestPrincipal(Guid sessionId, SessionUser user) =>
        new(new ClaimsIdentity(
            [
                new Claim(SessionId, sessionId.ToString()),
                new Claim(ClaimTypes.NameIdentifier, user.AccountId.ToString()),
                new Claim(ClaimTypes.Name, user.UserName),
                new Claim(FullName, user.FullName),
                new Claim(EmployeeId, user.EmployeeId.ToString()),
                new Claim(ClaimTypes.Role, user.Role.ToString()),
            ],
            CookieAuthenticationDefaults.AuthenticationScheme));

    public static Guid? FindSessionId(this ClaimsPrincipal? principal) =>
        Guid.TryParse(principal?.FindFirstValue(SessionId), out var id) ? id : null;

    public static string GetFullName(this ClaimsPrincipal principal) => principal.FindFirstValue(FullName)!;
}
