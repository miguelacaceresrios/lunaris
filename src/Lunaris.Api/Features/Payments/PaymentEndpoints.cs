using System.Text.Json;
using Lunaris.Api.Common;
using Lunaris.Domain;
using Lunaris.Domain.Ordering;
using Lunaris.Domain.Payments;
using Lunaris.Infrastructure.Payments;
using Lunaris.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Lunaris.Api.Features.Payments;

public sealed record PaymentLinkResponse(string Url, DateTimeOffset ExpiresAt);

internal static partial class PaymentEndpoints
{
    private const int MaxEventBytes = 64 * 1024;

    public static void MapPaymentEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapPost("/orders/{id:guid}/payment", StartAsync).RequireAuthorization().RequireRateLimiting(RateLimiting.Checkout);
        api.MapPost("/payments/wompi/events", ReceiveEventAsync).WithMetadata(new RequestSizeLimitAttribute(MaxEventBytes));
    }

    private static async Task<IResult> StartAsync(
        Guid id, LunarisDbContext db, IOptions<WompiOptions> options, TimeProvider clock, HttpContext http, CancellationToken ct)
    {
        if (!options.Value.IsConfigured)
        {
            return NotConfigured();
        }

        var userId = http.User.GetUserId();
        var order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.Id == id && o.CustomerId == userId, ct);
        if (order is null)
        {
            return Results.NotFound();
        }

        var expiresAt = await db.Reservations.Where(r => r.Id == order.ReservationId).Select(r => r.ExpiresAt).SingleAsync(ct);
        if (order.Status != OrderStatus.PendingPayment || expiresAt <= clock.GetUtcNow())
        {
            return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "This order can no longer be paid.");
        }

        var url = Wompi.CheckoutLink(options.Value, order, Wompi.NewReference(order.Id), expiresAt);
        return Results.Ok(new PaymentLinkResponse(url, expiresAt));
    }

    // Wompi retries anything that isn't a 200, so an authentic event we can't use still gets a 200.
    private static async Task<IResult> ReceiveEventAsync(
        JsonElement body, PaymentService payments, IOptions<WompiOptions> options, ILoggerFactory loggers, CancellationToken ct)
    {
        if (!options.Value.IsConfigured)
        {
            return NotConfigured();
        }

        if (!Wompi.IsAuthentic(body, options.Value.EventsSecret))
        {
            return Results.Unauthorized();
        }

        var logger = loggers.CreateLogger("Lunaris.Payments");
        var transaction = Wompi.ReadTransaction(body);
        if (transaction.Status != "APPROVED")
        {
            return Results.Ok();
        }

        if (transaction.Currency != Wompi.Currency || !Wompi.TryReadReference(transaction.Reference, out var orderId))
        {
            LogUnusable(logger, transaction.Id);
            return Results.Ok();
        }

        var payment = await payments.ConfirmAsync(orderId, transaction.Id, new Money(transaction.AmountCents), ct);
        if (payment is null)
        {
            LogUnusable(logger, transaction.Id);
        }
        else if (payment.Outcome == PaymentOutcome.RefundPending)
        {
            LogRefundPending(logger, transaction.Id, orderId, payment.RefundReason);
        }

        return Results.Ok();
    }

    private static IResult NotConfigured() =>
        Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Payments aren't configured.");

    [LoggerMessage(Level = LogLevel.Error, Message = "Approved transaction {TransactionId} doesn't belong to any order")]
    private static partial void LogUnusable(ILogger logger, string transactionId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Transaction {TransactionId} for order {OrderId} must be refunded: {Reason}")]
    private static partial void LogRefundPending(ILogger logger, string transactionId, Guid orderId, RefundReason? reason);
}
