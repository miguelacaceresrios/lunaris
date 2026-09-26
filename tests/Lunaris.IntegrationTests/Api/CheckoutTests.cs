using System.Net;
using System.Net.Http.Json;
using Lunaris.Api.Features.Checkout;
using Lunaris.Api.Features.Orders;
using Lunaris.Domain;
using Lunaris.Domain.Ordering;
using Microsoft.EntityFrameworkCore;

namespace Lunaris.IntegrationTests.Api;

public sealed class CheckoutTests(SqlServerFixture sql) : ApiTestBase(sql)
{
    private static readonly ShippingAddressRequest Address = new("Ana Pérez", "+57 300 123 4567", "Vereda El Carmen, finca La Esperanza", "Sonsón", "Antioquia");

    [Fact]
    public async Task Checkout_charges_the_server_price_and_reserves_stock()
    {
        var variant = (await SeedProductAsync((45_000, 3)))[0];
        await UpdateVariantAsync(variant.Id, v => v.SetDiscount(10));
        var (client, _) = await NewCustomerAsync();

        var response = await CheckoutAsync(client, "order-0001", Request(variant.Id, 2, expectedPesos: 81_000));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = (await response.Content.ReadFromJsonAsync<OrderResponse>(Json))!;
        Assert.Equal((OrderStatus.PendingPayment, Money.FromPesos(90_000).Cents, Money.FromPesos(9_000).Cents, Money.FromPesos(81_000).Cents),
            (order.Status, order.SubtotalCents, order.DiscountCents, order.TotalCents));
        Assert.Equal(response.Headers.Location!.ToString(), $"/api/orders/{order.Id}");

        var stock = await GetStockAsync(variant.Id);
        Assert.Equal((3, 2), (stock.OnHand, stock.Reserved));
    }

    [Fact]
    public async Task Checkout_is_refused_when_the_total_changed_since_the_customer_saw_it()
    {
        var variant = (await SeedProductAsync((45_000, 3)))[0];
        var (client, _) = await NewCustomerAsync();
        await UpdateVariantAsync(variant.Id, v => v.ChangePrice(Money.FromPesos(50_000)));

        var response = await CheckoutAsync(client, "order-0001", Request(variant.Id, 1, expectedPesos: 45_000));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await ReadJsonAsync(response);
        Assert.Equal(CheckoutService.TotalChanged, problem.GetProperty("reason").GetString());
        Assert.Equal(Money.FromPesos(50_000).Cents, problem.GetProperty("cart").GetProperty("totalCents").GetInt64());
        Assert.Equal(0, (await GetStockAsync(variant.Id)).Reserved);
    }

    [Fact]
    public async Task Retried_checkout_with_the_same_key_returns_the_same_order()
    {
        var variant = (await SeedProductAsync((45_000, 3)))[0];
        var (client, _) = await NewCustomerAsync();
        var request = Request(variant.Id, 1, expectedPesos: 45_000);

        var first = await CheckoutAsync(client, "retry-key-1", request);
        var retry = await CheckoutAsync(client, "retry-key-1", request);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(
            (await first.Content.ReadFromJsonAsync<OrderResponse>(Json))!.Id,
            (await retry.Content.ReadFromJsonAsync<OrderResponse>(Json))!.Id);
        Assert.Equal(1, (await GetStockAsync(variant.Id)).Reserved);
    }

