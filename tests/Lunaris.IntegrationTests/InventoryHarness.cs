using Lunaris.Domain;
using Lunaris.Domain.Catalog;
using Lunaris.Domain.Inventory;
using Lunaris.Infrastructure;
using Lunaris.Infrastructure.Inventory;
using Lunaris.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Lunaris.IntegrationTests;

/// <summary>Real DI container + migrated database + controllable clock.</summary>
internal sealed class InventoryHarness : IAsyncDisposable
{
    public static readonly TimeSpan Ttl = TimeSpan.FromMinutes(15);

    private readonly ServiceProvider _services;

    private InventoryHarness(ServiceProvider services)
    {
        _services = services;
        Inventory = services.GetRequiredService<InventoryService>();
        Time = (FakeTimeProvider)services.GetRequiredService<TimeProvider>();
    }

    public InventoryService Inventory { get; }

    public FakeTimeProvider Time { get; }

    public static async Task<InventoryHarness> CreateAsync(SqlServerFixture sql)
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)))
            .AddLunarisInfrastructure(sql.NewDatabaseConnectionString(), o => o.ReservationTtl = Ttl)
            .BuildServiceProvider();

        var harness = new InventoryHarness(services);
        await using var db = await harness.NewDbAsync();
        await db.Database.MigrateAsync();
        return harness;
    }

    public Task<LunarisDbContext> NewDbAsync() =>
        _services.GetRequiredService<IDbContextFactory<LunarisDbContext>>().CreateDbContextAsync();

    /// <summary>Creates one product with a variant per entry, each with that many units on hand.</summary>
    public async Task<Guid[]> SeedVariantsAsync(params int[] onHand)
    {
        await using var db = await NewDbAsync();
        var category = new Category("Ropa", $"ropa-{Guid.NewGuid():N}");
        var product = new Product(category.Id, "Camiseta", $"camiseta-{Guid.NewGuid():N}", "Algodón");
        var variants = onHand
            .Select((_, i) => product.AddVariant($"SKU-{Guid.NewGuid():N}", $"Talla {i}", Money.FromPesos(45_000)))
            .ToArray();

        db.AddRange(category, product);
        db.StockItems.AddRange(variants.Select((v, i) => new StockItem(v.Id, onHand[i])));
        await db.SaveChangesAsync();
        return variants.Select(v => v.Id).ToArray();
    }

    public async Task<StockItem> GetStockAsync(Guid variantId)
    {
        await using var db = await NewDbAsync();
        return await db.StockItems.AsNoTracking().SingleAsync(s => s.VariantId == variantId);
    }

    public async Task<Reservation> GetReservationAsync(Guid reservationId)
    {
        await using var db = await NewDbAsync();
        return await db.Reservations.AsNoTracking().Include(r => r.Lines).SingleAsync(r => r.Id == reservationId);
    }

    public async Task<Guid> ReserveOrFailAsync(Guid variantId, int quantity)
    {
        var attempt = await Inventory.ReserveAsync([new(variantId, quantity)]);
        Assert.True(attempt.Succeeded);
        return attempt.Reservation.Id;
    }

    /// <summary>Runs the calls truly in parallel: all tasks are parked on a gate and released at once.</summary>
    public static async Task<T[]> RunConcurrentlyAsync<T>(int count, Func<int, Task<T>> call)
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, count)
            .Select(i => Task.Run(async () =>
            {
                await gate.Task;
                return await call(i);
            }))
            .ToArray();
        gate.SetResult();
        return await Task.WhenAll(tasks);
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();
}
