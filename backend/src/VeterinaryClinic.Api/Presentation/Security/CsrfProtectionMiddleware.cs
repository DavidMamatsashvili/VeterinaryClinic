using Microsoft.AspNetCore.Antiforgery;

namespace VeterinaryClinic.Api.Presentation.Security;

/// <summary>
/// Requires a valid CSRF token on every request that is not GET, HEAD, OPTIONS or TRACE, so that new
/// endpoints are protected without declaring anything.
/// </summary>
public sealed class CsrfProtectionMiddleware(RequestDelegate next, IAntiforgery antiforgery)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var method = context.Request.Method;
        var isSafe = HttpMethods.IsGet(method) || HttpMethods.IsHead(method)
            || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method);

        if (!isSafe)
        {
            try
            {
                await antiforgery.ValidateRequestAsync(context);
            }
            catch (AntiforgeryValidationException)
            {
                await Results.Problem(title: "Missing or invalid CSRF token.", statusCode: StatusCodes.Status400BadRequest)
                    .ExecuteAsync(context);
                return;
            }
        }

        await next(context);
    }
}
