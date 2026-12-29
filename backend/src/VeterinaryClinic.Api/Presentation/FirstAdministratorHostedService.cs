using VeterinaryClinic.Api.Application.Interfaces.Services;

namespace VeterinaryClinic.Api.Presentation;

/// <summary>Runs the first-administrator setup at startup, before requests are served.</summary>
public sealed class FirstAdministratorHostedService(IServiceScopeFactory scopeFactory) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        // A hosted service is a singleton, so the scoped seeder has to come from a scope of its own.
        await using var scope = scopeFactory.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IFirstAdministratorSeeder>().SeedAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
