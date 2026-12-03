namespace PriceTicker.Core.Holdings;

/// <summary>
/// One buy, as the broker shows it: the day, the units bought, the money they cost and the
/// commission on top (zero where the broker charges none, as with Revolut's free trades).
/// </summary>
public sealed record Purchase
{
    public Purchase(DateOnly date, decimal quantity, decimal amount, decimal fees = 0m)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        ArgumentOutOfRangeException.ThrowIfNegative(fees);

        Date = date;
        Quantity = quantity;
        Amount = amount;
        Fees = fees;
    }

    public DateOnly Date { get; }

    public decimal Quantity { get; }

    /// <summary>Units × price, without the commission.</summary>
    public decimal Amount { get; }

    public decimal Fees { get; }

    /// <summary>The price paid per unit.</summary>
    public decimal Price => Amount / Quantity;
}
