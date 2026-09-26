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

    public override string ToString() => $"COP {Cents / 100m:N2}";
}
