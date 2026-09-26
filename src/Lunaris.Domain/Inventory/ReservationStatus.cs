namespace Lunaris.Domain.Inventory;

public enum ReservationStatus
{
    /// <summary>Holding stock while the customer pays.</summary>
    Active,

    /// <summary>Payment confirmed; units left the on-hand count.</summary>
    Committed,

    /// <summary>Cancelled explicitly (checkout abandoned, payment declined).</summary>
    Released,

    /// <summary>TTL elapsed without payment confirmation; stock returned.</summary>
    Expired,
}
