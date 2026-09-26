namespace Lunaris.Domain;

// COP in cents (Wompi works with amount_in_cents).
public readonly record struct Money
{
    public Money(long cents)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cents);
        Cents = cents;
    }

    public long Cents { get; }

    public static Money Zero => default;

    public static Money FromPesos(long pesos) => new(checked(pesos * 100));

    public static Money operator +(Money left, Money right) => left.Add(right);

    public static Money operator -(Money left, Money right) => left.Subtract(right);

    public Money Add(Money other) => new(checked(Cents + other.Cents));

    // Throws if the result would be negative.
    public Money Subtract(Money other) => new(checked(Cents - other.Cents));

    public Money Times(int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(quantity);
        return new(checked(Cents * quantity));
    }

    public override string ToString() => $"COP {Cents / 100m:N2}";
}