    [Fact]
    public async Task Duplicate_submissions_arriving_together_create_one_order()
    {
        var variant = (await SeedProductAsync((45_000, 10)))[0];
        var (client, auth) = await NewCustomerAsync();
        var request = Request(variant.Id, 1, expectedPesos: 45_000);

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => CheckoutAsync(client, "double-tap-1", request)));

        Assert.All(responses, r => Assert.True(r.IsSuccessStatusCode, r.StatusCode.ToString()));
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        await using var db = await NewDbAsync();
        Assert.Equal(1, await db.Orders.CountAsync(o => o.CustomerId == auth.User.Id));
        Assert.Equal(1, (await GetStockAsync(variant.Id)).Reserved);
    }

    [Fact]
    public async Task Reusing_a_key_for_a_different_cart_is_rejected()
    {
        var variant = (await SeedProductAsync((45_000, 10)))[0];
        var (client, _) = await NewCustomerAsync();

        await CheckoutAsync(client, "reused-key-1", Request(variant.Id, 1, expectedPesos: 45_000));
        var response = await CheckoutAsync(client, "reused-key-1", Request(variant.Id, 2, expectedPesos: 90_000));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Checkout_requires_an_idempotency_key()
    {
        var variant = (await SeedProductAsync((45_000, 3)))[0];
        var (client, _) = await NewCustomerAsync();

        var response = await client.PostAsJsonAsync("/api/checkout", Request(variant.Id, 1, expectedPesos: 45_000));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Two_customers_racing_for_the_last_unit_produce_one_order()
    {
        var variant = (await SeedProductAsync((45_000, 1)))[0];
        var customers = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => NewCustomerAsync()));

        var responses = await Task.WhenAll(customers.Select(c =>
            CheckoutAsync(c.Client, "last-unit-1", Request(variant.Id, 1, expectedPesos: 45_000))));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Created), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        var stock = await GetStockAsync(variant.Id);
        Assert.Equal((1, 1), (stock.OnHand, stock.Reserved));
    }

    [Fact]
    public async Task Customers_only_see_their_own_orders()
    {
        var variant = (await SeedProductAsync((45_000, 3)))[0];
        var (owner, _) = await NewCustomerAsync();
        var (other, _) = await NewCustomerAsync();
        var created = await CheckoutAsync(owner, "mine-00001", Request(variant.Id, 1, expectedPesos: 45_000));
        var order = (await created.Content.ReadFromJsonAsync<OrderResponse>(Json))!;

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/orders/{order.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/orders/{order.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/orders/{order.Id}/cancel", null)).StatusCode);
        Assert.Empty((await other.GetFromJsonAsync<List<OrderSummaryResponse>>("/api/orders", Json))!);
    }

    [Fact]
    public async Task Cancelling_a_pending_order_returns_the_stock()
    {
        var variant = (await SeedProductAsync((45_000, 3)))[0];
        var (client, _) = await NewCustomerAsync();
        var created = await CheckoutAsync(client, "cancel-0001", Request(variant.Id, 2, expectedPesos: 90_000));
        var order = (await created.Content.ReadFromJsonAsync<OrderResponse>(Json))!;

        var cancel = await client.PostAsync($"/api/orders/{order.Id}/cancel", null);
        var cancelAgain = await client.PostAsync($"/api/orders/{order.Id}/cancel", null);

        Assert.Equal(OrderStatus.Cancelled, (await cancel.Content.ReadFromJsonAsync<OrderResponse>(Json))!.Status);
        Assert.Equal(HttpStatusCode.Conflict, cancelAgain.StatusCode);
        Assert.Equal(0, (await GetStockAsync(variant.Id)).Reserved);
    }

    [Fact]
    public async Task Anonymous_checkout_is_rejected()
    {
        var variant = (await SeedProductAsync((45_000, 3)))[0];

        var response = await CheckoutAsync(NewClient(), "anon-00001", Request(variant.Id, 1, expectedPesos: 45_000));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static CheckoutRequest Request(Guid variantId, int quantity, long expectedPesos) =>
        new([new CheckoutLineRequest(variantId, quantity)], Money.FromPesos(expectedPesos).Cents, Address);

    private static Task<HttpResponseMessage> CheckoutAsync(HttpClient client, string key, CheckoutRequest request)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, "/api/checkout") { Content = JsonContent.Create(request, options: Json) };
        message.Headers.Add("Idempotency-Key", key);
        return client.SendAsync(message);
    }
}
