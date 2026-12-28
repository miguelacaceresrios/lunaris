namespace Lunaris.Domain.Payments;

public enum PaymentOutcome
{
    // The money paid for its order.
    Applied,

    // The money arrived but the order can't be fulfilled with it; someone has to give it back.
    RefundPending,

    // Someone gave the money back in the provider's dashboard.
    Refunded,
}

public enum RefundReason
{
    OrderCancelled,
    AlreadyPaid,
    StockUnavailable,
    AmountMismatch,

    // The payment was used, and then the shop couldn't fulfil the order.
    CancelledByShop,
}

// One row per approved provider transaction, whether or not it could be used.
public sealed class Payment
{
    private Payment() { }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }

    // Unique: the provider delivers the same event more than once.
    public string ProviderTransactionId { get; private set; } = null!;
    public Money Amount { get; private set; }
    public PaymentOutcome Outcome { get; private set; }
    public RefundReason? RefundReason { get; private set; }
    public DateTimeOffset ReceivedAt { get; private set; }
    public DateTimeOffset? RefundedAt { get; private set; }
    public Guid? RefundedBy { get; private set; }

    // The order this payment was used for won't be fulfilled.
    public bool RequestRefund(RefundReason reason)
    {
        if (Outcome != PaymentOutcome.Applied)
        {
            return false;
        }

        Outcome = PaymentOutcome.RefundPending;
        RefundReason = reason;
        return true;
    }

    public bool MarkRefunded(Guid adminId, DateTimeOffset now)
    {
        if (Outcome != PaymentOutcome.RefundPending)
        {
            return false;
        }

        Outcome = PaymentOutcome.Refunded;
        RefundedAt = now;
        RefundedBy = adminId;
        return true;
    }

    public static Payment Record(Guid orderId, string providerTransactionId, Money amount, RefundReason? refundReason, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerTransactionId);
        return new Payment
        {
            Id = Guid.CreateVersion7(),
            OrderId = orderId,
            ProviderTransactionId = providerTransactionId,
            Amount = amount,
            Outcome = refundReason is null ? PaymentOutcome.Applied : PaymentOutcome.RefundPending,
            RefundReason = refundReason,
            ReceivedAt = now,
        };
    }
}
