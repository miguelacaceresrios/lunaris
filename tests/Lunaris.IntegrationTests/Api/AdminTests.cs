using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Lunaris.Api.Features.Admin;
using Lunaris.Api.Features.Auth;
using Lunaris.Api.Features.Catalog;
using Lunaris.Domain.Accounts;
using Lunaris.Domain.Ordering;
using Lunaris.Domain.Payments;

namespace Lunaris.IntegrationTests.Api;

public sealed class AdminTests(SqlServerFixture sql) : OrderTestBase(sql)
{
    [Fact]
    public async Task Only_admins_get_in()
    {
        var (customer, _) = await NewCustomerAsync();
        string[] paths = ["orders", $"orders/{Guid.NewGuid()}", "refunds", "catalog"];
        foreach (var path in paths)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await NewClient().GetAsync($"/api/admin/{path}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync($"/api/admin/{path}")).StatusCode);
        }

        string[] writes =
        [
            $"orders/{Guid.NewGuid()}/ship", $"payments/{Guid.NewGuid()}/refunded", "categories", "products",
            $"products/{Guid.NewGuid()}/variants", $"variants/{Guid.NewGuid()}/stock",
        ];
        foreach (var path in writes)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.PostAsJsonAsync($"/api/admin/{path}", new { })).StatusCode);
        }
    }

    [Fact]
    public async Task Losing_the_role_takes_effect_at_once()
    {
        var (admin, email) = await NewAdminAsync();
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/admin/orders")).StatusCode);

        Assert.True(await AdminCommand.SetRoleAsync(Factory.Services, email, UserRole.Customer));

        Assert.Equal(HttpStatusCode.Unauthorized, (await admin.GetAsync("/api/admin/orders")).StatusCode);
        Assert.False(await AdminCommand.SetRoleAsync(Factory.Services, "nobody@example.com", UserRole.Admin));
    }

    [Fact]
    public async Task Paid_order_is_shipped_and_the_customer_sees_the_tracking_code()
    {
        var (admin, _) = await NewAdminAsync();
        var (client, order, _) = await PlaceOrderAsync(stock: 3);
        Assert.Equal(HttpStatusCode.Conflict, (await ShipAsync(admin, order.Id, "GUIA-1")).StatusCode);

        await NotifyAsync(order.Id, "tx-1");
        var toShip = await ListAsync(admin, "?status=paid");
        Assert.Equal((order.Id, "Sonsón", 1), (Assert.Single(toShip.Orders).Id, toShip.Orders[0].City, toShip.ToShip));

        Assert.Equal(HttpStatusCode.OK, (await ShipAsync(admin, order.Id, "GUIA-1")).StatusCode);

        var shipped = await GetOrderAsync(client, order.Id);
        Assert.Equal((OrderStatus.Shipped, "GUIA-1"), (shipped.Status, shipped.TrackingCode));
        Assert.Equal(HttpStatusCode.Conflict, (await ShipAsync(admin, order.Id, "GUIA-2")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ShipAsync(admin, Guid.NewGuid(), null)).StatusCode);
        Assert.Empty((await ListAsync(admin, "?status=paid")).Orders);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/admin/orders?status=lost")).StatusCode);
    }

    [Fact]
    public async Task A_second_payment_after_shipping_is_refunded_only_once()
    {
        var (admin, _) = await NewAdminAsync();
        var (client, order, variantId) = await PlaceOrderAsync(stock: 3);
        await NotifyAsync(order.Id, "tx-1");
        await ShipAsync(admin, order.Id, null);

        await NotifyAsync(order.Id, "tx-2");

        Assert.Equal(OrderStatus.Shipped, (await GetOrderAsync(client, order.Id)).Status);
        Assert.Equal(2, (await GetStockAsync(variantId)).OnHand);
        var refund = Assert.Single((await admin.GetFromJsonAsync<List<AdminRefundResponse>>("/api/admin/refunds", Json))!);
        Assert.Equal(("tx-2", RefundReason.AlreadyPaid), (refund.Payment.TransactionId, refund.Payment.RefundReason));

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ =>
            admin.PostAsync($"/api/admin/payments/{refund.Payment.Id}/refunded", null)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.OK), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        Assert.False((await GetOrderAsync(client, order.Id)).RefundPending);
        Assert.Empty((await admin.GetFromJsonAsync<List<AdminRefundResponse>>("/api/admin/refunds", Json))!);
        var payment = Assert.Single(await GetPaymentsAsync(order.Id), p => p.Outcome == PaymentOutcome.Refunded);
        Assert.NotNull(payment.RefundedBy);

        // A repeated event doesn't bring the refund back.
        await NotifyAsync(order.Id, "tx-2");
        Assert.Equal(2, (await GetPaymentsAsync(order.Id)).Count);
    }

    [Fact]
    public async Task A_payment_that_was_used_cannot_be_marked_as_refunded()
    {
        var (admin, _) = await NewAdminAsync();
        var (_, order, _) = await PlaceOrderAsync(stock: 3);
        await NotifyAsync(order.Id, "tx-1");
        var payment = Assert.Single(await GetPaymentsAsync(order.Id));

        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/admin/payments/{payment.Id}/refunded", null)).StatusCode);
    }

    [Fact]
    public async Task New_product_reaches_the_shop_and_can_be_hidden()
    {
        var (admin, _) = await NewAdminAsync();
        var category = await PostAsync<AdminCategoryResponse>(admin, "categories", new { name = "Cerámica fina" });
        Assert.Equal("ceramica-fina", category.Slug);

        var product = await PostAsync<AdminProductResponse>(admin, "products",
            new { categoryId = category.Id, name = "Jarra de té", description = "Gres", imageUrl = "/img/jarra-ceramica.webp" });
        Assert.Equal("jarra-de-te", product.Slug);
        Assert.Null(await FindInShopAsync(product.Id)); // Nothing to sell yet.

        product = await PostAsync<AdminProductResponse>(admin, $"products/{product.Id}/variants",
            new { sku = "te-1", name = "1 litro", priceCents = 9_500_000, discountPercent = 10, stock = 2 });
        var variant = Assert.Single(product.Variants);
        Assert.Equal(("TE-1", 2), (variant.Sku, variant.OnHand));
        var inShop = Assert.Single((await FindInShopAsync(product.Id))!.Variants);
        Assert.Equal((8_550_000L, true), (inShop.UnitPriceCents, inShop.InStock));

        var hide = new { categoryId = category.Id, name = "Jarra de té", description = "Gres", isActive = false };
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/admin/products/{product.Id}", hide)).StatusCode);
        Assert.Null(await FindInShopAsync(product.Id));
    }

    [Fact]
    public async Task Duplicates_and_bad_data_are_rejected()
    {
        var (admin, _) = await NewAdminAsync();
        var category = await PostAsync<AdminCategoryResponse>(admin, "categories", new { name = "Baño" });
        var product = await PostAsync<AdminProductResponse>(admin, "products", new { categoryId = category.Id, name = "Jabón" });
        await PostAsync<AdminProductResponse>(admin, $"products/{product.Id}/variants", new { sku = "J-1", name = "Barra", priceCents = 100_000, stock = 1 });

        await RejectsAsync(HttpStatusCode.Conflict, "categories", new { name = "bano" });
        await RejectsAsync(HttpStatusCode.Conflict, "products", new { categoryId = category.Id, name = "JABON" });
        await RejectsAsync(HttpStatusCode.Conflict, $"products/{product.Id}/variants", new { sku = "j-1", name = "Otra", priceCents = 100_000, stock = 1 });
        await RejectsAsync(HttpStatusCode.BadRequest, "products", new { categoryId = Guid.NewGuid(), name = "Sales" });
        await RejectsAsync(HttpStatusCode.BadRequest, "products", new { categoryId = category.Id, name = "???" });
        await RejectsAsync(HttpStatusCode.BadRequest, "products", new { categoryId = category.Id, name = "Sales", imageUrl = "javascript:alert(1)" });
        await RejectsAsync(HttpStatusCode.BadRequest, "products", new { categoryId = category.Id, name = "Sales", imageUrl = "//evil.example/x.png" });
        await RejectsAsync(HttpStatusCode.BadRequest, $"products/{product.Id}/variants", new { sku = "J-2", name = "Gratis", priceCents = 0, stock = 1 });
        await RejectsAsync(HttpStatusCode.BadRequest, $"products/{product.Id}/variants", new { sku = "J-2", name = "Barra", priceCents = 100_000, discountPercent = 101 });

        async Task RejectsAsync(HttpStatusCode expected, string path, object body) =>
            Assert.Equal(expected, (await admin.PostAsJsonAsync($"/api/admin/{path}", body)).StatusCode);
    }

    [Fact]
    public async Task Stock_is_adjusted_by_difference_and_never_below_what_is_reserved()
    {
        var (admin, _) = await NewAdminAsync();
        var (_, _, variantId) = await PlaceOrderAsync(stock: 3); // One unit reserved.

        Assert.Equal(HttpStatusCode.OK, (await AdjustAsync(5)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await AdjustAsync(-8)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await AdjustAsync(-7)).StatusCode);
        var stock = await GetStockAsync(variantId);
        Assert.Equal((1, 1), (stock.OnHand, stock.Reserved));

        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => AdjustAsync(1)));
        Assert.Equal(7, (await GetStockAsync(variantId)).OnHand);

        Task<HttpResponseMessage> AdjustAsync(int delta) =>
            admin.PostAsJsonAsync($"/api/admin/variants/{variantId}/stock", new { delta });
    }

    [Fact]
    public async Task Changing_a_price_does_not_touch_orders_already_placed()
    {
        var (admin, _) = await NewAdminAsync();
        var (client, order, variantId) = await PlaceOrderAsync(stock: 3);

        var edit = new { name = "Talla única", priceCents = PriceCents * 2, discountPercent = 0, isActive = true };
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/admin/variants/{variantId}", edit)).StatusCode);

        Assert.Equal(PriceCents, (await GetOrderAsync(client, order.Id)).TotalCents);
        var catalog = (await admin.GetFromJsonAsync<AdminCatalogResponse>("/api/admin/catalog", Json))!;
        var variant = Assert.Single(catalog.Products.SelectMany(p => p.Variants));
        Assert.Equal(("Talla única", PriceCents * 2, 1), (variant.Name, variant.PriceCents, variant.Reserved));
    }

    private async Task<(HttpClient Client, string Email)> NewAdminAsync()
    {
        var (client, auth) = await NewCustomerAsync();
        Assert.True(await AdminCommand.SetRoleAsync(Factory.Services, auth.User.Email, UserRole.Admin));

        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(auth.User.Email, "correct-horse-battery"));
        var session = (await login.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
        Assert.Equal(UserRole.Admin, session.User.Role);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return (client, auth.User.Email);
    }

    private static async Task<T> PostAsync<T>(HttpClient admin, string path, object body)
    {
        var response = await admin.PostAsJsonAsync($"/api/admin/{path}", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static Task<HttpResponseMessage> ShipAsync(HttpClient admin, Guid orderId, string? trackingCode) =>
        admin.PostAsJsonAsync($"/api/admin/orders/{orderId}/ship", new ShipOrderRequest(trackingCode));

    private static async Task<AdminOrderPage> ListAsync(HttpClient admin, string query) =>
        (await admin.GetFromJsonAsync<AdminOrderPage>($"/api/admin/orders{query}", Json))!;

    private async Task<ProductResponse?> FindInShopAsync(Guid productId) =>
        (await NewClient().GetFromJsonAsync<CatalogResponse>("/api/catalog", Json))!.Products.SingleOrDefault(p => p.Id == productId);
}
