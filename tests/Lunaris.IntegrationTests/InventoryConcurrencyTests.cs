using Lunaris.Domain.Inventory;
using Microsoft.EntityFrameworkCore;

namespace Lunaris.IntegrationTests;

/// <summary>Many buyers hitting the same rows at the same time against a real SQL Server.</summary>
[Collection(SqlServerTestGroup.Name)]
public sealed class InventoryConcurrencyTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Only_one_of_many_concurrent_buyers_gets_the_last_unit()
    {
        const int buyers = 50;
        await using var h = await InventoryHarness.CreateAsync(sql);
        var variant = (await h.SeedVariantsAsync(1))[0];

        var results = await InventoryHarness.RunConcurrentlyAsync(buyers, _ => h.Inventory.ReserveAsync([new(variant, 1)]));

        var winner = Assert.Single(results, r => r.Succeeded);
        Assert.All(results.Where(r => !r.Succeeded), r => Assert.Equal(0, r.Shortages.Single().Available));

        var stock = await h.GetStockAsync(variant);
        Assert.Equal((1, 1), (stock.OnHand, stock.Reserved));

        Assert.Equal(CommitResult.Committed, await h.Inventory.CommitAsync(winner.Reservation!.Id));
        stock = await h.GetStockAsync(variant);
        Assert.Equal((0, 0), (stock.OnHand, stock.Reserved));
    }

    [Fact]
    public async Task Concurrent_buyers_never_oversell_and_never_undersell_limited_stock()
    {
        const int onHand = 10;
        const int buyers = 40;
        await using var h = await InventoryHarness.CreateAsync(sql);
        var variant = (await h.SeedVariantsAsync(onHand))[0];

        var results = await InventoryHarness.RunConcurrentlyAsync(buyers, async i =>
        {
            var quantity = i % 3 + 1;
            return (Quantity: quantity, Attempt: await h.Inventory.ReserveAsync([new(variant, quantity)]));
        });

        var sold = results.Where(r => r.Attempt.Succeeded).Sum(r => r.Quantity);
        var stock = await h.GetStockAsync(variant);

        Assert.True(sold <= onHand);
        Assert.Equal(sold, stock.Reserved);
        Assert.Equal(onHand, stock.OnHand);

        // Every rejected buyer asked for more than what is left: no unit was lost to a race.
        Assert.All(results.Where(r => !r.Attempt.Succeeded), r => Assert.True(r.Quantity > stock.Available));
    }

    [Fact]
    public async Task Payment_confirmation_racing_the_expiry_sweep_leaves_consistent_stock()
    {
        const int rounds = 15;
        await using var h = await InventoryHarness.CreateAsync(sql);
        var variant = (await h.SeedVariantsAsync(100))[0];

        for (var round = 1; round <= rounds; round++)
        {
            var reservationId = await h.ReserveOrFailAsync(variant, 2);
            h.Time.Advance(InventoryHarness.Ttl);

            var commit = Task.Run(() => h.Inventory.CommitAsync(reservationId));
            var expire = Task.Run(() => h.Inventory.ExpireDueAsync());
            await Task.WhenAll(commit, expire);

            // Whichever wins, the paid order ends committed exactly once: if the sweep expired it
            // first, the commit re-takes the (still available) units.
            Assert.Equal(CommitResult.Committed, await commit);
            Assert.Equal(ReservationStatus.Committed, (await h.GetReservationAsync(reservationId)).Status);
            var stock = await h.GetStockAsync(variant);
            Assert.Equal((100 - 2 * round, 0), (stock.OnHand, stock.Reserved));
        }
    }

    [Fact]
    public async Task Stale_write_is_rejected_by_rowversion()
    {
        await using var h = await InventoryHarness.CreateAsync(sql);
        var variant = (await h.SeedVariantsAsync(5))[0];

        await using var first = await h.NewDbAsync();
        await using var second = await h.NewDbAsync();
        var a = await first.StockItems.SingleAsync(s => s.VariantId == variant);
        var b = await second.StockItems.SingleAsync(s => s.VariantId == variant);

        a.TryAdjustOnHand(-5);
        b.TryAdjustOnHand(-5);
        await first.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    [Fact]
    public async Task Database_rejects_oversold_state_even_bypassing_the_domain()
    {
        await using var h = await InventoryHarness.CreateAsync(sql);
        var variant = (await h.SeedVariantsAsync(1))[0];
        await using var db = await h.NewDbAsync();

        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() =>
            db.Database.ExecuteSqlAsync($"UPDATE StockItems SET Reserved = OnHand + 1 WHERE VariantId = {variant}"));
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() =>
            db.Database.ExecuteSqlAsync($"UPDATE StockItems SET OnHand = -1, Reserved = 0 WHERE VariantId = {variant}"));
    }
}
