using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PriceTicker.App.Configuration;
using PriceTicker.App.Platform;
using PriceTicker.Core.History;
using PriceTicker.Core.Holdings;
using PriceTicker.Core.Instruments;
using PriceTicker.Core.Quotas;
using PriceTicker.Core.Quotes;

namespace PriceTicker.App.ViewModels;

/// <summary>State and behaviour of the ticker window.</summary>
public sealed partial class TickerViewModel : ObservableObject, IDisposable
{
    private readonly IQuoteService _quoteService;
    private readonly IPriceHistoryService _historyService;
    private readonly IExtendedHoursQuoteService _extendedHoursService;
    private readonly IDailyQuotaSource _quotaSource;
    private readonly IAutoStart _autoStart;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<TickerViewModel> _logger;
    private readonly TimeSpan _refreshInterval;
    private readonly IReadOnlyList<Instrument> _instruments;
    private readonly Dictionary<string, QuoteItemViewModel> _itemsById;
    private readonly MarketRows _marketRows;
    private readonly Dictionary<string, Holding> _openingHoldings;
    private readonly IPurchaseLedger _purchaseLedger;
    private bool _isRevertingStartsWithWindows;
    private CancellationTokenSource? _rangeChange;
    private readonly ChartCache _chartCache;
    private bool _isDisposed;

    /// <summary>Showing the window again refreshes it when the last prices are older than this.</summary>
    internal static readonly TimeSpan RefreshOnShowAfter = TimeSpan.FromMinutes(1);

    public TickerViewModel(
        IQuoteService quoteService,
        IPriceHistoryService historyService,
        IExtendedHoursQuoteService extendedHoursService,
        IDailyQuotaSource quotaSource,
        GoldBarViewModel goldBar,
        IOptions<TickerOptions> options,
        TimeProvider timeProvider,
        IAutoStart autoStart,
        IPurchaseLedger purchaseLedger,
        ILogger<TickerViewModel> logger)
    {
        ArgumentNullException.ThrowIfNull(quoteService);
        ArgumentNullException.ThrowIfNull(historyService);
        ArgumentNullException.ThrowIfNull(extendedHoursService);
        ArgumentNullException.ThrowIfNull(quotaSource);
        ArgumentNullException.ThrowIfNull(goldBar);
        ArgumentNullException.ThrowIfNull(autoStart);
        ArgumentNullException.ThrowIfNull(purchaseLedger);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        _quoteService = quoteService;
        _historyService = historyService;
        _extendedHoursService = extendedHoursService;
        _quotaSource = quotaSource;
        GoldBar = goldBar;
        _timeProvider = timeProvider;
        _autoStart = autoStart;
        _purchaseLedger = purchaseLedger;
        _logger = logger;

        // Field, not property: reading the current state must not write it back.
        _startsWithWindows = autoStart.IsEnabled;

        var settings = options.Value;
        _refreshInterval = settings.RefreshInterval;
        _instruments = [.. settings.Instruments.Select(instrument => instrument.ToInstrument())];

        _openingHoldings = settings.Holdings.ToDictionary(
            holding => holding.Key, holding => holding.Value.ToHolding(), StringComparer.OrdinalIgnoreCase);
        Items = [.. _instruments.Select(instrument =>
            new QuoteItemViewModel(instrument, HoldingFor(instrument.Id), timeProvider))];
        _itemsById = Items.ToDictionary(item => item.InstrumentId, StringComparer.OrdinalIgnoreCase);
        _marketRows = new MarketRows(Items);
        _chartCache = new ChartCache(timeProvider, _refreshInterval);
        purchaseLedger.Changed += OnPurchasesChanged;
        Groups = BuildGroups(settings.Groups, Items);
    }

    public IReadOnlyList<QuoteItemViewModel> Items { get; }

    /// <summary>At least one row has a position, so the Invested / Value / Gain headings are shown.</summary>
    public bool ShowsPositions => Items.Any(item => item.HasPosition);

    /// <summary>The rows as shown: the configured groups in order, then any ungrouped rows.</summary>
    public IReadOnlyList<QuoteGroupViewModel> Groups { get; }

