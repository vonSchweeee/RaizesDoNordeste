using Microsoft.Extensions.Hosting;

namespace RaizesDoNordeste.Infrastructure.Persistence.Seeding;

public sealed class DatabaseInitializationService(IServiceProvider services) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => services.InitializeDatabaseAsync(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
