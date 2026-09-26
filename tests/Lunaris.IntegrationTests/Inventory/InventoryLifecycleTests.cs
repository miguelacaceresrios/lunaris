using Lunaris.Domain.Inventory;

namespace Lunaris.IntegrationTests.Inventory;

[Collection(SqlServerTestGroup.Name)]
public sealed class InventoryLifecycleTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Multi_line_reservation_is_all_or_nothing()
    {
        await using var h = await InventoryHarness.CreateAsync(sql);
        var variants = await h.SeedVariantsAsync(5, 0);

        var attempt = await h.Inventory.ReserveAsync([new(variants[0], 2), new(variants[1], 1)]);

        Assert.False(attempt.Succeeded);
        Assert.Equal(variants[1], Assert.Single(attempt.Shortages).VariantId);
        Assert.Equal(0, (await h.GetStockAsync(variants[0])).Reserved);
    }

    [Fact]
    public async Task Sweep_expires_only_due_reservations_and_returns_their_stock()
    {
        await using var h = await InventoryHarness.CreateAsync(sql);
        var variant = (await h.SeedVariantsAsync(3))[0];
        var reservationId = await h.ReserveOrFailAsync(variant, 2);

        h.Time.Advance(InventoryHarness.Ttl - TimeSpan.FromSeconds(1));
        Assert.Equal(0, await h.Inventory.ExpireDueAsync());

        h.Time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, await h.Inventory.ExpireDueAsync());
        Assert.Equal(0, await h.Inventory.ExpireDueAsync());

        Assert.Equal(ReservationStatus.Expired, (await h.GetReservationAsync(reservationId)).Status);
        Assert.Equal(3, (await h.GetStockAsync(variant)).Available);
    }

    [Fact]
    public async Task Commit_is_idempotent()
    {
        await using var h = await InventoryHarness.CreateAsync(sql);
        var variant = (await h.SeedVariantsAsync(3))[0];
        var reservationId = await h.ReserveOrFailAsync(variant, 2);

        Assert.Equal(CommitResult.Committed, await h.Inventory.CommitAsync(reservationId));
        Assert.Equal(CommitResult.AlreadyCommitted, await h.Inventory.CommitAsync(reservationId));

        var stock = await h.GetStockAsync(variant);
        Assert.Equal((1, 0), (stock.OnHand, stock.Reserved));
    }

    [Fact]
    public async Task Late_payment_after_expiry_fails_cleanly_when_stock_was_resold()
    {
        await using var h = await InventoryHarness.CreateAsync(sql);
        var variant = (await h.SeedVariantsAsync(1))[0];
        var late = await h.ReserveOrFailAsync(variant, 1);
        h.Time.Advance(InventoryHarness.Ttl);
        await h.Inventory.ExpireDueAsync();

        var other = await h.ReserveOrFailAsync(variant, 1);
        await h.Inventory.CommitAsync(other);

        Assert.Equal(CommitResult.StockUnavailable, await h.Inventory.CommitAsync(late));
        Assert.Equal(ReservationStatus.Expired, (await h.GetReservationAsync(late)).Status);
        Assert.Equal(0, (await h.GetStockAsync(variant)).OnHand);
    }

    [Fact]
    public async Task Release_returns_stock_once_and_does_not_undo_a_commit()
    {
        await using var h = await InventoryHarness.CreateAsync(sql);
        var variant = (await h.SeedVariantsAsync(3))[0];
        var released = await h.ReserveOrFailAsync(variant, 1);
        var committed = await h.ReserveOrFailAsync(variant, 1);
        await h.Inventory.CommitAsync(committed);

        Assert.True(await h.Inventory.ReleaseAsync(released));
        Assert.False(await h.Inventory.ReleaseAsync(released));
        Assert.False(await h.Inventory.ReleaseAsync(committed));

        var stock = await h.GetStockAsync(variant);
        Assert.Equal((2, 0), (stock.OnHand, stock.Reserved));
    }

    [Fact]
    public async Task Stock_adjustment_cannot_drop_below_reserved_units()
    {
        await using var h = await InventoryHarness.CreateAsync(sql);
        var variant = (await h.SeedVariantsAsync(5))[0];
        await h.ReserveOrFailAsync(variant, 4);

        Assert.False(await h.Inventory.AdjustOnHandAsync(variant, -2));
        Assert.True(await h.Inventory.AdjustOnHandAsync(variant, 10));
        Assert.Equal(15, (await h.GetStockAsync(variant)).OnHand);
    }
}
