namespace Lunaris.Infrastructure.Inventory;

public sealed class InventoryOptions
{
    public TimeSpan ReservationTtl { get; set; } = TimeSpan.FromMinutes(15);

    public TimeSpan ExpirySweepInterval { get; set; } = TimeSpan.FromSeconds(30);

    public int ExpiryBatchSize { get; set; } = 100;

    public int MaxConcurrencyAttempts { get; set; } = 10;
}
