using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PriceTicker.App.Configuration;
using PriceTicker.App.Platform;
using PriceTicker.App.ViewModels;
using PriceTicker.Core.History;
using PriceTicker.Core.Holdings;
using PriceTicker.Core.Quotas;
using PriceTicker.Core.Quotes;

namespace PriceTicker.Tests.TestDoubles;

internal static class TestViewModels
{
    /// <summary>A gold bar panel with no bar configured: hidden, and never calls the dealers.</summary>
    public static GoldBarViewModel NoGoldBar() =>
        new(new FakeBullionService([]), Options.Create(new GoldBarOptions()));

    public static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(5);

    public static TickerViewModel Create(
        IQuoteService quotes,
        TimeProvider clock,
        IAutoStart? autoStart = null,
        IPriceHistoryService? history = null,
        GoldBarViewModel? goldBar = null,
        IList<GroupOptions>? groups = null,
        IExtendedHoursQuoteService? extendedHours = null,
        IDailyQuotaSource? quota = null,
        IPurchaseLedger? purchases = null,
        IDictionary<string, HoldingOptions>? holdings = null,
        IReadOnlyDictionary<string, string>? symbols = null,
        params string[] ids)
    {
        var options = new TickerOptions
        {
            RefreshInterval = RefreshInterval,
            Instruments = [.. ids.Select(id => new InstrumentOptions
            {
                Id = id,
                DisplayName = id,
                Symbol = symbols?.GetValueOrDefault(id) ?? id,
                Provider = "Fake",
            })],
            Groups = groups ?? [],
            Holdings = new Dictionary<string, HoldingOptions>(holdings ?? new Dictionary<string, HoldingOptions>(), StringComparer.OrdinalIgnoreCase),
        };

        return new TickerViewModel(
            quotes,
            history ?? FakeHistoryService.Returning(5m, 6m),
            extendedHours ?? FakeExtendedHoursService.TradingNothing(),
            quota ?? FakeQuotaSource.None(),
            goldBar ?? NoGoldBar(),
            Options.Create(options),
            clock,
            autoStart ?? new FakeAutoStart(),
            purchases ?? new FakePurchaseLedger(),
            NullLogger<TickerViewModel>.Instance);
    }
}
