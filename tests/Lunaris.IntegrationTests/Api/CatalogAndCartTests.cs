using System.Net;
using System.Net.Http.Json;
using Lunaris.Api.Features.Auth;
using Lunaris.Api.Features.Cart;
using Lunaris.Api.Features.Catalog;
using Lunaris.Domain;

namespace Lunaris.IntegrationTests.Api;

public sealed class CatalogAndCartTests(SqlServerFixture sql) : ApiTestBase(sql)
{
    [Fact]
    public async Task Catalog_shows_active_variants_with_server_prices()
    {
        var variants = await SeedProductAsync((45_000, 3), (50_000, 0), (60_000, 5));
        await UpdateVariantAsync(variants[0].Id, v => v.SetDiscount(10));
        await UpdateVariantAsync(variants[2].Id, v => v.Deactivate());

        var catalog = await NewClient().GetFromJsonAsync<CatalogResponse>("/api/catalog", Json);

        var product = Assert.Single(catalog!.Products);
        Assert.Equal(2, product.Variants.Count);
        var discounted = product.Variants.Single(v => v.Id == variants[0].Id);
        Assert.Equal((4_500_000, 4_050_000, true, true), (discounted.PriceCents, discounted.UnitPriceCents, discounted.InStock, discounted.LowStock));
        var soldOut = product.Variants.Single(v => v.Id == variants[1].Id);
        Assert.Equal((false, false), (soldOut.InStock, soldOut.LowStock));
    }

    [Fact]
    public async Task Unchanged_catalog_revalidates_with_an_empty_304()
    {
        await SeedProductAsync((45_000, 3));
        var client = NewClient();

        var first = await client.GetAsync("/api/catalog");
        var etag = first.Headers.ETag;
        Assert.NotNull(etag);

        using var revalidate = new HttpRequestMessage(HttpMethod.Get, "/api/catalog");
        revalidate.Headers.IfNoneMatch.Add(etag);
        var second = await client.SendAsync(revalidate);

        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
        Assert.Empty(await second.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Quote_uses_server_prices_and_flags_prices_the_customer_did_not_see()
    {
        var variant = (await SeedProductAsync((45_000, 3)))[0];

        // The customer built the cart offline when the shirt cost 40.000.
        var cart = await QuoteAsync(new CartLineRequest(variant.Id, 2, KnownUnitPriceCents: Money.FromPesos(40_000).Cents));

        Assert.Equal(Money.FromPesos(90_000).Cents, cart.TotalCents);
        var issue = Assert.Single(cart.Issues);
        Assert.Equal((CartIssueCode.PriceChanged, Money.FromPesos(45_000).Cents), (issue.Code, issue.CurrentUnitPriceCents));
        Assert.True(cart.CanCheckout);
    }

    [Fact]
    public async Task Quote_reports_stock_and_availability_problems()
    {
        var variants = await SeedProductAsync((10_000, 0), (10_000, 1), (10_000, 5), (10_000, 5));
        await UpdateVariantAsync(variants[3].Id, v => v.Deactivate());

        var cart = await QuoteAsync(
            new CartLineRequest(variants[0].Id, 1, null),
            new CartLineRequest(variants[1].Id, 2, null),
            new CartLineRequest(variants[2].Id, 1, null),
            new CartLineRequest(variants[3].Id, 1, null),
            new CartLineRequest(Guid.NewGuid(), 1, null));

        Assert.False(cart.CanCheckout);
        Assert.Equal(variants[2].Id, Assert.Single(cart.Lines).VariantId);
        Assert.Equal(CartIssueCode.OutOfStock, cart.Issues.Single(i => i.VariantId == variants[0].Id).Code);
        var insufficient = cart.Issues.Single(i => i.VariantId == variants[1].Id);
        Assert.Equal((CartIssueCode.InsufficientStock, 1), (insufficient.Code, insufficient.Available));
        Assert.Equal(CartIssueCode.Unavailable, cart.Issues.Single(i => i.VariantId == variants[3].Id).Code);
        Assert.Equal(5, cart.Issues.Count + cart.Lines.Count);
    }

    [Fact]
    public async Task Cart_follows_the_customer_to_another_device()
    {
        var variant = (await SeedProductAsync((45_000, 3)))[0];
        var (phone, _) = await NewCustomerAsync("devices@example.com");

        var put = await phone.PutAsJsonAsync("/api/cart", new CartRequest([new CartLineRequest(variant.Id, 2, null)]));
        put.EnsureSuccessStatusCode();

        var laptop = NewClient();
        var login = await laptop.PostAsJsonAsync("/api/auth/login", new LoginRequest("devices@example.com", "correct-horse-battery"));
        var auth = (await login.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
        laptop.DefaultRequestHeaders.Authorization = new("Bearer", auth.AccessToken);

        var cart = await laptop.GetFromJsonAsync<CartResponse>("/api/cart", Json);
        Assert.Equal((variant.Id, 2), (cart!.Lines.Single().VariantId, cart.Lines.Single().Quantity));
    }

    [Fact]
    public async Task Invalid_quantities_are_rejected()
    {
        var variant = (await SeedProductAsync((45_000, 3)))[0];

        var response = await NewClient().PostAsJsonAsync("/api/cart/quote", new CartRequest([new CartLineRequest(variant.Id, 0, null)]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<CartResponse> QuoteAsync(params CartLineRequest[] lines)
    {
        var response = await NewClient().PostAsJsonAsync("/api/cart/quote", new CartRequest(lines));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CartResponse>(Json))!;
    }
}
