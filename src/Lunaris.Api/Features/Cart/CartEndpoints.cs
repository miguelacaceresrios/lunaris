using System.ComponentModel.DataAnnotations;
using Lunaris.Api.Common;
using Lunaris.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using CartEntity = Lunaris.Domain.Carts.Cart;

namespace Lunaris.Api.Features.Cart;

public sealed record CartLineRequest(
    Guid VariantId,
    [Range(1, CartEntity.MaxQuantityPerLine)] int Quantity,
    [Range(0, long.MaxValue)] long? KnownUnitPriceCents);

public sealed record CartRequest([Required, MaxLength(CartEntity.MaxLines)] IReadOnlyList<CartLineRequest> Lines);

public sealed record CartLineResponse(
    Guid VariantId, string Sku, string Name, int Quantity, long ListPriceCents, long UnitPriceCents, long LineTotalCents);

public sealed record CartResponse(
    IReadOnlyList<CartLineResponse> Lines, long SubtotalCents, long DiscountCents, long TotalCents,
    IReadOnlyList<CartIssue> Issues, bool CanCheckout);

internal static class CartEndpoints
{
    public static void MapCartEndpoints(this IEndpointRouteBuilder api)
    {
        var group = api.MapGroup("/cart");

        // Anonymous: lets a visitor with an offline cart see real prices and stock before logging in.
        group.MapPost("/quote", QuoteAsync);
        group.MapGet("/", GetAsync).RequireAuthorization();
        group.MapPut("/", ReplaceAsync).RequireAuthorization();
    }

    public static CartResponse ToResponse(PricedCart cart) => new(
        cart.Quote.Lines.Select(l => new CartLineResponse(
            l.VariantId, l.Sku, l.Name, l.Quantity, l.ListPrice.Cents, l.UnitPrice.Cents, l.LineTotal.Cents)).ToList(),
        cart.Quote.Subtotal.Cents,
        cart.Quote.Discount.Cents,
        cart.Quote.Total.Cents,
        cart.Issues,
        CanCheckout: cart.Quote.Lines.Count > 0 && !cart.HasBlockingIssues);

    private static async Task<IResult> QuoteAsync(CartRequest request, CartPricer pricer, CancellationToken ct) =>
        Results.Ok(ToResponse(await pricer.PriceAsync(ToItems(request), ct)));

    private static async Task<IResult> GetAsync(LunarisDbContext db, CartPricer pricer, HttpContext http, CancellationToken ct)
    {
        var userId = http.User.GetUserId();
        var cart = await db.Carts.AsNoTracking().SingleOrDefaultAsync(c => c.CustomerId == userId, ct);
        var items = cart?.Lines.Select(l => new CartItem(l.VariantId, l.Quantity)) ?? [];
        return Results.Ok(ToResponse(await pricer.PriceAsync(items, ct)));
    }

    // The device that syncs last wins: the client sends its whole cart when it reconnects,
    // which takes one request and avoids merging line by line.
    private static async Task<IResult> ReplaceAsync(
        CartRequest request, LunarisDbContext db, CartPricer pricer, TimeProvider clock, HttpContext http, CancellationToken ct)
    {
        var userId = http.User.GetUserId();
        var cart = await db.Carts.SingleOrDefaultAsync(c => c.CustomerId == userId, ct);
        if (cart is null)
        {
            cart = new CartEntity(userId);
            db.Carts.Add(cart);
        }

        cart.Replace(request.Lines.Select(l => (l.VariantId, l.Quantity)), clock.GetUtcNow());
        await db.SaveChangesAsync(ct);

        // Price what was stored (merged and capped), keeping the prices the client says it saw.
        var knownPrices = request.Lines
            .Where(l => l.KnownUnitPriceCents is not null)
            .GroupBy(l => l.VariantId)
            .ToDictionary(g => g.Key, g => g.First().KnownUnitPriceCents);
        var items = cart.Lines.Select(l => new CartItem(l.VariantId, l.Quantity, knownPrices.GetValueOrDefault(l.VariantId)));
        return Results.Ok(ToResponse(await pricer.PriceAsync(items, ct)));
    }

    private static IEnumerable<CartItem> ToItems(CartRequest request) =>
        request.Lines.Select(l => new CartItem(l.VariantId, l.Quantity, l.KnownUnitPriceCents));
}
