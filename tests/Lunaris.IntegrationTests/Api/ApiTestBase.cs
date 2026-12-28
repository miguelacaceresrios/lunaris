using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Lunaris.Api.Features.Auth;
using Lunaris.Domain;
using Lunaris.Domain.Catalog;
using Lunaris.Domain.Inventory;
using Lunaris.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Lunaris.IntegrationTests.Api;

public sealed class LunarisApiFactory(string connectionString, int loginPerMinute) : WebApplicationFactory<Program>
{
    public const string AllowedOrigin = "https://shop.example";
    public const string EventsSecret = "test_events_secret";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Lunaris", connectionString);
        builder.UseSetting("Auth:SigningKey", "integration-tests-signing-key-0123456789abcdef");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Cors:AllowedOrigins:0", AllowedOrigin);
        builder.UseSetting("RateLimits:LoginPerMinute", loginPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimits:RegisterPerMinute", "1000");
        builder.UseSetting("RateLimits:CheckoutPerMinute", "1000");
        builder.UseSetting("Wompi:StorefrontUrl", AllowedOrigin);
        builder.UseSetting("Wompi:PublicKey", "pub_test_key");
        builder.UseSetting("Wompi:IntegritySecret", "test_integrity_secret");
        builder.UseSetting("Wompi:EventsSecret", EventsSecret);
    }
}

// Fresh app + database per test so tests never see each other's data.
[Collection(SqlServerTestGroup.Name)]
public abstract class ApiTestBase(SqlServerFixture sql) : IAsyncLifetime
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    protected virtual int LoginPerMinute => 1000;

    protected LunarisApiFactory Factory { get; private set; } = null!;

    public Task InitializeAsync()
    {
        Factory = new LunarisApiFactory(sql.NewDatabaseConnectionString(), LoginPerMinute);
        _ = Factory.Server; // Starts the app, which applies the migrations.
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await Factory.DisposeAsync();

    // https so the Secure refresh cookie is stored and sent back.
    protected HttpClient NewClient(bool handleCookies = true) =>
        Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = handleCookies,
        });

    protected async Task<(HttpClient Client, AuthResponse Auth)> NewCustomerAsync(string? email = null)
    {
        var client = NewClient();
        var response = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email ?? $"{Guid.NewGuid():N}@example.com", "correct-horse-battery"));
        response.EnsureSuccessStatusCode();

        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return (client, auth);
    }

    protected async Task<ProductVariant[]> SeedProductAsync(params (long Pesos, int Stock)[] variants)
    {
        await using var db = await NewDbAsync();
        var category = new Category("Ropa", $"ropa-{Guid.NewGuid():N}");
        var product = new Product(category.Id, "Camiseta", $"camiseta-{Guid.NewGuid():N}", "");
        var created = variants
            .Select((v, i) => product.AddVariant($"SKU-{Guid.NewGuid():N}", $"Talla {i}", Money.FromPesos(v.Pesos)))
            .ToArray();

        db.AddRange(category, product);
        db.StockItems.AddRange(created.Select((v, i) => new StockItem(v.Id, variants[i].Stock)));
        await db.SaveChangesAsync();
        return created;
    }

    protected async Task UpdateVariantAsync(Guid variantId, Action<ProductVariant> change)
    {
        await using var db = await NewDbAsync();
        change(await db.ProductVariants.SingleAsync(v => v.Id == variantId));
        await db.SaveChangesAsync();
    }

    protected async Task<StockItem> GetStockAsync(Guid variantId)
    {
        await using var db = await NewDbAsync();
        return await db.StockItems.AsNoTracking().SingleAsync(s => s.VariantId == variantId);
    }

    protected Task<LunarisDbContext> NewDbAsync() =>
        Factory.Services.GetRequiredService<IDbContextFactory<LunarisDbContext>>().CreateDbContextAsync();

    protected static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(Json))!;
}
