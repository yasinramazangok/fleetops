using Microsoft.Extensions.Options;

namespace FleetOps.Api.Features.Connectivity;

/// <summary>Runs <see cref="ConnectivityService.RunOnceAsync"/> every <c>Connectivity:CheckIntervalSeconds</c>.</summary>
public sealed class ConnectivityMonitor(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IOptions<ConnectivityOptions> options,
    ILogger<ConnectivityMonitor> logger) : BackgroundService
{
    /// <summary>One check per tick, each in its own DI scope (fresh DbContext); a failed round is logged and skipped.</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.CheckIntervalSeconds), timeProvider);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var service = scope.ServiceProvider.GetRequiredService<ConnectivityService>();
                    await service.RunOnceAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // A failed round (e.g. database unavailable) must not stop the host; the next tick tries again.
                    logger.LogError(ex, "Connectivity check failed; retrying at the next interval.");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host is shutting down.
        }
    }
}
