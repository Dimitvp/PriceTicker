using Microsoft.Extensions.Time.Testing;
using PriceTicker.Core.History;
using PriceTicker.Core.Instruments;
using PriceTicker.Tests.TestDoubles;

namespace PriceTicker.Tests.App;

public sealed class RefreshPipelineTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Refresh_RowsOfTheSameMarket_AreFetchedOnce_AndAllShowThePrice()
    {
        IReadOnlyList<Instrument>? requested = null;
        var quotes = new FakeQuoteService((_, instruments) =>
        {
            requested = instruments;
            return Task.FromResult(FakeQuoteService.PriceAll(instruments, 42m));
        });
        var viewModel = TestViewModels.Create(
            quotes,
            new FakeTimeProvider(Now),
            symbols: new Dictionary<string, string> { ["mine"] = "SXR8.DE", ["second"] = "sxr8.de" },
            ids: ["mine", "second", "other"]);

        await viewModel.RefreshAsync(CancellationToken.None);

        Assert.NotNull(requested);
        Assert.Equal(["mine", "other"], requested.Select(instrument => instrument.Id));
        Assert.All(viewModel.Items, item => Assert.NotEqual("—", item.PriceText));
        Assert.Equal(viewModel.Items[0].PriceText, viewModel.Items[1].PriceText);
    }

    [Fact]
    public async Task Refresh_RowsOfTheSameMarket_AllGetTheChart()
    {
        IReadOnlyList<Instrument>? requested = null;
        var history = new FakeHistoryService((range, instruments) =>
        {
            requested = instruments;
            return FakeHistoryService.Returning(5m, 6m).GetHistoryAsync(instruments, range, CancellationToken.None);
        });
        var viewModel = TestViewModels.Create(
            FakeQuoteService.PricingEverythingAt(1m),
            new FakeTimeProvider(Now),
            history: history,
            symbols: new Dictionary<string, string> { ["mine"] = "X", ["second"] = "X" },
            ids: ["mine", "second"]);

        await viewModel.RefreshAsync(CancellationToken.None);

        Assert.NotNull(requested);
        Assert.Single(requested);
        Assert.All(viewModel.Items, item => Assert.NotEmpty(item.ChartValues));
    }

    [Fact]
    public async Task Refresh_WhenTheQuotaFails_StillShowsThePrices()
    {
        var viewModel = TestViewModels.Create(
            FakeQuoteService.PricingEverythingAt(7m),
            new FakeTimeProvider(Now),
            quota: FakeQuotaSource.Throwing(new InvalidOperationException("boom")),
            ids: "a");

        await viewModel.RefreshAsync(CancellationToken.None);

        var item = Assert.Single(viewModel.Items);
        Assert.False(item.IsStale);
        Assert.NotEqual("Refresh failed.", item.Detail);
        Assert.NotNull(viewModel.LastUpdated);
        Assert.False(viewModel.Quota.IsVisible);
    }

    [Fact]
    public async Task Refresh_WhenTheChartsFail_StillShowsThePrices()
    {
        var history = new FakeHistoryService((_, _) => Task.FromException<IReadOnlyList<HistoryResult>>(new InvalidOperationException("boom")));
        var viewModel = TestViewModels.Create(
            FakeQuoteService.PricingEverythingAt(7m),
            new FakeTimeProvider(Now),
            history: history,
            ids: "a");

        await viewModel.RefreshAsync(CancellationToken.None);

        Assert.NotNull(viewModel.LastUpdated);
        Assert.False(Assert.Single(viewModel.Items).IsStale);
    }
}
