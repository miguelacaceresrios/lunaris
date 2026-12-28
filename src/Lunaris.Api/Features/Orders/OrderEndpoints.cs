using Lunaris.Api.Common;
using Lunaris.Domain.Ordering;
using Lunaris.Domain.Payments;
using Lunaris.Infrastructure.Inventory;
using Lunaris.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Lunaris.Api.Features.Orders;

public sealed record OrderLineResponse(Guid VariantId, string Sku, string Name, int Quantity, long UnitPriceCents, long LineTotalCents);

public sealed record OrderResponse(
    Guid Id, OrderStatus Status, long SubtotalCents, long DiscountCents, long TotalCents,
    ShippingAddress ShippingAddress, DateTimeOffset CreatedAt, IReadOnlyList<OrderLineResponse> Lines,
    bool RefundPending, string? TrackingCode, string? CancellationReason);

public sealed record OrderSummaryResponse(Guid Id, OrderStatus Status, long TotalCents, int ItemCount, DateTimeOffset CreatedAt);

internal static class OrderEndpoints
{
    public static void MapOrderEndpoints(this IEndpointRouteBuilder api)
    {
        var group = api.MapGroup("/orders").RequireAuthorization();
        group.MapGet("/", ListAsync);
        group.MapGet("/{id:guid}", GetAsync);
        group.MapPost("/{id:guid}/cancel", CancelAsync);
    }

    public static OrderResponse ToResponse(Order order, bool refundPending = false) => new(
        order.Id, order.Status, order.Subtotal.Cents, order.Discount.Cents, order.Total.Cents,
        order.ShippingAddress, order.CreatedAt,
        order.Lines.Select(l => new OrderLineResponse(l.VariantId, l.Sku, l.Name, l.Quantity, l.UnitPrice.Cents, l.LineTotal.Cents)).ToList(),
        refundPending, order.TrackingCode, order.CancellationReason);

    private static async Task<IResult> ListAsync(LunarisDbContext db, HttpContext http, CancellationToken ct)
    {
        var userId = http.User.GetUserId();
        var orders = await db.Orders.AsNoTracking()
            .Where(o => o.CustomerId == userId)
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => new { o.Id, o.Status, o.Total, ItemCount = o.Lines.Sum(l => l.Quantity), o.CreatedAt })
            .ToListAsync(ct);

        return Results.Ok(orders.ConvertAll(o => new OrderSummaryResponse(o.Id, o.Status, o.Total.Cents, o.ItemCount, o.CreatedAt)));
    }

    // Another customer's order returns 404, not 403, so ids can't be probed.
    private static async Task<IResult> GetAsync(Guid id, LunarisDbContext db, HttpContext http, CancellationToken ct)
    {
        var userId = http.User.GetUserId();
        var order = await db.Orders.AsNoTracking().Include(o => o.Lines)
            .SingleOrDefaultAsync(o => o.Id == id && o.CustomerId == userId, ct);

        if (order is null)
        {
            return Results.NotFound();
        }

        var refundPending = await db.Payments.AnyAsync(p => p.OrderId == id && p.Outcome == PaymentOutcome.RefundPending, ct);
        return Results.Ok(ToResponse(order, refundPending));
    }

    private static async Task<IResult> CancelAsync(
        Guid id, LunarisDbContext db, InventoryService inventory, TimeProvider clock, HttpContext http, CancellationToken ct)
    {
        var userId = http.User.GetUserId();
        var order = await db.Orders.Include(o => o.Lines)
            .SingleOrDefaultAsync(o => o.Id == id && o.CustomerId == userId, ct);
        if (order is null)
        {
            return Results.NotFound();
        }

        if (!order.Cancel(clock.GetUtcNow()))
        {
            return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: $"An order in status {order.Status} can't be cancelled.");
        }

        // Order first: its rowversion stops a cancel racing a payment confirmation.
        // If releasing fails afterwards, the reservation still expires on its own.
        await db.SaveChangesAsync(ct);
        await inventory.ReleaseAsync(order.ReservationId, ct);

        return Results.Ok(ToResponse(order));
    }
}
