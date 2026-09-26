using Lunaris.Domain.Inventory;

namespace Lunaris.Domain.Tests.Inventory;

public sealed class ReservationTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(15);

    [Fact]
    public void Reservation_is_all_or_nothing_across_lines()
    {
        var a = new StockItem(Guid.NewGuid(), onHand: 5);
        var b = new StockItem(Guid.NewGuid(), onHand: 1);
        var stock = Index(a, b);

        var attempt = Reservation.TryCreate([new(a.VariantId, 2), new(b.VariantId, 2)], stock, Now, Ttl);

        Assert.False(attempt.Succeeded);
        Assert.Equal(new StockShortage(b.VariantId, Requested: 2, Available: 1), Assert.Single(attempt.Shortages));
        Assert.Equal(0, a.Reserved);
        Assert.Equal(0, b.Reserved);
    }

    [Fact]
    public void Repeated_variant_lines_are_merged_before_checking_stock()
    {
        var a = new StockItem(Guid.NewGuid(), onHand: 3);

        var attempt = Reservation.TryCreate([new(a.VariantId, 2), new(a.VariantId, 2)], Index(a), Now, Ttl);

        Assert.False(attempt.Succeeded);
        Assert.Equal(4, Assert.Single(attempt.Shortages).Requested);
    }

    [Fact]
    public void Unknown_variant_counts_as_out_of_stock()
    {
        var attempt = Reservation.TryCreate([new(Guid.NewGuid(), 1)], Index(), Now, Ttl);

        Assert.False(attempt.Succeeded);
        Assert.Equal(0, Assert.Single(attempt.Shortages).Available);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Non_positive_quantities_are_rejected(int quantity)
    {
        var a = new StockItem(Guid.NewGuid(), onHand: 3);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Reservation.TryCreate([new(a.VariantId, quantity)], Index(a), Now, Ttl));
    }

    [Fact]
    public void Commit_is_idempotent()
    {
        var a = new StockItem(Guid.NewGuid(), onHand: 3);
        var stock = Index(a);
        var reservation = Reserve(stock, a.VariantId, 2);

        Assert.Equal(CommitResult.Committed, reservation.Commit(stock, Now));
        Assert.Equal(CommitResult.AlreadyCommitted, reservation.Commit(stock, Now));
        Assert.Equal(1, a.OnHand);
        Assert.Equal(0, a.Reserved);
    }

    [Fact]
    public void Expiry_only_happens_after_ttl()
    {
        var a = new StockItem(Guid.NewGuid(), onHand: 3);
        var stock = Index(a);
        var reservation = Reserve(stock, a.VariantId, 2);

        Assert.False(reservation.Expire(stock, Now + Ttl - TimeSpan.FromSeconds(1)));
        Assert.True(reservation.Expire(stock, Now + Ttl));
        Assert.Equal(ReservationStatus.Expired, reservation.Status);
        Assert.Equal(3, a.Available);
    }

    [Fact]
    public void Late_commit_after_expiry_succeeds_if_stock_is_still_there()
    {
        var a = new StockItem(Guid.NewGuid(), onHand: 3);
        var stock = Index(a);
        var reservation = Reserve(stock, a.VariantId, 2);
        reservation.Expire(stock, Now + Ttl);

        Assert.Equal(CommitResult.Committed, reservation.Commit(stock, Now + Ttl));
        Assert.Equal(1, a.OnHand);
    }

    [Fact]
    public void Late_commit_after_expiry_fails_if_stock_was_sold_meanwhile()
    {
        var a = new StockItem(Guid.NewGuid(), onHand: 2);
        var stock = Index(a);
        var late = Reserve(stock, a.VariantId, 2);
        late.Expire(stock, Now + Ttl);
        Reserve(stock, a.VariantId, 2).Commit(stock, Now + Ttl);

        Assert.Equal(CommitResult.StockUnavailable, late.Commit(stock, Now + Ttl));
        Assert.Equal(ReservationStatus.Expired, late.Status);
        Assert.Equal(0, a.OnHand);
    }

    [Fact]
    public void Adjustment_cannot_leave_reserved_units_uncovered()
    {
        var a = new StockItem(Guid.NewGuid(), onHand: 5);
        Reserve(Index(a), a.VariantId, 4);

        Assert.False(a.TryAdjustOnHand(-2));
        Assert.True(a.TryAdjustOnHand(-1));
        Assert.Equal(4, a.OnHand);
    }

    private static Dictionary<Guid, StockItem> Index(params StockItem[] items) => items.ToDictionary(i => i.VariantId);

    private static Reservation Reserve(Dictionary<Guid, StockItem> stock, Guid variantId, int quantity)
    {
        var attempt = Reservation.TryCreate([new(variantId, quantity)], stock, Now, Ttl);
        Assert.True(attempt.Succeeded);
        return attempt.Reservation;
    }
}
