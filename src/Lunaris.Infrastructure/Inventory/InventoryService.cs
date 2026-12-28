using Lunaris.Domain.Inventory;
using Lunaris.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Lunaris.Infrastructure.Inventory;

// Every operation runs on a new DbContext and is retried from scratch if SaveChanges
// hits a rowversion conflict.
public sealed partial class InventoryService(
    IDbContextFactory<LunarisDbContext> dbFactory,
    IOptions<InventoryOptions> options,
    TimeProvider clock,
    ILogger<InventoryService> logger)
{
    private readonly InventoryOptions _options = options.Value;

    public Task<ReservationAttempt> ReserveAsync(IReadOnlyCollection<ReservationRequest> lines, CancellationToken ct = default) =>
        ReserveAsync(lines, onReserved: null, ct);

    // Whatever onReserved adds to the context is saved in the same transaction as the reservation.
    // It can run more than once if the save is retried.
    public Task<ReservationAttempt> ReserveAsync(
        IReadOnlyCollection<ReservationRequest> lines,
        Action<LunarisDbContext, Reservation>? onReserved,
        CancellationToken ct = default) =>
        WithConcurrencyRetryAsync(async (db, token) =>
        {
            var stock = await LoadStockAsync(db, lines.Select(l => l.VariantId), token);
            var attempt = Reservation.TryCreate(lines, stock, clock.GetUtcNow(), _options.ReservationTtl);
            if (attempt.Succeeded)
            {
                db.Reservations.Add(attempt.Reservation);
                onReserved?.Invoke(db, attempt.Reservation);
                await db.SaveChangesAsync(token);
            }

            return attempt;
        }, ct);

    public Task<CommitResult> CommitAsync(Guid reservationId, CancellationToken ct = default) =>
        WithConcurrencyRetryAsync(async (db, token) =>
        {
            var (reservation, stock) = await LoadReservationAsync(db, reservationId, token);
            var result = reservation.Commit(stock, clock.GetUtcNow());
            if (result == CommitResult.Committed)
            {
                await db.SaveChangesAsync(token);
            }

            return result;
        }, ct);

    public Task<bool> ReleaseAsync(Guid reservationId, CancellationToken ct = default) =>
        WithConcurrencyRetryAsync(async (db, token) =>
        {
            var (reservation, stock) = await LoadReservationAsync(db, reservationId, token);
            var released = reservation.Release(stock, clock.GetUtcNow());
            if (released)
            {
                await db.SaveChangesAsync(token);
            }

            return released;
        }, ct);

    public async Task<int> ExpireDueAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        List<Guid> dueIds;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            dueIds = await db.Reservations
                .Where(r => r.Status == ReservationStatus.Active && r.ExpiresAt <= now)
                .OrderBy(r => r.ExpiresAt)
                .Select(r => r.Id)
                .Take(_options.ExpiryBatchSize)
                .ToListAsync(ct);
        }

        var expired = 0;
        foreach (var id in dueIds)
        {
            // Separate transaction per reservation so one conflict doesn't block the batch.
            var didExpire = await WithConcurrencyRetryAsync(async (db, token) =>
            {
                var (reservation, stock) = await LoadReservationAsync(db, id, token);
                if (!reservation.Expire(stock, clock.GetUtcNow()))
                {
                    return false;
                }

                // Same transaction, so an order never looks payable after losing its stock.
                var order = await db.Orders.SingleOrDefaultAsync(o => o.ReservationId == id, token);
                order?.Expire(clock.GetUtcNow());
                await db.SaveChangesAsync(token);
                return true;
            }, ct);

            if (didExpire)
            {
                expired++;
            }
        }

        return expired;
    }

    public Task<bool> AdjustOnHandAsync(Guid variantId, int delta, CancellationToken ct = default) =>
        WithConcurrencyRetryAsync(async (db, token) =>
        {
            var item = await db.StockItems.SingleOrDefaultAsync(s => s.VariantId == variantId, token)
                ?? throw new KeyNotFoundException($"No stock row for variant {variantId}.");
            if (!item.TryAdjustOnHand(delta))
            {
                return false;
            }

            await db.SaveChangesAsync(token);
            return true;
        }, ct);

    private static async Task<Dictionary<Guid, StockItem>> LoadStockAsync(
        LunarisDbContext db, IEnumerable<Guid> variantIds, CancellationToken ct)
    {
        var ids = variantIds.Distinct().ToList();
        return await db.StockItems.Where(s => ids.Contains(s.VariantId)).ToDictionaryAsync(s => s.VariantId, ct);
    }

    internal static async Task<(Reservation, Dictionary<Guid, StockItem>)> LoadReservationAsync(
        LunarisDbContext db, Guid reservationId, CancellationToken ct)
    {
        var reservation = await db.Reservations.Include(r => r.Lines).SingleOrDefaultAsync(r => r.Id == reservationId, ct)
            ?? throw new KeyNotFoundException($"Reservation {reservationId} not found.");
        var stock = await LoadStockAsync(db, reservation.Lines.Select(l => l.VariantId), ct);

        // The reads above are separate statements. Re-reading the reservation after the stock means
        // the stock we hold is never newer than the reservation state: if the reservation was
        // expired/committed in between we see its new status, and if the stock changed after we
        // read it, the rowversion check on save forces a retry.
        await db.Entry(reservation).ReloadAsync(ct);
        return (reservation, stock);
    }

    internal async Task<T> WithConcurrencyRetryAsync<T>(
        Func<LunarisDbContext, CancellationToken, Task<T>> operation, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            try
            {
                return await operation(db, ct);
            }
            catch (DbUpdateConcurrencyException) when (attempt < _options.MaxConcurrencyAttempts)
            {
                LogConcurrencyRetry(attempt);
#pragma warning disable CA5394 // Not security-sensitive.
                var delayMs = Random.Shared.Next(1, 10 * attempt);
#pragma warning restore CA5394
                await Task.Delay(delayMs, ct);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Inventory concurrency conflict on attempt {Attempt}; retrying")]
    private partial void LogConcurrencyRetry(int attempt);
}
