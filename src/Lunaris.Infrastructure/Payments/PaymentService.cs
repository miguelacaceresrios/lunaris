using Lunaris.Domain;
using Lunaris.Domain.Inventory;
using Lunaris.Domain.Ordering;
using Lunaris.Domain.Payments;
using Lunaris.Infrastructure.Inventory;
using Lunaris.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Lunaris.Infrastructure.Payments;

public sealed class PaymentService(
    InventoryService inventory,
    IDbContextFactory<LunarisDbContext> dbFactory,
    TimeProvider clock)
{
    // Records an approved transaction and, in the same SaveChanges, marks the order as paid and
    // takes the stock. Calling it again with the same transaction returns the first result.
    // Returns null if the order doesn't exist.
    public async Task<Payment?> ConfirmAsync(Guid orderId, string transactionId, Money amount, CancellationToken ct = default)
    {
        try
        {
            return await inventory.WithConcurrencyRetryAsync<Payment?>(async (db, token) =>
            {
                if (await FindAsync(db, transactionId, token) is { } known)
                {
                    return known;
                }

                var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == orderId, token);
                if (order is null)
                {
                    return null;
                }

                var refundReason = await ApplyAsync(db, order, amount, token);
                var payment = Payment.Record(orderId, transactionId, amount, refundReason, clock.GetUtcNow());
                db.Payments.Add(payment);
                await db.SaveChangesAsync(token);
                return payment;
            }, ct);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            // The same event was delivered twice at once and the other delivery won.
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            return await FindAsync(db, transactionId, ct)
                ?? throw new InvalidOperationException("Unique violation without an existing payment.", ex);
        }
    }

    // Null means the payment was used. A cancel or a second payment racing this one changes the
    // order's rowversion, so the save fails and everything is decided again with fresh data.
    private async Task<RefundReason?> ApplyAsync(LunarisDbContext db, Order order, Money amount, CancellationToken ct)
    {
        if (amount != order.Total)
        {
            return RefundReason.AmountMismatch;
        }

        if (order.Status is OrderStatus.Paid or OrderStatus.Shipped)
        {
            return RefundReason.AlreadyPaid;
        }

        if (order.Status == OrderStatus.Cancelled)
        {
            return RefundReason.OrderCancelled;
        }

        // An expired order can still be paid if nobody else took the stock.
        var now = clock.GetUtcNow();
        var (reservation, stock) = await InventoryService.LoadReservationAsync(db, order.ReservationId, ct);
        if (reservation.Commit(stock, now) == CommitResult.StockUnavailable)
        {
            order.Expire(now);
            return RefundReason.StockUnavailable;
        }

        order.MarkPaid(now);
        return null;
    }

    private static Task<Payment?> FindAsync(LunarisDbContext db, string transactionId, CancellationToken ct) =>
        db.Payments.AsNoTracking().SingleOrDefaultAsync(p => p.ProviderTransactionId == transactionId, ct);
}
