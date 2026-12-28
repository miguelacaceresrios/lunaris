using Lunaris.Domain.Pricing;

namespace Lunaris.Domain.Catalog;

public sealed class ProductVariant
{
    private ProductVariant() { }

    internal ProductVariant(Guid productId, string sku, string name, Money price)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Id = Guid.CreateVersion7();
        ProductId = productId;
        Sku = sku.Trim().ToUpperInvariant();
        Name = name.Trim();
        Price = price;
        IsActive = true;
    }

    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public string Sku { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public Money Price { get; private set; }
    public int DiscountPercent { get; private set; }
    public bool IsActive { get; private set; }

    public Money UnitPrice => PriceCalculator.ApplyDiscount(Price, DiscountPercent);

    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
    }

    public void ChangePrice(Money price) => Price = price;

    public void SetDiscount(int percent)
    {
        PriceCalculator.EnsureValidDiscount(percent);
        DiscountPercent = percent;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
