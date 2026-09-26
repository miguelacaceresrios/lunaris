using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Lunaris.Infrastructure.Inventory;

/// <summary>Periodically returns stock held by checkouts that were never paid.</summary>
internal sealed partial class ReservationExpiryWorker(
    InventoryService inventory,
    IOptions<InventoryOptions> options,
    TimeProvider clock,
    ILogger<ReservationExpiryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.ExpirySweepInterval, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                int expired;
                do
                {
                    expired = await inventory.ExpireDueAsync(stoppingToken);
                    if (expired > 0)
                    {
                        LogExpired(expired);
                    }
                }
                while (expired == options.Value.ExpiryBatchSize);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Keep the worker alive; the next tick retries.
                LogSweepFailed(ex);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Expired {Count} stock reservations")]
    private partial void LogExpired(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Reservation expiry sweep failed")]
    private partial void LogSweepFailed(Exception ex);
}
