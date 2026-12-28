using System.ComponentModel.DataAnnotations;
using Lunaris.Api.Common;
using Lunaris.Api.Features.Orders;
using Lunaris.Domain.Ordering;
using Lunaris.Domain.Payments;
using Lunaris.Infrastructure.Payments;
using Lunaris.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Lunaris.Api.Features.Admin;

public sealed record AdminOrderSummary(
    Guid Id, OrderStatus Status, long TotalCents, int ItemCount, string CustomerEmail, string RecipientName, string City,
    bool RefundPending, DateTimeOffset CreatedAt);

public sealed record AdminOrderPage(IReadOnlyList<AdminOrderSummary> Orders, int Page, int PageCount, int ToShip, int RefundsPending);

public sealed record AdminPaymentResponse(
    Guid Id, Guid OrderId, string TransactionId, long AmountCents, PaymentOutcome Outcome, RefundReason? RefundReason,
    DateTimeOffset ReceivedAt, DateTimeOffset? RefundedAt);

public sealed record AdminOrderResponse(
    OrderResponse Order, string CustomerEmail, DateTimeOffset? ShippedAt, DateTimeOffset? DeliveredAt, IReadOnlyList<AdminPaymentResponse> Payments);

public sealed record AdminRefundResponse(AdminPaymentResponse Payment, string CustomerEmail);

public sealed record ShipOrderRequest([MaxLength(80)] string? TrackingCode);

// The customer reads the reason, so it can't be blank.
public sealed record CancelOrderRequest([Required, StringLength(200, MinimumLength = 5)] string Reason, bool ReturnToStock = true);

internal static class AdminOrders
{
    private const int PageSize = 50;

    public static void MapAdminOrders(this IEndpointRouteBuilder admin)
    {
        admin.MapGet("/orders", ListAsync);
        admin.MapGet("/orders/{id:guid}", GetAsync);
        admin.MapPost("/orders/{id:guid}/ship", ShipAsync);
        admin.MapPost("/orders/{id:guid}/deliver", DeliverAsync);
        admin.MapPost("/orders/{id:guid}/cancel", CancelAsync);
        admin.MapGet("/refunds", ListRefundsAsync);
        admin.MapPost("/payments/{id:guid}/refunded", MarkRefundedAsync);
    }

    private static async Task<IResult> ListAsync(LunarisDbContext db, CancellationToken ct, string? status = null, int page = 1)
    {
        var orders = db.Orders.AsNoTracking();
        if (status is not null)
        {
            if (!Enum.TryParse<OrderStatus>(status, ignoreCase: true, out var wanted) || !Enum.IsDefined(wanted))
            {
                return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Unknown order status.");
            }

            orders = orders.Where(o => o.Status == wanted);
        }

        var pageCount = Math.Max(1, (await orders.CountAsync(ct) + PageSize - 1) / PageSize);
        page = Math.Clamp(page, 1, pageCount);

        var rows = await orders
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(o => new
            {
                o.Id, o.Status, o.Total, o.CreatedAt,
                ItemCount = o.Lines.Sum(l => l.Quantity),
                Email = db.Users.Where(u => u.Id == o.CustomerId).Select(u => u.Email).First(),
                o.ShippingAddress.RecipientName, o.ShippingAddress.City,
                RefundPending = db.Payments.Any(p => p.OrderId == o.Id && p.Outcome == PaymentOutcome.RefundPending),
            })
            .ToListAsync(ct);

        return Results.Ok(new AdminOrderPage(
            rows.ConvertAll(o => new AdminOrderSummary(
                o.Id, o.Status, o.Total.Cents, o.ItemCount, o.Email, o.RecipientName, o.City, o.RefundPending, o.CreatedAt)),
            page, pageCount,
            ToShip: await db.Orders.CountAsync(o => o.Status == OrderStatus.Paid, ct),
            RefundsPending: await db.Payments.CountAsync(p => p.Outcome == PaymentOutcome.RefundPending, ct)));
    }

