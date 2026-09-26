using Lunaris.Domain.Pricing;
using Lunaris.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Lunaris.Api.Features.Cart;

public sealed record CartItem(Guid VariantId, int Quantity, long? KnownUnitPriceCents = null);

public enum CartIssueCode
{
    Unavailable,
    OutOfStock,
    InsufficientStock,

    // The customer saw a different price (e.g. the cart was built offline). Not blocking by itself,
    // but the client must show it before paying.
    PriceChanged,
}

public sealed record CartIssue(Guid VariantId, CartIssueCode Code, long? CurrentUnitPriceCents = null, int? Available = null);

public sealed record PricedCart(Quote Quote, IReadOnlyList<CartIssue> Issues)
{
    public bool HasBlockingIssues => Issues.Any(i => i.Code != CartIssueCode.PriceChanged);
}

// Single place where cart prices are calculated. Nothing price-related is read from the client
// except KnownUnitPriceCents, which is only compared, never used.
public sealed class CartPricer(LunarisDbContext db)
{
    public async Task<PricedCart> PriceAsync(IEnumerable<CartItem> items, CancellationToken ct)
    {
        var merged = items
            .GroupBy(i => i.VariantId)
            .Select(g => new CartItem(g.Key, g.Sum(i => i.Quantity), g.First().KnownUnitPriceCents))
            .Where(i => i.Quantity > 0)
            .ToList();
        var ids = merged.ConvertAll(i => i.VariantId);

        var variants = await db.ProductVariants.AsNoTracking()
            .Where(v => ids.Contains(v.Id))
            .Join(db.Products, v => v.ProductId, p => p.Id, (v, p) => new { Variant = v, ProductName = p.Name, ProductActive = p.IsActive })
            .ToDictionaryAsync(x => x.Variant.Id, ct);
        var available = await db.StockItems.AsNoTracking()
            .Where(s => ids.Contains(s.VariantId))
            .ToDictionaryAsync(s => s.VariantId, s => s.OnHand - s.Reserved, ct);

        var pricingItems = new List<PricingItem>();
        var issues = new List<CartIssue>();

        foreach (var item in merged)
        {
            if (!variants.TryGetValue(item.VariantId, out var row) || !row.Variant.IsActive || !row.ProductActive)
            {
                issues.Add(new CartIssue(item.VariantId, CartIssueCode.Unavailable));
                continue;
            }

            var variant = row.Variant;
            var unitPrice = variant.UnitPrice.Cents;
            if (item.KnownUnitPriceCents is { } known && known != unitPrice)
            {
                issues.Add(new CartIssue(item.VariantId, CartIssueCode.PriceChanged, CurrentUnitPriceCents: unitPrice));
            }

            var stock = available.GetValueOrDefault(item.VariantId);
            if (stock <= 0)
            {
                issues.Add(new CartIssue(item.VariantId, CartIssueCode.OutOfStock, Available: 0));
                continue;
            }

            if (stock < item.Quantity)
            {
                issues.Add(new CartIssue(item.VariantId, CartIssueCode.InsufficientStock, Available: stock));
                continue;
            }

            pricingItems.Add(new PricingItem(
                variant.Id, variant.Sku, $"{row.ProductName} - {variant.Name}",
                variant.Price, variant.DiscountPercent, item.Quantity));
        }

        return new PricedCart(PriceCalculator.Quote(pricingItems), issues);
    }
}
