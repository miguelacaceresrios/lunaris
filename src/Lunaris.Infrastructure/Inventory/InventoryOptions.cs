namespace Lunaris.Infrastructure.Inventory;

public sealed class InventoryOptions
{
    /// <summary>How long a checkout holds stock before it is returned.</summary>
    public TimeSpan ReservationTtl { get; set; } = TimeSpan.FromMinutes(15);

    public TimeSpan ExpirySweepInterval { get; set; } = TimeSpan.FromSeconds(30);

    public int ExpiryBatchSize { get; set; } = 100;

    /// <summary>Attempts per operation when another transaction changed the same rows first.</summary>
    public int MaxConcurrencyAttempts { get; set; } = 10;
}
