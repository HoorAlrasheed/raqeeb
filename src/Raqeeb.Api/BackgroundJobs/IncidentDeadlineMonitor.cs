using Microsoft.Extensions.Options;
using Raqeeb.Api.Options;
using Raqeeb.Api.Services;

namespace Raqeeb.Api.BackgroundJobs;

/// <summary>
/// Runs in the background for the life of the app and, on a fixed interval, flags open
/// incidents that passed their deadline, so nothing serious is quietly forgotten.
/// </summary>
public sealed class IncidentDeadlineMonitor(
    IServiceScopeFactory scopeFactory,
    IOptions<IncidentSlaOptions> options,
    TimeProvider clock,
    ILogger<IncidentDeadlineMonitor> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.MonitorEnabled)
        {
            logger.LogInformation("Incident deadline monitor is turned off.");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.CheckIntervalSeconds), clock);

        do
        {
            try
            {
                // Services that use the database live per scope, so each run gets a fresh one.
                await using var scope = scopeFactory.CreateAsyncScope();
                var incidents = scope.ServiceProvider.GetRequiredService<IncidentService>();
                var flagged = await incidents.FlagOverdueAsync(clock.GetUtcNow().UtcDateTime, stoppingToken);

                if (flagged > 0)
                {
                    logger.LogWarning("{Count} incident(s) passed their resolution deadline.", flagged);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One failed run must not stop the monitor; it tries again next tick.
                logger.LogError(ex, "Incident deadline check failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
