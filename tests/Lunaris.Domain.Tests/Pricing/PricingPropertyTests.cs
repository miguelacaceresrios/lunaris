using CsCheck;
using Lunaris.Domain.Pricing;

namespace Lunaris.Domain.Tests.Pricing;

public sealed class PricingPropertyTests
{
    // Up to 100 million pesos per unit, which is far above anything the shop sells.
    private static readonly Gen<Money> GenPrice = Gen.Long[0, 10_000_000_000].Select(c => new Money(c));
    private static readonly Gen<int> GenDiscount = Gen.Int[0, PriceCalculator.MaxDiscountPercent];

    private static readonly Gen<PricingItem> GenItem =
        Gen.Select(GenPrice, GenDiscount, Gen.Int[1, 99], (price, discount, quantity) =>
            new PricingItem(Guid.NewGuid(), "SKU", "Item", price, discount, quantity));

    private static readonly Gen<PricingItem[]> GenCart = GenItem.Array[0, 50];

    [Fact]
    public void Discounted_price_is_never_negative_nor_above_list_price() =>
        Gen.Select(GenPrice, GenDiscount).Sample((price, discount) =>
        {
            var unit = PriceCalculator.ApplyDiscount(price, discount);
            Assert.InRange(unit.Cents, 0, price.Cents);
        });

    [Fact]
    public void Bigger_discount_never_means_higher_price() =>
        Gen.Select(GenPrice, GenDiscount, GenDiscount).Sample((price, a, b) =>
        {
            var (low, high) = a <= b ? (a, b) : (b, a);
            Assert.True(PriceCalculator.ApplyDiscount(price, high).Cents <= PriceCalculator.ApplyDiscount(price, low).Cents);
        });

    [Fact]
    public void Quote_totals_are_consistent() =>
        GenCart.Sample(items =>
        {
            var quote = PriceCalculator.Quote(items);

            Assert.True(quote.Total.Cents >= 0);
            Assert.True(quote.Total.Cents <= quote.Subtotal.Cents);
            Assert.Equal(quote.Subtotal.Cents, quote.Total.Cents + quote.Discount.Cents);
            Assert.Equal(quote.Total.Cents, quote.Lines.Sum(l => l.LineTotal.Cents));
            Assert.All(quote.Lines, l => Assert.Equal(l.UnitPrice.Cents * l.Quantity, l.LineTotal.Cents));
        });

    [Fact]
    public void Line_order_does_not_change_the_total() =>
        GenCart.Sample(items =>
        {
            var reversed = items.Reverse().ToArray();
            Assert.Equal(PriceCalculator.Quote(items).Total, PriceCalculator.Quote(reversed).Total);
        });

    [Fact]
    public void Without_discounts_total_equals_subtotal() =>
        GenCart.Sample(items =>
        {
            var quote = PriceCalculator.Quote(items.Select(i => i with { DiscountPercent = 0 }));
            Assert.Equal(quote.Subtotal, quote.Total);
            Assert.Equal(Money.Zero, quote.Discount);
        });

    [Fact]
    public void Invalid_inputs_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PriceCalculator.ApplyDiscount(Money.FromPesos(1), 101));
        Assert.Throws<ArgumentOutOfRangeException>(() => PriceCalculator.ApplyDiscount(Money.FromPesos(1), -1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PriceCalculator.Quote([new PricingItem(Guid.NewGuid(), "SKU", "Item", Money.FromPesos(1), 0, 0)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Money.FromPesos(1) - Money.FromPesos(2));
    }
}
