using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace VeterinaryClinic.Api.Tests.Infrastructure;

public sealed class ClinicApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    public string? Environment { get; init; }

    public TimeProvider? Clock { get; init; }

    public ILoggerProvider? Logs { get; init; }

    public string AdministratorUserName { get; init; } = string.Empty;

    public string AdministratorPassword { get; init; } = string.Empty;

    public string AdministratorFullName { get; init; } = string.Empty;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);

        // Always set, so that the developer's own user secrets or environment variables never reach a test.
        builder.UseSetting("FirstAdministrator:UserName", AdministratorUserName);
        builder.UseSetting("FirstAdministrator:Password", AdministratorPassword);
        builder.UseSetting("FirstAdministrator:FullName", AdministratorFullName);
        builder.UseSetting("Authentication:SessionLifetime", "08:00:00");
        builder.UseSetting("Authentication:MinimumPasswordLength", "12");
        builder.UseSetting("Storage:Path", Path.Combine(Path.GetTempPath(), "VeterinaryClinic.Tests.Files"));

        if (Environment is not null)
        {
            builder.UseEnvironment(Environment);
        }

        if (Logs is not null)
        {
            builder.ConfigureLogging(logging =>
            {
                logging.AddProvider(Logs);
                logging.AddFilter<CapturingLoggerProvider>((_, _) => true);
            });
        }

        builder.ConfigureTestServices(services =>
        {
            // Endpoints that exist only in tests, to exercise the authorization rules.
            services.AddControllers().AddApplicationPart(typeof(ProbeController).Assembly);

            if (Clock is not null)
            {
                services.AddSingleton(Clock);
            }
        });
    }
}
