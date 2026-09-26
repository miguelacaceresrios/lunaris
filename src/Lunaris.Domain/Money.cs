namespace Lunaris.Domain;

/// <summary>
/// Amount in Colombian pesos expressed in cents, the unit Wompi expects (amount_in_cents).
/// Single currency by design; a negative amount cannot be represented.
/// </summary>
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
