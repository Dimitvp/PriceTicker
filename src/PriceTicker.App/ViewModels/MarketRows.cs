using PriceTicker.Core.Instruments;

namespace PriceTicker.App.ViewModels;

/// <summary>
/// Maps the rows on screen to the markets behind them. Several rows can show one market (the same
/// ETF held in two accounts): that market is fetched once and its result shown on every such row.
/// </summary>
internal sealed class MarketRows
{
    private readonly Dictionary<MarketKey, QuoteItemViewModel[]> _rowsByMarket;

    public MarketRows(IReadOnlyList<QuoteItemViewModel> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var byMarket = rows.GroupBy(row => row.Instrument.Market).ToList();
        _rowsByMarket = byMarket.ToDictionary(group => group.Key, group => group.ToArray());

        // The first row of each market stands for it in requests; configured order is kept.
        Instruments = [.. byMarket.Select(group => group.First().Instrument)];
    }

    /// <summary>One instrument per distinct market, in the order the rows are configured.</summary>
    public IReadOnlyList<Instrument> Instruments { get; }

    /// <summary>
    /// Instruments whose rows match <paramref name="predicate"/>. Rows of one market share their
    /// state, so the first row decides.
    /// </summary>
    public IReadOnlyList<Instrument> InstrumentsWhere(Func<QuoteItemViewModel, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return [.. Instruments.Where(instrument => predicate(_rowsByMarket[instrument.Market][0]))];
    }

    /// <summary>Every row that shows the market <paramref name="result"/> is for; none if it is unknown.</summary>
    public IReadOnlyList<QuoteItemViewModel> RowsFor(InstrumentResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return _rowsByMarket.GetValueOrDefault(result.Instrument.Market) ?? [];
    }
}
