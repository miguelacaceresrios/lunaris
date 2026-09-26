namespace Lunaris.Domain.Carts;

// Server copy of a customer's cart so it follows them across devices.
// It only stores what they want to buy; prices are always recalculated when read.
public sealed class Cart
{
    public const int MaxLines = 50;
    public const int MaxQuantityPerLine = 99;

    private readonly List<CartLine> _lines = [];

    private Cart() { }

    public Cart(Guid customerId) => CustomerId = customerId;

    public Guid CustomerId { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public IReadOnlyList<CartLine> Lines => _lines;

    public void Replace(IEnumerable<(Guid VariantId, int Quantity)> lines, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var merged = lines
            .GroupBy(l => l.VariantId)
            .Select(g => new CartLine(g.Key, Math.Min(g.Sum(l => l.Quantity), MaxQuantityPerLine)))
            .Where(l => l.Quantity > 0)
            .ToList();

        if (merged.Count > MaxLines)
        {
            throw new DomainException($"A cart can have at most {MaxLines} lines.");
        }

        _lines.Clear();
        _lines.AddRange(merged);
        UpdatedAt = now;
    }
}

public sealed class CartLine
{
    private CartLine() { }

    public CartLine(Guid variantId, int quantity)
    {
        VariantId = variantId;
        Quantity = quantity;
    }

    public Guid VariantId { get; private set; }
    public int Quantity { get; private set; }
}
