namespace Lunaris.Domain.Inventory;

// Active -> Committed | Released | Expired.
// Released/Expired -> Committed is allowed for late payments if the stock is still there.
// Committed -> Released only when the shop cancels a paid order.
public sealed class Reservation
{
    private readonly List<ReservationLine> _lines = [];

    private Reservation() { }

    public Guid Id { get; private set; }
    public ReservationStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public IReadOnlyList<ReservationLine> Lines => _lines;
    public byte[] RowVersion { get; private set; } = [];

    // Variants missing from stock count as 0 available.
    public static ReservationAttempt TryCreate(
        IEnumerable<ReservationRequest> requests,
        IReadOnlyDictionary<Guid, StockItem> stock,
        DateTimeOffset now,
        TimeSpan ttl)
    {
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentNullException.ThrowIfNull(stock);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(ttl, TimeSpan.Zero);

        var merged = new Dictionary<Guid, int>();
        foreach (var request in requests)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(request.Quantity, nameof(requests));
            merged[request.VariantId] = checked(merged.GetValueOrDefault(request.VariantId) + request.Quantity);
        }

        if (merged.Count == 0)
        {
            throw new ArgumentException("A reservation needs at least one line.", nameof(requests));
        }

        var shortages = merged
            .Select(m => (VariantId: m.Key, Requested: m.Value, Available: stock.TryGetValue(m.Key, out var s) ? s.Available : 0))
            .Where(m => m.Requested > m.Available)
            .Select(m => new StockShortage(m.VariantId, m.Requested, m.Available))
            .ToList();

        if (shortages.Count > 0)
        {
            return ReservationAttempt.Failure(shortages);
        }

        var reservation = new Reservation
        {
            Id = Guid.CreateVersion7(),
            Status = ReservationStatus.Active,
            CreatedAt = now,
            ExpiresAt = now + ttl,
        };

        foreach (var (variantId, quantity) in merged)
        {
            stock[variantId].Reserve(quantity);
            reservation._lines.Add(new ReservationLine(reservation.Id, variantId, quantity));
        }

        return ReservationAttempt.Success(reservation);
    }

    public bool IsDue(DateTimeOffset now) => Status == ReservationStatus.Active && now >= ExpiresAt;

    // An Active reservation can still be committed after ExpiresAt if the sweep hasn't run:
    // the units are still held.
    public CommitResult Commit(IReadOnlyDictionary<Guid, StockItem> stock, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(stock);

        switch (Status)
        {
            case ReservationStatus.Committed:
                return CommitResult.AlreadyCommitted;

            case ReservationStatus.Active:
                foreach (var line in _lines)
                {
                    StockFor(stock, line).CommitReserved(line.Quantity);
                }

                break;

            case ReservationStatus.Released:
            case ReservationStatus.Expired:
                if (_lines.Exists(line => StockFor(stock, line).Available < line.Quantity))
                {
                    return CommitResult.StockUnavailable;
                }

                foreach (var line in _lines)
                {
                    StockFor(stock, line).TakeUnreserved(line.Quantity);
                }

                break;

            default:
                throw new InvalidOperationException($"Unknown reservation status {Status}.");
        }

        Close(ReservationStatus.Committed, now);
        return CommitResult.Committed;
    }

    public bool Release(IReadOnlyDictionary<Guid, StockItem> stock, DateTimeOffset now) =>
        Status == ReservationStatus.Active && ReturnStock(stock, ReservationStatus.Released, now);

    // The sale fell through after it was paid: the units go back on the shelf.
    public bool Undo(IReadOnlyDictionary<Guid, StockItem> stock, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(stock);
        if (Status != ReservationStatus.Committed)
        {
            return false;
        }

        foreach (var line in _lines)
        {
            StockFor(stock, line).PutBack(line.Quantity);
        }

        Close(ReservationStatus.Released, now);
        return true;
    }

    public bool Expire(IReadOnlyDictionary<Guid, StockItem> stock, DateTimeOffset now) =>
        IsDue(now) && ReturnStock(stock, ReservationStatus.Expired, now);

    private bool ReturnStock(IReadOnlyDictionary<Guid, StockItem> stock, ReservationStatus finalStatus, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(stock);
        foreach (var line in _lines)
        {
            StockFor(stock, line).ReleaseReserved(line.Quantity);
        }

        Close(finalStatus, now);
        return true;
    }

    private void Close(ReservationStatus status, DateTimeOffset now)
    {
        Status = status;
        ClosedAt = now;
    }

    private static StockItem StockFor(IReadOnlyDictionary<Guid, StockItem> stock, ReservationLine line) =>
        stock.TryGetValue(line.VariantId, out var item)
            ? item
            : throw new InvalidOperationException($"Stock for variant {line.VariantId} was not loaded.");
}