    /// <summary>The physical gold bar panel (hidden when no bar is configured).</summary>
    public GoldBarViewModel GoldBar { get; }

    /// <summary>The footer counter of the daily request allowance.</summary>
    public QuotaViewModel Quota { get; } = new();

    public static IReadOnlyList<ChartRangeOption> Ranges { get; } =
    [
        new(ChartRange.Day, "1D"),
        new(ChartRange.Week, "1W"),
        new(ChartRange.ThreeMonths, "3M"),
        new(ChartRange.SixMonths, "6M"),
        new(ChartRange.Year, "1Y"),
    ];

    /// <summary>The range every chart shows; changing it reloads the charts at once.</summary>
    [ObservableProperty]
    private ChartRangeOption _selectedRange = Ranges[0];

    /// <summary>When at least one price last arrived. Unchanged by refreshes that got nothing.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LastUpdatedText))]
    private DateTimeOffset? _lastUpdated;

    /// <summary>The time of the oldest price on screen: how far behind the widget can be.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LastUpdatedText))]
    private DateTimeOffset? _oldestPriceAsOf;

    /// <summary>A refresh is running; the refresh button is dimmed meanwhile.</summary>
    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private bool _isAlwaysOnTop = true;

    /// <summary>Bound to the "Start with Windows" menu item; changing it updates the system.</summary>
    [ObservableProperty]
    private bool _startsWithWindows;

    public bool IsAutoStartSupported => _autoStart.IsSupported;

    /// <summary>"Checked 09:48 · oldest price Wed 17:35": when prices were fetched, and how old the oldest is.</summary>
    public string LastUpdatedText => LastUpdated is { } updated
        ? OldestPriceAsOf is { } oldest
            ? $"Checked {updated.ToString("HH:mm", CultureInfo.CurrentCulture)} · oldest price {Formats.ClockTime(oldest, updated)}"
            : $"Checked {updated.ToString("HH:mm", CultureInfo.CurrentCulture)}"
        : "Loading…";

    /// <summary>
    /// Refreshes immediately, then on every tick of the configured interval until cancelled.
    /// A failed round is logged and shown, and never stops later rounds.
    /// Call it from the UI thread so updates resume there.
    /// </summary>
    public async Task RunAutoRefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            await RefreshSafelyAsync(cancellationToken);

            using var timer = new PeriodicTimer(_refreshInterval, _timeProvider);
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await RefreshSafelyAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    /// <summary>The refresh button, the tray and the context menu: refresh now, whatever the timer says.</summary>
    [RelayCommand]
    private Task RefreshNowAsync(CancellationToken cancellationToken) => RefreshSafelyAsync(cancellationToken);

    /// <summary>
    /// Called when the window is shown again (from the tray, or by launching the exe while it runs):
    /// refreshes at once unless the prices are less than <see cref="RefreshOnShowAfter"/> old.
    /// </summary>
    public Task RefreshOnShowAsync(CancellationToken cancellationToken) =>
        LastUpdated is { } updated && _timeProvider.GetLocalNow() - updated < RefreshOnShowAfter
            ? Task.CompletedTask
            : RefreshSafelyAsync(cancellationToken);

