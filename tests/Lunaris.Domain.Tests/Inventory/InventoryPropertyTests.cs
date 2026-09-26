using CsCheck;
using Lunaris.Domain.Inventory;

namespace Lunaris.Domain.Tests.Inventory;

/// <summary>
/// Model-based property test: random sequences of reserve/commit/release/expire/adjust are
/// applied to the real domain objects, and after every step the stock is checked against
/// the invariants and against a trivially correct model of what it should be.
/// </summary>
public sealed class InventoryPropertyTests
{
    private const int VariantCount = 3;
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);

    private enum OpKind { Reserve, Commit, Release, Expire, Adjust }

    private sealed record Op(OpKind Kind, int Target, int Amount, int Quantity);

    private static readonly Gen<Op> GenOp = Gen.Select(
        Gen.Enum<OpKind>(), Gen.Int[0, 1000], Gen.Int[-5, 10], Gen.Int[1, 4],
        (kind, target, amount, quantity) => new Op(kind, target, amount, quantity));

    private static readonly Gen<(int[] InitialStock, Op[] Ops)> GenScenario =
        Gen.Select(Gen.Int[0, 10].Array[VariantCount], GenOp.Array[1, 80]);

    [Fact]
    public void Stock_invariants_hold_for_any_sequence_of_operations() =>
        GenScenario.Sample(scenario =>
        {
            var ids = Enumerable.Range(0, VariantCount).Select(_ => Guid.NewGuid()).ToArray();
            var stock = ids.Select((id, i) => new StockItem(id, scenario.InitialStock[i])).ToDictionary(s => s.VariantId);
            var expectedOnHand = stock.ToDictionary(s => s.Key, s => s.Value.OnHand);
            var reservations = new List<Reservation>();
            var now = DateTimeOffset.UnixEpoch;

            foreach (var op in scenario.Ops)
            {
                now += TimeSpan.FromMinutes(1);
                var picked = reservations.Count > 0 ? reservations[op.Target % reservations.Count] : null;

                switch (op.Kind)
                {
                    case OpKind.Reserve:
                        var requests = BuildRequests(ids, op);
                        var availableBefore = stock.ToDictionary(s => s.Key, s => s.Value.Available);
                        var shouldFit = requests
                            .GroupBy(r => r.VariantId)
                            .All(g => g.Sum(r => r.Quantity) <= availableBefore[g.Key]);

                        var attempt = Reservation.TryCreate(requests, stock, now, Ttl);

                        Assert.Equal(shouldFit, attempt.Succeeded);
                        if (attempt.Succeeded)
                        {
                            reservations.Add(attempt.Reservation);
                        }
                        else
                        {
                            Assert.All(stock, s => Assert.Equal(availableBefore[s.Key], s.Value.Available));
                        }

                        break;

                    case OpKind.Commit when picked is not null:
                        var statusBefore = picked.Status;
                        var result = picked.Commit(stock, now);
                        if (result == CommitResult.Committed)
                        {
                            foreach (var line in picked.Lines)
                            {
                                expectedOnHand[line.VariantId] -= line.Quantity;
                            }
                        }
                        else
                        {
                            Assert.Equal(statusBefore, picked.Status);
                        }

                        Assert.Equal(statusBefore == ReservationStatus.Committed, result == CommitResult.AlreadyCommitted);
                        break;

                    case OpKind.Release when picked is not null:
                        Assert.Equal(picked.Status == ReservationStatus.Active, picked.Release(stock, now));
                        break;

                    case OpKind.Expire when picked is not null:
                        Assert.Equal(picked.IsDue(now), picked.Expire(stock, now));
                        break;

                    case OpKind.Adjust:
                        var item = stock[ids[op.Target % VariantCount]];
                        if (item.TryAdjustOnHand(op.Amount))
                        {
                            expectedOnHand[item.VariantId] += op.Amount;
                        }

                        break;
                }

                AssertInvariants(stock, expectedOnHand, reservations);
            }
        });

    private static ReservationRequest[] BuildRequests(Guid[] ids, Op op)
    {
        var first = new ReservationRequest(ids[op.Target % VariantCount], op.Quantity);
        return op.Target % 2 == 0
            ? [first]
            : [first, new ReservationRequest(ids[op.Target / VariantCount % VariantCount], Math.Abs(op.Amount) + 1)];
    }

    private static void AssertInvariants(
        Dictionary<Guid, StockItem> stock,
        Dictionary<Guid, int> expectedOnHand,
        List<Reservation> reservations)
    {
        foreach (var (variantId, item) in stock)
        {
            Assert.True(item.OnHand >= 0, "OnHand must never be negative");
            Assert.True(item.Reserved >= 0, "Reserved must never be negative");
            Assert.True(item.Reserved <= item.OnHand, "Cannot hold more units than exist (oversell)");

            // Conservation: units only leave OnHand through commits, and only enter/leave through adjustments.
            Assert.Equal(expectedOnHand[variantId], item.OnHand);

            // Reserved is exactly what the active reservations hold, no leaks.
            var heldByActive = reservations
                .Where(r => r.Status == ReservationStatus.Active)
                .SelectMany(r => r.Lines)
                .Where(l => l.VariantId == variantId)
                .Sum(l => l.Quantity);
            Assert.Equal(heldByActive, item.Reserved);
        }
    }
}
