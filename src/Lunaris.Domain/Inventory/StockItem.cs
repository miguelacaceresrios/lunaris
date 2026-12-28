namespace Lunaris.Domain.Inventory;

// Reserved units can only be moved by Reservation, hence the internal methods.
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

    public int OnHand { get; private set; }
    public int Reserved { get; private set; }
    public int Available => OnHand - Reserved;
    public byte[] RowVersion { get; private set; } = [];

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

    internal void PutBack(int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        OnHand = checked(OnHand + quantity);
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
