using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using VeterinaryClinic.Api.Application.Authentication;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Application.Services;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Presentation.Security;

public static class SecuritySetup
{
    public const string SessionCookieName = "vc_session";
    public const string CsrfCookieName = "vc_csrf";
    public const string CsrfHeaderName = "X-CSRF-TOKEN";

    public static void AddClinicSecurity(this WebApplicationBuilder builder)
    {
        var services = builder.Services;

        // Local development runs over plain HTTP; everywhere else the cookies are sent over HTTPS only.
        var securePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;

        services.AddOptions<AuthenticationSettings>()
            .Bind(builder.Configuration.GetSection(AuthenticationSettings.SectionName))
            .Validate(s => s.SessionLifetime > TimeSpan.Zero, "Authentication:SessionLifetime must be positive.")
            .Validate(
                s => s.MinimumPasswordLength is >= AuthenticationSettings.LowestAllowedMinimumPasswordLength
                    and <= AuthenticationSettings.MaximumPasswordLength,
                $"Authentication:MinimumPasswordLength must be {AuthenticationSettings.LowestAllowedMinimumPasswordLength} " +
                $"to {AuthenticationSettings.MaximumPasswordLength}.")
            .Validate(
                s => s.MaxFailedSignIns > 0 && s.LockoutDuration > TimeSpan.Zero,
                "Authentication:MaxFailedSignIns and Authentication:LockoutDuration must be positive.")
            .ValidateOnStart();
        services.Configure<FirstAdministratorSettings>(
            builder.Configuration.GetSection(FirstAdministratorSettings.SectionName));

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher<UserAccount>, PasswordHasher<UserAccount>>();
        services.AddScoped<ISessionService, SessionService>();
        services.AddScoped<IFirstAdministratorSeeder, FirstAdministratorSeeder>();
        services.AddHostedService<FirstAdministratorHostedService>();
        services.AddScoped<SessionCookieEvents>();

        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = SessionCookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = securePolicy;
                options.SlidingExpiration = false;

                options.EventsType = typeof(SessionCookieEvents);
            });
        services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
            .Configure<IOptions<AuthenticationSettings>>(
                (cookie, settings) => cookie.ExpireTimeSpan = settings.Value.SessionLifetime);

        // Deny by default: an endpoint that declares nothing requires a signed-in user.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        services.AddAntiforgery(options =>
        {
            options.HeaderName = CsrfHeaderName;
            options.Cookie.Name = CsrfCookieName;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = securePolicy;
        });
    }
}
