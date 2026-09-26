namespace Lunaris.Domain.Inventory;

/// <summary>
/// Temporary hold on stock for one checkout. All lines succeed or none do.
/// State machine: Active -> Committed | Released | Expired; Released/Expired -> Committed
/// only if the stock is still available (late payment confirmation).
/// </summary>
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

    /// <summary>Optimistic concurrency token: commit, release and expiry can race on the same reservation.</summary>
    public byte[] RowVersion { get; private set; } = [];

    /// <param name="requests">Requested lines; repeated variants are merged.</param>
    /// <param name="stock">Stock rows for the requested variants. Missing variants count as zero available.</param>
    /// <param name="now">Current time.</param>
    /// <param name="ttl">How long the stock is held before the reservation can expire.</param>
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

    /// <summary>
    /// Converts the hold into a sale. An Active reservation commits even if its TTL passed but the
    /// sweeper has not run yet: the units are still held, so there is no oversell risk.
    /// </summary>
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

    /// <summary>Returns the stock. No-op (false) unless the reservation is Active.</summary>
    public bool Release(IReadOnlyDictionary<Guid, StockItem> stock, DateTimeOffset now) =>
        Status == ReservationStatus.Active && ReturnStock(stock, ReservationStatus.Released, now);

    /// <summary>Returns the stock if the TTL elapsed. No-op (false) otherwise.</summary>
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
