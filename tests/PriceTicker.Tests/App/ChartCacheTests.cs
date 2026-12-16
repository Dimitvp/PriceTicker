using Microsoft.Extensions.Time.Testing;
using PriceTicker.App.ViewModels;
using PriceTicker.Core.History;
using PriceTicker.Tests.TestDoubles;

namespace PriceTicker.Tests.App;

public sealed class ChartCacheTests
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(5);
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void ShortRange_IsAlwaysDueOnRefresh_EvenWhenStored()
    {
        var cache = new ChartCache(_clock, RefreshInterval);
        cache.Store(ChartRange.Day, Complete(ChartRange.Day));

        Assert.True(cache.IsDueOnRefresh(ChartRange.Day));
    }

    [Fact]
    public void LongRange_IsDueOnlyOnceAnHourOld()
    {
        var cache = new ChartCache(_clock, RefreshInterval);
        cache.Store(ChartRange.Year, Complete(ChartRange.Year));

        Assert.False(cache.IsDueOnRefresh(ChartRange.Year));

        _clock.Advance(ChartCache.LongRangeMaxAge);

        Assert.True(cache.IsDueOnRefresh(ChartRange.Year));
    }

    [Fact]
    public void ShortRange_IsReusedForOneRefreshInterval()
    {
        var cache = new ChartCache(_clock, RefreshInterval);
        cache.Store(ChartRange.Week, Complete(ChartRange.Week));

        Assert.True(cache.TryGetFresh(ChartRange.Week, out _));

        _clock.Advance(RefreshInterval);

        Assert.False(cache.TryGetFresh(ChartRange.Week, out _));
    }

    [Fact]
    public void IncompleteSet_IsNotKept_SoTheMissingChartIsRetried()
    {
        var cache = new ChartCache(_clock, RefreshInterval);
        cache.Store(ChartRange.Year, Complete(ChartRange.Year));

        cache.Store(ChartRange.Year, [new HistoryUnavailable(TestInstruments.Create("a"), "HTTP 500")]);

        Assert.False(cache.TryGetFresh(ChartRange.Year, out _));
        Assert.True(cache.IsDueOnRefresh(ChartRange.Year));
    }

    private static IReadOnlyList<HistoryResult> Complete(ChartRange range) =>
        FakeHistoryService.History(range, [TestInstruments.Create("a")], 1m, 2m);
}
