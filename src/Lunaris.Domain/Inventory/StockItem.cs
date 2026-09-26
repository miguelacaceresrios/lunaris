namespace Lunaris.Domain.Inventory;

/// <summary>
/// Stock counters for one variant. Kept in its own row (not on ProductVariant) so catalog
/// edits never contend with checkout traffic on the same concurrency token.
/// Reserved units only move through <see cref="Reservation"/>, which is why the
/// reserve/commit/release operations are internal.
/// </summary>
public sealed class StockItem
{
    private StockItem() { }

    public StockItem(Guid variantId, int onHand)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(onHand);
        VariantId = variantId;
        OnHand = onHand;
    }

    public Guid VariantId { get; private set; }

    /// <summary>Physical units in the warehouse, including reserved ones.</summary>
    public int OnHand { get; private set; }

    /// <summary>Units held by active reservations (checkouts in progress).</summary>
    public int Reserved { get; private set; }

    public int Available => OnHand - Reserved;

    /// <summary>SQL Server rowversion used as optimistic concurrency token.</summary>
    public byte[] RowVersion { get; private set; } = [];

    /// <summary>Manual adjustment (restock, shrinkage). Fails if it would leave reserved units uncovered.</summary>
    public bool TryAdjustOnHand(int delta)
    {
        var next = (long)OnHand + delta;
        if (next < Reserved || next > int.MaxValue)
        {
            return false;
        }

        OnHand = (int)next;
        return true;
    }

    internal void Reserve(int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        if (quantity > Available)
        {
            throw new DomainException($"Cannot reserve {quantity} units of {VariantId}; only {Available} available.");
        }

        Reserved += quantity;
    }

    internal void ReleaseReserved(int quantity)
    {
        EnsureReserved(quantity);
        Reserved -= quantity;
    }

    internal void CommitReserved(int quantity)
    {
        EnsureReserved(quantity);
        Reserved -= quantity;
        OnHand -= quantity;
    }

    internal void TakeUnreserved(int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        if (quantity > Available)
        {
            throw new DomainException($"Cannot take {quantity} units of {VariantId}; only {Available} available.");
        }

        OnHand -= quantity;
    }

    private void EnsureReserved(int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        if (quantity > Reserved)
        {
            throw new DomainException($"Cannot move {quantity} reserved units of {VariantId}; only {Reserved} reserved.");
        }
    }
}
