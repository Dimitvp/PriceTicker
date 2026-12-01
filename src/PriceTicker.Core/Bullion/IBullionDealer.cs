namespace PriceTicker.Core.Bullion;

/// <summary>A dealer whose current buy and buyback prices for one product can be read.</summary>
/// <remarks>Reports problems as <see cref="BullionQuoteUnavailable"/>; throws only on cancellation.</remarks>
public interface IBullionDealer
{
    string Name { get; }

    Task<BullionQuoteResult> GetQuoteAsync(CancellationToken cancellationToken);
}

/// <summary>Reads every dealer's prices in parallel, in a stable order.</summary>
public interface IBullionService
{
    Task<IReadOnlyList<BullionQuoteResult>> GetQuotesAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Reads buy and buyback prices from any product page of a supported dealer (a bar, a coin, silver),
/// not only the bar the dealers above were set up for.
/// </summary>
public interface IProductPageQuotes
{
    /// <summary>The dealer the page belongs to, or null when no reader knows its site.</summary>
    string? DealerOf(Uri productPage);

    /// <summary>Reports problems as <see cref="BullionQuoteUnavailable"/>; throws only on cancellation.</summary>
    Task<BullionQuoteResult> GetQuoteAsync(Uri productPage, CancellationToken cancellationToken);
}
