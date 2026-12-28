namespace Lunaris.Domain.Catalog;

public sealed class Product
{
    private readonly List<ProductVariant> _variants = [];

    private Product() { }

    public Product(Guid categoryId, string name, string slug, string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(slug);
        Id = Guid.CreateVersion7();
        CategoryId = categoryId;
        Name = name.Trim();
        Slug = slug.Trim().ToLowerInvariant();
        Description = description?.Trim() ?? string.Empty;
        IsActive = true;
    }

    public Guid Id { get; private set; }
    public Guid CategoryId { get; private set; }
    public string Name { get; private set; } = null!;
    public string Slug { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public string? ImageUrl { get; private set; }
    public bool IsActive { get; private set; }
    public IReadOnlyList<ProductVariant> Variants => _variants;

    // The slug stays as it was created: it's in links customers already have.
    public void Edit(Guid categoryId, string name, string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        CategoryId = categoryId;
        Name = name.Trim();
        Description = description?.Trim() ?? string.Empty;
    }

    public void SetImage(string? imageUrl) => ImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl.Trim();

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    public ProductVariant AddVariant(string sku, string name, Money price)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sku);
        if (_variants.Exists(v => string.Equals(v.Sku, sku.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainException($"Variant with SKU '{sku}' already exists in this product.");
        }

        var variant = new ProductVariant(Id, sku, name, price);
        _variants.Add(variant);
        return variant;
    }
}
