namespace Lunaris.Domain.Inventory;

public sealed class ReservationLine
{
    private ReservationLine() { }

    internal ReservationLine(Guid reservationId, Guid variantId, int quantity)
    {
        ReservationId = reservationId;
        VariantId = variantId;
        Quantity = quantity;
    }

    public Guid ReservationId { get; private set; }
    public Guid VariantId { get; private set; }
    public int Quantity { get; private set; }
}
