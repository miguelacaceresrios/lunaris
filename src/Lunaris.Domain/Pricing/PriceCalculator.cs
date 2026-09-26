namespace Lunaris.Domain.Pricing;

public sealed record PricingItem(Guid VariantId, string Sku, string Name, Money ListPrice, int DiscountPercent, int Quantity);

public sealed record QuoteLine(Guid VariantId, string Sku, string Name, Money ListPrice, Money UnitPrice, int Quantity, Money LineTotal);

public sealed record Quote(IReadOnlyList<QuoteLine> Lines, Money Subtotal, Money Discount, Money Total);

public static class PriceCalculator
{
    public const int MaxDiscountPercent = 100;

    public static void EnsureValidDiscount(int percent)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(percent);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, MaxDiscountPercent);
    }

    // Rounds down to the cent, so a discount never charges more than the exact amount.
    public static Money ApplyDiscount(Money price, int percent)
    {
        EnsureValidDiscount(percent);
        return new Money(checked(price.Cents * (100 - percent)) / 100);
    }

    public static Quote Quote(IEnumerable<PricingItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        var lines = new List<QuoteLine>();
        var subtotal = Money.Zero;
        var total = Money.Zero;

        foreach (var item in items)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(item.Quantity, nameof(items));

            var unitPrice = ApplyDiscount(item.ListPrice, item.DiscountPercent);
            var lineTotal = unitPrice.Times(item.Quantity);
            lines.Add(new QuoteLine(item.VariantId, item.Sku, item.Name, item.ListPrice, unitPrice, item.Quantity, lineTotal));

            subtotal += item.ListPrice.Times(item.Quantity);
            total += lineTotal;
        }

        return new Quote(lines, subtotal, subtotal - total, total);
    }
}