    private static async Task<IResult> GetAsync(Guid id, LunarisDbContext db, CancellationToken ct)
    {
        var order = await db.Orders.AsNoTracking().Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == id, ct);
        return order is null ? Results.NotFound() : Results.Ok(await ToResponseAsync(db, order, ct));
    }

    private static async Task<IResult> ShipAsync(
        Guid id, ShipOrderRequest request, LunarisDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var order = await db.Orders.Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == id, ct);
        if (order is null)
        {
            return Results.NotFound();
        }

        if (!order.MarkShipped(request.TrackingCode, clock.GetUtcNow()))
        {
            return AdminEndpoints.Conflict("Only paid orders can be shipped.");
        }

        await db.SaveChangesAsync(ct);
        return Results.Ok(await ToResponseAsync(db, order, ct));
    }

    private static async Task<IResult> DeliverAsync(Guid id, LunarisDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var order = await db.Orders.Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == id, ct);
        if (order is null)
        {
            return Results.NotFound();
        }

        if (!order.MarkDelivered(clock.GetUtcNow()))
        {
            return AdminEndpoints.Conflict("Only shipped orders can be delivered.");
        }

        await db.SaveChangesAsync(ct);
        return Results.Ok(await ToResponseAsync(db, order, ct));
    }

    private static async Task<IResult> CancelAsync(
        Guid id, CancelOrderRequest request, LunarisDbContext db, PaymentService payments, CancellationToken ct)
    {
        switch (await payments.CancelPaidAsync(id, request.Reason, request.ReturnToStock, ct))
        {
            case null:
                return Results.NotFound();
            case false:
                return AdminEndpoints.Conflict("Only paid orders that haven't been shipped can be cancelled.");
            default:
                return await GetAsync(id, db, ct);
        }
    }

    // Oldest first: whoever has waited longest for their money goes on top.
    private static async Task<IResult> ListRefundsAsync(LunarisDbContext db, CancellationToken ct)
    {
        var rows = await (
            from p in db.Payments.AsNoTracking()
            join o in db.Orders on p.OrderId equals o.Id
            join u in db.Users on o.CustomerId equals u.Id
            where p.Outcome == PaymentOutcome.RefundPending
            orderby p.ReceivedAt
            select new { Payment = p, u.Email }).ToListAsync(ct);

        return Results.Ok(rows.ConvertAll(r => new AdminRefundResponse(ToResponse(r.Payment), r.Email)));
    }

    // The money goes back in Wompi's dashboard; this records who says it was done.
    private static async Task<IResult> MarkRefundedAsync(
        Guid id, LunarisDbContext db, TimeProvider clock, HttpContext http, CancellationToken ct)
    {
        var payment = await db.Payments.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (payment is null)
        {
            return Results.NotFound();
        }

        if (!payment.MarkRefunded(http.User.GetUserId(), clock.GetUtcNow()))
        {
            return AdminEndpoints.Conflict("This payment has no pending refund.");
        }

        await db.SaveChangesAsync(ct);
        return Results.Ok(ToResponse(payment));
    }

    private static async Task<AdminOrderResponse> ToResponseAsync(LunarisDbContext db, Order order, CancellationToken ct)
    {
        var email = await db.Users.Where(u => u.Id == order.CustomerId).Select(u => u.Email).SingleAsync(ct);
        var payments = await db.Payments.AsNoTracking().Where(p => p.OrderId == order.Id).OrderBy(p => p.ReceivedAt).ToListAsync(ct);
        var refundPending = payments.Exists(p => p.Outcome == PaymentOutcome.RefundPending);
        return new AdminOrderResponse(
            OrderEndpoints.ToResponse(order, refundPending), email, order.ShippedAt, order.DeliveredAt, payments.ConvertAll(ToResponse));
    }

    private static AdminPaymentResponse ToResponse(Payment p) => new(
        p.Id, p.OrderId, p.ProviderTransactionId, p.Amount.Cents, p.Outcome, p.RefundReason, p.ReceivedAt, p.RefundedAt);
}
