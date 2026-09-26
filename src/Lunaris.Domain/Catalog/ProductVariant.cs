namespace Lunaris.Domain.Catalog;

/// <summary>The sellable unit (size, color...). Price and stock live at this level.</summary>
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
    public bool IsActive { get; private set; }
}
