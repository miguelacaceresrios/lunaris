using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Lunaris.Api.Features.Orders;
using Lunaris.Api.Features.Payments;
using Lunaris.Domain.Ordering;
using Lunaris.Domain.Payments;
using Microsoft.AspNetCore.WebUtilities;

namespace Lunaris.IntegrationTests.Api;

public sealed class PaymentTests(SqlServerFixture sql) : OrderTestBase(sql)
{
    [Fact]
    public async Task Approved_payment_pays_the_order_and_takes_the_stock()
    {
        var (client, order, variantId) = await PlaceOrderAsync(stock: 3);

        Assert.Equal(HttpStatusCode.OK, (await NotifyAsync(order.Id, "tx-1")).StatusCode);

        var paid = await GetOrderAsync(client, order.Id);
        Assert.Equal((OrderStatus.Paid, false), (paid.Status, paid.RefundPending));
        var stock = await GetStockAsync(variantId);
        Assert.Equal((2, 0), (stock.OnHand, stock.Reserved));
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync($"/api/orders/{order.Id}/cancel", null)).StatusCode);
    }

    [Fact]
    public async Task The_same_event_delivered_many_times_at_once_counts_once()
    {
        var (client, order, variantId) = await PlaceOrderAsync(stock: 3);

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => NotifyAsync(order.Id, "tx-1")));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(PaymentOutcome.Applied, Assert.Single(await GetPaymentsAsync(order.Id)).Outcome);
        Assert.Equal(OrderStatus.Paid, (await GetOrderAsync(client, order.Id)).Status);
        Assert.Equal(2, (await GetStockAsync(variantId)).OnHand);
    }

    [Fact]
    public async Task Two_different_payments_at_once_leave_one_to_refund()
    {
        var (client, order, variantId) = await PlaceOrderAsync(stock: 3);

        await Task.WhenAll(NotifyAsync(order.Id, "tx-1"), NotifyAsync(order.Id, "tx-2"));

        var payments = await GetPaymentsAsync(order.Id);
        Assert.Single(payments, p => p.Outcome == PaymentOutcome.Applied);
        Assert.Single(payments, p => p.RefundReason == RefundReason.AlreadyPaid);
        Assert.True((await GetOrderAsync(client, order.Id)).RefundPending);
        Assert.Equal(2, (await GetStockAsync(variantId)).OnHand);
    }

    [Fact]
    public async Task Cancelling_while_the_payment_arrives_never_loses_the_money_or_the_stock()
    {
        var (client, order, variantId) = await PlaceOrderAsync(stock: 3);

        await Task.WhenAll(client.PostAsync($"/api/orders/{order.Id}/cancel", null), NotifyAsync(order.Id, "tx-1"));

        var status = (await GetOrderAsync(client, order.Id)).Status;
        var payment = Assert.Single(await GetPaymentsAsync(order.Id));
        var stock = await GetStockAsync(variantId);
        if (status == OrderStatus.Paid)
        {
            Assert.Equal((PaymentOutcome.Applied, 2, 0), (payment.Outcome, stock.OnHand, stock.Reserved));
        }
        else
        {
            Assert.Equal(OrderStatus.Cancelled, status);
            Assert.Equal((RefundReason.OrderCancelled, 3, 0), (payment.RefundReason, stock.OnHand, stock.Reserved));
        }
    }

    [Fact]
    public async Task Late_payment_revives_an_expired_order_if_the_stock_is_still_there()
    {
        var (client, order, variantId) = await PlaceOrderAsync(stock: 1);
        await ExpireAsync(order.Id);
        Assert.Equal(OrderStatus.Expired, (await GetOrderAsync(client, order.Id)).Status);

        await NotifyAsync(order.Id, "tx-late");

        Assert.Equal(OrderStatus.Paid, (await GetOrderAsync(client, order.Id)).Status);
        var stock = await GetStockAsync(variantId);
        Assert.Equal((0, 0), (stock.OnHand, stock.Reserved));
    }

    [Fact]
    public async Task Late_payment_is_refunded_if_someone_else_took_the_stock()
    {
        var (client, order, variantId) = await PlaceOrderAsync(stock: 1);
        await ExpireAsync(order.Id);
        var (other, _) = await NewCustomerAsync();
        Assert.Equal(HttpStatusCode.Created, (await CheckoutAsync(other, variantId)).StatusCode);

        await NotifyAsync(order.Id, "tx-late");

        var late = await GetOrderAsync(client, order.Id);
        Assert.Equal((OrderStatus.Expired, true), (late.Status, late.RefundPending));
        Assert.Equal(RefundReason.StockUnavailable, Assert.Single(await GetPaymentsAsync(order.Id)).RefundReason);
        Assert.Equal((1, 1), ((await GetStockAsync(variantId)).OnHand, (await GetStockAsync(variantId)).Reserved));
    }

    [Fact]
    public async Task Paying_a_different_amount_does_not_pay_the_order()
    {
        var (client, order, _) = await PlaceOrderAsync(stock: 3);

        await NotifyAsync(order.Id, "tx-cheap", amountCents: 100);

        var pending = await GetOrderAsync(client, order.Id);
        Assert.Equal((OrderStatus.PendingPayment, true), (pending.Status, pending.RefundPending));
    }

    [Fact]
    public async Task Declined_payment_changes_nothing()
    {
        var (client, order, _) = await PlaceOrderAsync(stock: 3);

        Assert.Equal(HttpStatusCode.OK, (await NotifyAsync(order.Id, "tx-1", status: "DECLINED")).StatusCode);

        Assert.Equal(OrderStatus.PendingPayment, (await GetOrderAsync(client, order.Id)).Status);
        Assert.Empty(await GetPaymentsAsync(order.Id));
    }

    [Fact]
    public async Task Events_without_a_valid_signature_are_rejected()
    {
        var (client, order, _) = await PlaceOrderAsync(stock: 3);

        Assert.Equal(HttpStatusCode.Unauthorized, (await NotifyAsync(order.Id, "tx-1", secret: "guess")).StatusCode);
        // Correctly signed, but the amount isn't part of what was signed.
        Assert.Equal(HttpStatusCode.Unauthorized, (await NotifyAsync(order.Id, "tx-1", signedFields: ["transaction.id", "transaction.status"])).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await NewClient().PostAsJsonAsync("/api/payments/wompi/events", new { hello = "world" })).StatusCode);

        Assert.Equal(OrderStatus.PendingPayment, (await GetOrderAsync(client, order.Id)).Status);
    }

    [Fact]
    public async Task Unknown_order_is_acknowledged_so_the_provider_stops_retrying()
    {
        Assert.Equal(HttpStatusCode.OK, (await NotifyAsync(Guid.NewGuid(), "tx-1")).StatusCode);
    }

    [Fact]
    public async Task Payment_link_is_signed_and_only_for_the_owner()
    {
        var (client, order, _) = await PlaceOrderAsync(stock: 3);
        var (other, _) = await NewCustomerAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/orders/{order.Id}/payment", null)).StatusCode);

        var response = await client.PostAsync($"/api/orders/{order.Id}/payment", null);
        var link = (await response.Content.ReadFromJsonAsync<PaymentLinkResponse>(Json))!;

        var query = QueryHelpers.ParseQuery(new Uri(link.Url).Query);
        Assert.Equal(PriceCents.ToString(CultureInfo.InvariantCulture), query["amount-in-cents"]);
        Assert.Equal($"{LunarisApiFactory.AllowedOrigin}/?order={order.Id}", query["redirect-url"]);
        Assert.Equal(
            Wompi.Sha256($"{query["reference"]}{PriceCents}COP{query["expiration-time"]}test_integrity_secret"),
            query["signature:integrity"]);
        Assert.True(Wompi.TryReadReference(query["reference"]!, out var orderId));
        Assert.Equal(order.Id, orderId);
    }

    [Fact]
    public async Task Expired_order_cannot_start_a_payment()
    {
        var (client, order, _) = await PlaceOrderAsync(stock: 3);
        await ExpireAsync(order.Id);

        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync($"/api/orders/{order.Id}/payment", null)).StatusCode);
    }
}