    /// <summary>
    /// Fetches all prices and, when due, the charts for the selected range, in parallel. Each market
    /// is fetched once, however many rows show it. Only a failure of the prices themselves fails the
    /// refresh: the Tradegate line, the charts, the quota and the gold bar each fail on their own.
    /// A call made while another is running is ignored.
    /// </summary>
    internal async Task RefreshAsync(CancellationToken cancellationToken)
    {
        if (IsRefreshing)
        {
            return;
        }

        IsRefreshing = true;
        try
        {
            var range = SelectedRange.Range;
            var instruments = _marketRows.Instruments;
            var quotesTask = _quoteService.GetQuotesAsync(instruments, cancellationToken);

            // Tradegate only matters while the home exchange is shut; rows not yet priced are included.
            var extendedHoursTask = FetchOptionalAsync(
                "Tradegate quotes",
                () => _extendedHoursService.GetQuotesAsync(
                    _marketRows.InstrumentsWhere(row => row is { HasIsin: true, IsMarketOpen: false }),
                    cancellationToken),
                cancellationToken);
            var historyTask = _chartCache.IsDueOnRefresh(range)
                ? FetchOptionalAsync("Charts", () => _historyService.GetHistoryAsync(instruments, range, cancellationToken), cancellationToken)
                : null;

            // Dealer pages are slower than the price APIs: started now, awaited last, so they never hold back prices.
            var goldBarTask = RunOptionalAsync("Gold bar", () => GoldBar.RefreshAsync(cancellationToken), cancellationToken);

            var quotes = await quotesTask;
            ApplyToRows(quotes, (row, result) => row.Apply(result));

            // After the home prices, which the extended-hours change is measured against.
            if (await extendedHoursTask is { } extendedHours)
            {
                ApplyToRows(extendedHours, (row, result) => row.ApplyExtendedHours(result));
            }

            if (historyTask is not null && await historyTask is { } history)
            {
                ApplyHistory(history, range);
            }

            if (quotes.Any(result => result is QuoteAvailable))
            {
                OldestPriceAsOf = Items.Select(item => item.QuoteAsOf).Where(asOf => asOf is not null).Min();
                LastUpdated = _timeProvider.GetLocalNow();
            }

            // Last, so the count includes the credits this refresh has just spent.
            await RunOptionalAsync(
                "Quota",
                async () => Quota.Show(await _quotaSource.GetDailyQuotaAsync(cancellationToken), _timeProvider.GetUtcNow()),
                cancellationToken);

            await goldBarTask;
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    // A step besides the prices: a failure is logged and leaves that part as it was, never the prices.
    private async Task RunOptionalAsync(string step, Func<Task> run, CancellationToken cancellationToken)
    {
        try
        {
            await run();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            LogStepFailed(ex, step);
        }
    }

    // As above, for a step whose result is applied later; null when it failed.
    private async Task<T?> FetchOptionalAsync<T>(string step, Func<Task<T>> run, CancellationToken cancellationToken)
        where T : class
    {
        T? result = null;
        await RunOptionalAsync(step, async () => result = await run(), cancellationToken);
        return result;
    }

    private void ApplyToRows<TResult>(IEnumerable<TResult> results, Action<QuoteItemViewModel, TResult> apply)
        where TResult : InstrumentResult
    {
        foreach (var result in results)
        {
            foreach (var row in _marketRows.RowsFor(result))
            {
                apply(row, result);
            }
        }
    }

    /// <summary>Loads the charts for <paramref name="range"/> only; prices are left as they are.</summary>
    internal async Task LoadHistoryAsync(ChartRange range, CancellationToken cancellationToken)
    {
        var results = await _historyService.GetHistoryAsync(_marketRows.Instruments, range, cancellationToken);
        ApplyHistory(results, range);
    }

    partial void OnSelectedRangeChanged(ChartRangeOption value)
    {
        if (_isDisposed)
        {
            return;
        }

        if (_chartCache.TryGetFresh(value.Range, out var cached))
        {
            ApplyHistory(cached, value.Range);
            return;
        }

        _ = LoadHistorySafelyAsync(value.Range);
    }

    // A range clicked while an older one is still loading supersedes it.
    private async Task LoadHistorySafelyAsync(ChartRange range)
    {
        _rangeChange?.Cancel();
        var rangeChange = _rangeChange = new CancellationTokenSource();

        try
        {
            await LoadHistoryAsync(range, rangeChange.Token);
        }
        catch (OperationCanceledException) when (rangeChange.IsCancellationRequested)
        {
            // Superseded by a newer range.
        }
        catch (Exception ex)
        {
            LogHistoryFailed(ex);
        }
        finally
        {
            // Each load owns its source. Clear the field only if no newer load replaced it.
            if (ReferenceEquals(_rangeChange, rangeChange))
            {
                _rangeChange = null;
            }

            rangeChange.Dispose();
        }
    }

    private void ApplyHistory(IReadOnlyList<HistoryResult> results, ChartRange range)
    {
        // Results can arrive after the user picked another range; those are stale.
        if (range != SelectedRange.Range)
        {
            return;
        }

        ApplyToRows(results, (row, result) => row.ApplyHistory(result));
        _chartCache.Store(range, results);
    }

    /// <summary>Cancels a chart load still in flight; the container calls this on exit.</summary>
    public void Dispose()
    {
        _purchaseLedger.Changed -= OnPurchasesChanged;
        _isDisposed = true;
        _rangeChange?.Cancel();
        _rangeChange?.Dispose();
        _rangeChange = null;
    }

    // Tray menu items do not write their check state back, so they flip the setting through commands.
    [RelayCommand]
    private void ToggleAlwaysOnTop() => IsAlwaysOnTop = !IsAlwaysOnTop;

    [RelayCommand]
    private void ToggleStartsWithWindows() => StartsWithWindows = !StartsWithWindows;

    partial void OnStartsWithWindowsChanged(bool value)
    {
        if (_isRevertingStartsWithWindows)
        {
            return;
        }

        // Always applied, even when it looks like a no-op: unticking also clears an entry
        // left behind by an older copy of the exe.
        if (_autoStart.TrySetEnabled(value))
        {
            return;
        }

        // The system refused: show the real state rather than a checkbox that lies.
        _isRevertingStartsWithWindows = true;
        try
        {
            StartsWithWindows = _autoStart.IsEnabled;
        }
        finally
        {
            _isRevertingStartsWithWindows = false;
        }
    }

    /// <summary>The purchases window for a row: its recorded purchases and a form for a new one.</summary>
    public PurchasesViewModel CreatePurchases(QuoteItemViewModel item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var opening = _openingHoldings.GetValueOrDefault(item.InstrumentId)?.Position;
        return new PurchasesViewModel(item.InstrumentId, item.DisplayName, opening, _purchaseLedger, _timeProvider);
    }

    // The configured holding (purchase price, alerts, opening position) plus the purchases recorded in the app.
    private Holding? HoldingFor(string instrumentId)
    {
        var opening = _openingHoldings.GetValueOrDefault(instrumentId);
        var position = Position.From(opening?.Position, _purchaseLedger.PurchasesOf(instrumentId));
        return opening is null && position is null
            ? null
            : new Holding(opening?.PurchasePrice, opening?.Alerts ?? PriceAlerts.None, position);
    }

    private void OnPurchasesChanged(object? sender, string instrumentId)
    {
        if (_itemsById.TryGetValue(instrumentId, out var item))
        {
            item.UpdateHolding(HoldingFor(item.InstrumentId));
            OnPropertyChanged(nameof(ShowsPositions));
        }
    }

    private static List<QuoteGroupViewModel> BuildGroups(IEnumerable<GroupOptions> groups, IReadOnlyList<QuoteItemViewModel> items)
    {
        // Case-insensitive like the rest of the configuration; the validator has already rejected unknown Ids.
        var byId = items.ToDictionary(item => item.InstrumentId, StringComparer.OrdinalIgnoreCase);

        List<QuoteGroupViewModel> result = [.. groups.Select(group =>
            new QuoteGroupViewModel(group.Title, group.Note, [.. group.Instruments.Select(id => byId[id])]))];

        var grouped = result.SelectMany(group => group.Items).ToHashSet();
        var rest = items.Where(item => !grouped.Contains(item)).ToList();
        if (rest.Count > 0)
        {
            result.Add(new QuoteGroupViewModel(title: null, note: null, rest));
        }

        return result;
    }

    private async Task RefreshSafelyAsync(CancellationToken cancellationToken)
    {
        try
        {
            await RefreshAsync(cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Without this, one unexpected error would end the loop and freeze the widget silently.
            LogRefreshFailed(ex);
            foreach (var item in Items)
            {
                item.MarkUnavailable("Refresh failed.");
            }
        }
    }


    [LoggerMessage(Level = LogLevel.Error, Message = "Price refresh failed.")]
    private partial void LogRefreshFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Step} failed during a refresh; prices were still updated.")]
    private partial void LogStepFailed(Exception exception, string step);

    [LoggerMessage(Level = LogLevel.Error, Message = "Loading charts failed.")]
    private partial void LogHistoryFailed(Exception exception);
}
