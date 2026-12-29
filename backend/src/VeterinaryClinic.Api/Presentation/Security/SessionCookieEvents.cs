using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using VeterinaryClinic.Api.Application.Interfaces.Services;

namespace VeterinaryClinic.Api.Presentation.Security;

/// <summary>How the session cookie is checked and how a refused request is answered.</summary>
public sealed class SessionCookieEvents(ISessionService sessions) : CookieAuthenticationEvents
{
    // The cookie is accepted only while its session still exists on the server. The role comes from the
    // database on every request, never from the cookie.
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var sessionId = context.Principal.FindSessionId();
        var user = sessionId is null
            ? null
            : await sessions.FindUserAsync(sessionId.Value, context.HttpContext.RequestAborted);

        if (user is null)
        {
            context.RejectPrincipal();
            return;
        }

        context.ReplacePrincipal(SessionClaims.RequestPrincipal(sessionId!.Value, user));
    }

    // An API answers with a status code instead of redirecting to a sign-in page.
    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }

    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }
}
