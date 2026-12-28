using Lunaris.Domain.Pricing;

namespace Lunaris.Domain.Ordering;

public enum OrderStatus
{
    PendingPayment,
    Paid,
    Shipped,
    Delivered,
    Cancelled,
    Expired,
}

public sealed record ShippingAddress(string RecipientName, string Phone, string AddressLine, string City, string Department);

public sealed class Order
{
    private readonly List<OrderLine> _lines = [];

    private Order() { }

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }

    // Client-generated key; a retried checkout with the same key returns this order instead of a new one.
    public string CheckoutKey { get; private set; } = null!;

    // Hash of the checkout request, to reject the same key being reused for a different cart.
    public byte[] RequestFingerprint { get; private set; } = [];

    public Guid ReservationId { get; private set; }
    public OrderStatus Status { get; private set; }
    public Money Subtotal { get; private set; }
    public Money Discount { get; private set; }
    public Money Total { get; private set; }
    public ShippingAddress ShippingAddress { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }
    public DateTimeOffset? ShippedAt { get; private set; }
    public string? TrackingCode { get; private set; }
    public DateTimeOffset? DeliveredAt { get; private set; }

    // Only for paid orders the shop couldn't fulfil; the customer reads it.
    public string? CancellationReason { get; private set; }
    public IReadOnlyList<OrderLine> Lines => _lines;
    public byte[] RowVersion { get; private set; } = [];

    public static Order Place(
        Guid customerId,
        string checkoutKey,
        byte[] requestFingerprint,
        Quote quote,
        Guid reservationId,
        ShippingAddress shippingAddress,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(checkoutKey);
        ArgumentNullException.ThrowIfNull(requestFingerprint);
        ArgumentNullException.ThrowIfNull(quote);
        ArgumentNullException.ThrowIfNull(shippingAddress);
        if (quote.Lines.Count == 0)
        {
            throw new DomainException("An order needs at least one line.");
        }

        var order = new Order
        {
            Id = Guid.CreateVersion7(),
            CustomerId = customerId,
            CheckoutKey = checkoutKey,
            RequestFingerprint = requestFingerprint,
            ReservationId = reservationId,
            Status = OrderStatus.PendingPayment,
            Subtotal = quote.Subtotal,
            Discount = quote.Discount,
            Total = quote.Total,
            ShippingAddress = shippingAddress,
            CreatedAt = now,
        };

        order._lines.AddRange(quote.Lines.Select(l =>
            new OrderLine(order.Id, l.VariantId, l.Sku, l.Name, l.UnitPrice, l.Quantity, l.LineTotal)));
        return order;
    }

    public bool Cancel(DateTimeOffset now) => Change(Status == OrderStatus.PendingPayment, OrderStatus.Cancelled, now);

    // The reservation ran out before the payment arrived.
    public bool Expire(DateTimeOffset now) => Change(Status == OrderStatus.PendingPayment, OrderStatus.Expired, now);

    // A late payment can revive an expired order if its stock is still there.
    public bool MarkPaid(DateTimeOffset now) =>
        Change(Status is OrderStatus.PendingPayment or OrderStatus.Expired, OrderStatus.Paid, now);

    // Many rural deliveries go with a driver and have no tracking code.
    public bool MarkShipped(string? trackingCode, DateTimeOffset now)
    {
        if (!Change(Status == OrderStatus.Paid, OrderStatus.Shipped, now))
        {
            return false;
        }

        ShippedAt = now;
        TrackingCode = string.IsNullOrWhiteSpace(trackingCode) ? null : trackingCode.Trim();
        return true;
    }

    public bool MarkDelivered(DateTimeOffset now)
    {
        if (!Change(Status == OrderStatus.Shipped, OrderStatus.Delivered, now))
        {
            return false;
        }

        DeliveredAt = now;
        return true;
    }

    // Separate from Cancel: here there is money to give back, so it can't happen by accident.
    public bool CancelPaid(string reason, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (!Change(Status == OrderStatus.Paid, OrderStatus.Cancelled, now))
        {
            return false;
        }

        CancellationReason = reason.Trim();
        return true;
    }

    private bool Change(bool allowed, OrderStatus status, DateTimeOffset now)
    {
        if (!allowed)
        {
            return false;
        }

        Status = status;
        UpdatedAt = now;
        return true;
    }
}

public sealed class OrderLine
{
    private OrderLine() { }

    internal OrderLine(Guid orderId, Guid variantId, string sku, string name, Money unitPrice, int quantity, Money lineTotal)
    {
        OrderId = orderId;
        VariantId = variantId;
        Sku = sku;
        Name = name;
        UnitPrice = unitPrice;
        Quantity = quantity;
        LineTotal = lineTotal;
    }

    public Guid OrderId { get; private set; }
    public Guid VariantId { get; private set; }

    // Snapshot at purchase time; later catalog changes don't rewrite past orders.
    public string Sku { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public Money UnitPrice { get; private set; }
    public int Quantity { get; private set; }
    public Money LineTotal { get; private set; }
}
