using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Lunaris.Api.Common;
using Lunaris.Api.Features.Cart;
using Lunaris.Domain.Inventory;
using Lunaris.Domain.Ordering;
using Lunaris.Infrastructure.Inventory;
using Lunaris.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Lunaris.Api.Features.Checkout;

public abstract record CheckoutResult
{
    public sealed record Placed(Order Order) : CheckoutResult;

    // Same key and same request seen before: the client retried after losing the response.
    public sealed record Replayed(Order Order) : CheckoutResult;

    public sealed record KeyReused : CheckoutResult;

    public sealed record Rejected(string Reason, PricedCart Cart) : CheckoutResult;
}

public sealed class CheckoutService(
    LunarisDbContext db,
    CartPricer pricer,
    InventoryService inventory,
    TimeProvider clock)
{
    public const string CartHasIssues = "cart_has_issues";
    public const string TotalChanged = "total_changed";
    public const string OutOfStock = "out_of_stock";

    public async Task<CheckoutResult> PlaceOrderAsync(Guid customerId, string checkoutKey, CheckoutRequest request, CancellationToken ct)
    {
        var fingerprint = Fingerprint(request);
        if (await FindPreviousAttemptAsync(customerId, checkoutKey, fingerprint, ct) is { } previous)
        {
            return previous;
        }

        var cart = await pricer.PriceAsync(request.Lines.Select(l => new CartItem(l.VariantId, l.Quantity)), ct);
        if (cart.HasBlockingIssues || cart.Quote.Lines.Count == 0)
        {
            return new CheckoutResult.Rejected(CartHasIssues, cart);
        }

        // The client must confirm the exact amount it is about to pay. If prices changed since the
        // customer last saw them, nothing is charged until they review the new total.
        if (cart.Quote.Total.Cents != request.ExpectedTotalCents)
        {
            return new CheckoutResult.Rejected(TotalChanged, cart);
        }

        var address = request.ShippingAddress;
        var shippingAddress = new ShippingAddress(
            address.RecipientName.Trim(), address.Phone.Trim(), address.AddressLine.Trim(), address.City.Trim(), address.Department.Trim());
        var lines = cart.Quote.Lines.Select(l => new ReservationRequest(l.VariantId, l.Quantity)).ToList();

        Order? order = null;
        ReservationAttempt attempt;
        try
        {
            attempt = await inventory.ReserveAsync(lines, (context, reservation) =>
            {
                order = Order.Place(customerId, checkoutKey, fingerprint, cart.Quote, reservation.Id, shippingAddress, clock.GetUtcNow());
                context.Orders.Add(order);
            }, ct);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            // The same checkout was submitted twice at the same time and the other request won.
            // The reservation was rolled back together with this order.
            return await FindPreviousAttemptAsync(customerId, checkoutKey, fingerprint, ct)
                ?? throw new InvalidOperationException("Unique violation without an existing order.", ex);
        }

        if (!attempt.Succeeded)
        {
            // Someone else took the stock between pricing and reserving.
            var issues = attempt.Shortages
                .Select(s => new CartIssue(s.VariantId, s.Available == 0 ? CartIssueCode.OutOfStock : CartIssueCode.InsufficientStock, Available: s.Available))
                .ToList();
            return new CheckoutResult.Rejected(OutOfStock, cart with { Issues = issues });
        }

        await db.Carts.Where(c => c.CustomerId == customerId).ExecuteDeleteAsync(ct);
        return new CheckoutResult.Placed(order!);
    }

    private async Task<CheckoutResult?> FindPreviousAttemptAsync(Guid customerId, string checkoutKey, byte[] fingerprint, CancellationToken ct)
    {
        var existing = await db.Orders.AsNoTracking().Include(o => o.Lines)
            .SingleOrDefaultAsync(o => o.CustomerId == customerId && o.CheckoutKey == checkoutKey, ct);

        return existing switch
        {
            null => null,
            _ when existing.RequestFingerprint.AsSpan().SequenceEqual(fingerprint) => new CheckoutResult.Replayed(existing),
            _ => new CheckoutResult.KeyReused(),
        };
    }

    private static byte[] Fingerprint(CheckoutRequest request)
    {
        var canonical = new
        {
            Lines = request.Lines
                .GroupBy(l => l.VariantId)
                .OrderBy(g => g.Key)
                .Select(g => new { VariantId = g.Key, Quantity = g.Sum(l => l.Quantity) }),
            request.ExpectedTotalCents,
            request.ShippingAddress,
        };
        return SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(canonical)));
    }
}
