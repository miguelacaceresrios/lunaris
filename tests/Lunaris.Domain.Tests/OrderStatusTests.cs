using Lunaris.Domain.Ordering;
using Lunaris.Domain.Pricing;

namespace Lunaris.Domain.Tests;

public sealed class OrderStatusTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Pending_order_can_be_paid_cancelled_or_expired()
    {
        Assert.True(NewOrder().MarkPaid(Now));
        Assert.True(NewOrder().Cancel(Now));
        Assert.True(NewOrder().Expire(Now));
    }

    [Fact]
    public void Paid_and_cancelled_are_final()
    {
        var paid = NewOrder();
        paid.MarkPaid(Now);
        var cancelled = NewOrder();
        cancelled.Cancel(Now);

        foreach (var order in new[] { paid, cancelled })
        {
            var status = order.Status;
            Assert.False(order.MarkPaid(Now));
            Assert.False(order.Cancel(Now));
            Assert.False(order.Expire(Now));
            Assert.Equal(status, order.Status);
        }
    }

    [Fact]
    public void Expired_order_can_only_be_paid()
    {
        var order = NewOrder();
        order.Expire(Now);

        Assert.False(order.Cancel(Now));
        Assert.True(order.MarkPaid(Now));
        Assert.Equal(OrderStatus.Paid, order.Status);
    }

    [Fact]
    public void Only_a_paid_order_can_be_shipped_and_only_once()
    {
        Assert.False(NewOrder().MarkShipped("GUIA-1", Now));

        var order = NewOrder();
        order.MarkPaid(Now);
        Assert.True(order.MarkShipped("  GUIA-1 ", Now));
        Assert.Equal((OrderStatus.Shipped, "GUIA-1"), (order.Status, order.TrackingCode));

        Assert.False(order.MarkShipped("GUIA-2", Now));
        Assert.False(order.MarkPaid(Now));
        Assert.False(order.Cancel(Now));
        Assert.Equal("GUIA-1", order.TrackingCode);
    }

    [Fact]
    public void Only_a_shipped_order_can_be_delivered_and_that_is_final()
    {
        var order = NewOrder();
        order.MarkPaid(Now);
        Assert.False(order.MarkDelivered(Now));

        order.MarkShipped(null, Now);
        Assert.True(order.MarkDelivered(Now));
        Assert.Equal((OrderStatus.Delivered, Now), (order.Status, order.DeliveredAt));

        Assert.False(order.MarkDelivered(Now));
        Assert.False(order.MarkPaid(Now));
        Assert.False(order.CancelPaid("Too late", Now));
    }

    [Fact]
    public void A_paid_order_is_cancelled_with_a_reason_until_it_ships()
    {
        Assert.False(NewOrder().CancelPaid("Not paid yet", Now));

        var order = NewOrder();
        order.MarkPaid(Now);
        Assert.Throws<ArgumentException>(() => order.CancelPaid("  ", Now));
        Assert.True(order.CancelPaid(" Se rompió ", Now));
        Assert.Equal((OrderStatus.Cancelled, "Se rompió"), (order.Status, order.CancellationReason));

        var shipped = NewOrder();
        shipped.MarkPaid(Now);
        shipped.MarkShipped(null, Now);
        Assert.False(shipped.CancelPaid("Too late", Now));
    }

    private static Order NewOrder() => Order.Place(
        Guid.NewGuid(), "checkout-key", new byte[32],
        PriceCalculator.Quote([new PricingItem(Guid.NewGuid(), "SKU", "Item", Money.FromPesos(10_000), 0, 1)]),
        Guid.NewGuid(), new ShippingAddress("Ana", "3001234567", "Calle 1", "Sonsón", "Antioquia"), Now);
}
