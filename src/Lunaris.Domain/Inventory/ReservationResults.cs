using System.Diagnostics.CodeAnalysis;

namespace Lunaris.Domain.Inventory;

public readonly record struct ReservationRequest(Guid VariantId, int Quantity);

public sealed record StockShortage(Guid VariantId, int Requested, int Available);

public sealed class ReservationAttempt
{
    private ReservationAttempt(Reservation? reservation, IReadOnlyList<StockShortage> shortages)
    {
        Reservation = reservation;
        Shortages = shortages;
    }

    public Reservation? Reservation { get; }

    public IReadOnlyList<StockShortage> Shortages { get; }

    [MemberNotNullWhen(true, nameof(Reservation))]
    public bool Succeeded => Reservation is not null;

    internal static ReservationAttempt Success(Reservation reservation) => new(reservation, []);

    internal static ReservationAttempt Failure(IReadOnlyList<StockShortage> shortages) => new(null, shortages);
}

public enum CommitResult
{
    Committed,

    /// <summary>Idempotent replay: the reservation had already been committed.</summary>
    AlreadyCommitted,

    /// <summary>The reservation had expired or been released and the stock was sold meanwhile.</summary>
    StockUnavailable,
}
