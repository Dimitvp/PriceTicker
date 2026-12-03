namespace PriceTicker.Core.Holdings;

/// <summary>
/// How much of an instrument is held, the money that bought it and the commissions paid on top.
/// Suits positions built up by regular purchases, where no single purchase price is meaningful.
/// </summary>
public sealed record Position
{
    public Position(decimal quantity, decimal invested, DateOnly? firstPurchase = null, decimal fees = 0m)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(invested);
        ArgumentOutOfRangeException.ThrowIfNegative(fees);

        Quantity = quantity;
        Invested = invested;
        FirstPurchase = firstPurchase;
        Fees = fees;
    }

    public decimal Quantity { get; }

    /// <summary>Money that bought the units, without commissions.</summary>
    public decimal Invested { get; }

    /// <summary>Commissions paid on the purchases.</summary>
    public decimal Fees { get; }

    /// <summary>Everything that left the account for this position: <see cref="Invested"/> plus <see cref="Fees"/> (IBKR: Cost Basis).</summary>
    public decimal TotalCost => Invested + Fees;

    /// <summary>Date of the first purchase, when known: how long the position has been held.</summary>
    public DateOnly? FirstPurchase { get; }

    /// <summary>
    /// The position built from an opening balance (from the configuration, may be none) and the
    /// purchases recorded since; null when there is neither.
    /// </summary>
    public static Position? From(Position? opening, IEnumerable<Purchase> purchases)
    {
        ArgumentNullException.ThrowIfNull(purchases);
        return purchases.Aggregate(opening, (position, purchase) => position is null
            ? new Position(purchase.Quantity, purchase.Amount, purchase.Date, purchase.Fees)
            : position.Add(purchase));
    }

    /// <summary>This position after one more purchase.</summary>
    public Position Add(Purchase purchase)
    {
        ArgumentNullException.ThrowIfNull(purchase);
        // An opening balance without a date stays without one: the purchase is not the first one.
        DateOnly? first = FirstPurchase is { } known ? (known <= purchase.Date ? known : purchase.Date) : null;
        return new Position(Quantity + purchase.Quantity, Invested + purchase.Amount, first, Fees + purchase.Fees);
    }

    /// <summary>Time held up to <paramref name="today"/>; null without <see cref="FirstPurchase"/>.</summary>
    public HoldingPeriod? HeldFor(DateOnly today) =>
        FirstPurchase is { } first ? HoldingPeriod.Between(first, today) : null;

    /// <summary>What selling everything at <paramref name="price"/> would bring, before the sale's own costs.</summary>
    public decimal ValueAt(decimal price) => Quantity * price;

    /// <summary>Gain or loss of the whole position against everything paid for it (<see cref="TotalCost"/>), in percent.</summary>
    public decimal GainPercent(decimal price) => (ValueAt(price) - TotalCost) / TotalCost * 100m;
}
