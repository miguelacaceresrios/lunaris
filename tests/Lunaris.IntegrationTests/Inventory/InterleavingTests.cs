using System.Data.Common;
using Lunaris.Domain.Inventory;
using Lunaris.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Lunaris.IntegrationTests.Inventory;

// The load test only hits these orderings by luck. Here another operation is forced to
// commit exactly between reading the reservation and reading its stock.
[Collection(SqlServerTestGroup.Name)]
public sealed class InterleavingTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Commit_still_succeeds_when_the_reservation_expires_mid_read()
    {
        var gate = new BeforeStockRead();
        await using var h = await InventoryHarness.CreateAsync(sql, s => s.ConfigureDbContext<LunarisDbContext>(o => o.AddInterceptors(gate)));
        var variant = (await h.SeedVariantsAsync(5))[0];
        var reservationId = await h.ReserveOrFailAsync(variant, 2);
        h.Time.Advance(InventoryHarness.Ttl);

        gate.RunOnce(async () => Assert.Equal(1, await h.Inventory.ExpireDueAsync()));

        Assert.Equal(CommitResult.Committed, await h.Inventory.CommitAsync(reservationId));
        var stock = await h.GetStockAsync(variant);
        Assert.Equal((3, 0), (stock.OnHand, stock.Reserved));
    }

    [Fact]
    public async Task Expiry_skips_a_reservation_committed_mid_read()
    {
        var gate = new BeforeStockRead();
        await using var h = await InventoryHarness.CreateAsync(sql, s => s.ConfigureDbContext<LunarisDbContext>(o => o.AddInterceptors(gate)));
        var variant = (await h.SeedVariantsAsync(5))[0];
        var reservationId = await h.ReserveOrFailAsync(variant, 2);
        h.Time.Advance(InventoryHarness.Ttl);

        gate.RunOnce(async () => Assert.Equal(CommitResult.Committed, await h.Inventory.CommitAsync(reservationId)));

        Assert.Equal(0, await h.Inventory.ExpireDueAsync());
        var stock = await h.GetStockAsync(variant);
        Assert.Equal((3, 0), (stock.OnHand, stock.Reserved));
        Assert.Equal(ReservationStatus.Committed, (await h.GetReservationAsync(reservationId)).Status);
    }

    private sealed class BeforeStockRead : DbCommandInterceptor
    {
        private Func<Task>? _pending;

        public void RunOnce(Func<Task> action) => _pending = action;

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("FROM [StockItems]", StringComparison.Ordinal)
                && Interlocked.Exchange(ref _pending, null) is { } action)
            {
                await action();
            }

            return result;
        }
    }
}
