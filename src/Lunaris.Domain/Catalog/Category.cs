namespace Lunaris.Domain.Catalog;

public sealed class Category
{
    private Category() { }

    public Category(string name, string slug)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(slug);
        Id = Guid.CreateVersion7();
        Name = name.Trim();
        Slug = slug.Trim().ToLowerInvariant();
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string Slug { get; private set; } = null!;
}
