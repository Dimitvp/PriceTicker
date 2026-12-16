using PriceTicker.Core.History;

namespace PriceTicker.App.ViewModels;

/// <summary>
/// The charts loaded per range, and when each is due again. Short ranges (1D, 1W) are re-fetched
/// on every refresh; long ones move slowly and are re-fetched at most once per
/// <see cref="LongRangeMaxAge"/>, which keeps Twelve Data's free plan (800 credits a day) within limits.
/// Switching back to a range seen recently costs no request: the free plan allows only 8 a minute.
/// </summary>
internal sealed class ChartCache
{
    internal static readonly TimeSpan LongRangeMaxAge = TimeSpan.FromHours(1);

    private readonly Dictionary<ChartRange, Entry> _entries = [];
    private readonly TimeProvider _clock;
    private readonly TimeSpan _shortRangeMaxAge;

    /// <param name="shortRangeMaxAge">How long 1D and 1W charts are reused when switching ranges: the refresh interval.</param>
    public ChartCache(TimeProvider clock, TimeSpan shortRangeMaxAge)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
        _shortRangeMaxAge = shortRangeMaxAge;
    }

    /// <summary>A refresh should fetch the charts for <paramref name="range"/>.</summary>
    public bool IsDueOnRefresh(ChartRange range) =>
        IsShortRange(range) || !TryGetUnexpired(range, LongRangeMaxAge, out _);

    /// <summary>The charts for <paramref name="range"/>, when they are recent enough to show without a request.</summary>
    public bool TryGetFresh(ChartRange range, out IReadOnlyList<HistoryResult> results) =>
        TryGetUnexpired(range, IsShortRange(range) ? _shortRangeMaxAge : LongRangeMaxAge, out results);

    /// <summary>Keeps a complete set for reuse; an incomplete one is dropped so the missing chart is retried.</summary>
    public void Store(ChartRange range, IReadOnlyList<HistoryResult> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        if (results.All(result => result is HistoryAvailable))
        {
            _entries[range] = new Entry(results, _clock.GetUtcNow());
        }
        else
        {
            _entries.Remove(range);
        }
    }

    private bool TryGetUnexpired(ChartRange range, TimeSpan maxAge, out IReadOnlyList<HistoryResult> results)
    {
        if (_entries.TryGetValue(range, out var entry) && _clock.GetUtcNow() - entry.LoadedAt < maxAge)
        {
            results = entry.Results;
            return true;
        }

        results = [];
        return false;
    }

    private static bool IsShortRange(ChartRange range) => range is ChartRange.Day or ChartRange.Week;

    private sealed record Entry(IReadOnlyList<HistoryResult> Results, DateTimeOffset LoadedAt);
}
