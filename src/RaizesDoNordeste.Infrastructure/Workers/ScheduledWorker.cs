using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RaizesDoNordeste.Application.Maintenance;

namespace RaizesDoNordeste.Infrastructure.Workers;

public abstract class ScheduledWorker(IServiceScopeFactory scopeFactory, ILogger logger, TimeProvider timeProvider) : BackgroundService
{
    protected ILogger Logger { get; } = logger;

    protected abstract TimeSpan Interval { get; }

    protected abstract Task RunAsync(IServiceProvider services, CancellationToken cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await RunAsync(scope.ServiceProvider, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                Logger.LogError(exception, "Scheduled job {Worker} failed.", GetType().Name);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }
}

public sealed class PaymentReconciliationWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<WorkerOptions> options,
    ILogger<PaymentReconciliationWorker> logger,
    TimeProvider timeProvider) : ScheduledWorker(scopeFactory, logger, timeProvider)
{
    protected override TimeSpan Interval => TimeSpan.FromSeconds(Math.Max(1, options.Value.ReconciliationIntervalSeconds));

    protected override async Task RunAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var summary = await services.GetRequiredService<PaymentReconciliationService>().RunOnceAsync(cancellationToken);
        if (summary.Checked > 0 || summary.Refunded > 0)
        {
            Logger.LogInformation(
                "Payment reconciliation checked {Checked}, resolved {Resolved}, refunded {Refunded}.",
                summary.Checked,
                summary.Resolved,
                summary.Refunded);
        }
    }
}

public sealed class OrderExpirationWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<WorkerOptions> options,
    ILogger<OrderExpirationWorker> logger,
    TimeProvider timeProvider) : ScheduledWorker(scopeFactory, logger, timeProvider)
{
    protected override TimeSpan Interval => TimeSpan.FromSeconds(Math.Max(1, options.Value.ExpirationIntervalSeconds));

    protected override async Task RunAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var expired = await services.GetRequiredService<OrderExpirationService>().RunOnceAsync(cancellationToken);
        if (expired > 0)
        {
            Logger.LogInformation("Expired {Count} unpaid orders.", expired);
        }
    }
}
