using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using PriceTicker.Core.Holdings;

namespace PriceTicker.Infrastructure.Holdings;

/// <summary>
/// Keeps the purchases in one JSON file, rewritten whole on every change. Writes go to a temporary
/// file first and replace the old one in a single step, so a crash mid-write cannot leave half a file.
/// A file that cannot be read is set aside, not overwritten, so no purchase is lost to a bad edit.
/// </summary>
public sealed partial class JsonPurchaseLedger : IPurchaseLedger
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    private readonly string _path;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<JsonPurchaseLedger> _logger;
    private readonly Lock _gate = new();
    private Dictionary<string, List<Purchase>>? _purchases;

    public JsonPurchaseLedger(string path, TimeProvider timeProvider, ILogger<JsonPurchaseLedger> logger)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        _path = path;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public event EventHandler<string>? Changed;

    public IReadOnlyList<Purchase> PurchasesOf(string instrumentId)
    {
        lock (_gate)
        {
            return Purchases().TryGetValue(instrumentId, out var purchases) ? [.. purchases] : [];
        }
    }

    public void Add(string instrumentId, Purchase purchase)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instrumentId);
        ArgumentNullException.ThrowIfNull(purchase);

        lock (_gate)
        {
            // Change a copy and keep it only once it is on disk, so a failed write changes nothing.
            var purchases = Copy(Purchases());
            if (!purchases.TryGetValue(instrumentId, out var list))
            {
                list = [];
                purchases[instrumentId] = list;
            }

            list.Add(purchase);
            list.Sort((left, right) => left.Date.CompareTo(right.Date));
            Save(purchases);
            _purchases = purchases;
        }

        LogAdded(instrumentId, purchase.Date, purchase.Quantity, purchase.Amount);
        Changed?.Invoke(this, instrumentId);
    }

    public bool Remove(string instrumentId, Purchase purchase)
    {
        ArgumentNullException.ThrowIfNull(purchase);

        lock (_gate)
        {
            var purchases = Copy(Purchases());
            if (!purchases.TryGetValue(instrumentId, out var list) || !list.Remove(purchase))
            {
                return false;
            }

            if (list.Count == 0)
            {
                purchases.Remove(instrumentId);
            }

            Save(purchases);
            _purchases = purchases;
        }

        LogRemoved(instrumentId, purchase.Date);
        Changed?.Invoke(this, instrumentId);
        return true;
    }

    private Dictionary<string, List<Purchase>> Purchases() => _purchases ??= Load();

    private static Dictionary<string, List<Purchase>> Copy(Dictionary<string, List<Purchase>> purchases) =>
        purchases.ToDictionary(entry => entry.Key, entry => entry.Value.ToList(), StringComparer.OrdinalIgnoreCase);

    private Dictionary<string, List<Purchase>> Load()
    {
        if (!File.Exists(_path))
        {
            return new(StringComparer.OrdinalIgnoreCase);
        }

        try
        {
            using var stream = File.OpenRead(_path);
            var file = JsonSerializer.Deserialize<Dictionary<string, List<PurchaseRecord>?>>(stream, JsonOptions) ?? [];
            return file.ToDictionary(
                entry => entry.Key,
                entry => (entry.Value ?? []).Select(record => record.ToPurchase()).ToList(),
                StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or NotSupportedException)
        {
            SetAside(ex);
            return new(StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Could not even open it (locked by a sync client?): show nothing now, but leave the file alone.
            LogUnreadable(ex, _path, _path);
            return new(StringComparer.OrdinalIgnoreCase);
        }
    }

    private void SetAside(Exception reason)
    {
        var setAside = $"{_path}.unreadable-{_timeProvider.GetUtcNow():yyyyMMddHHmmss}";
        try
        {
            File.Move(_path, setAside);
            LogUnreadable(reason, _path, setAside);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogUnreadable(reason, _path, _path);
        }
    }

    private void Save(Dictionary<string, List<Purchase>> purchases)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
        var file = purchases.ToDictionary(entry => entry.Key, entry => entry.Value.Select(PurchaseRecord.From).ToList());

        var temporary = _path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(file, JsonOptions));
        File.Move(temporary, _path, overwrite: true);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Recorded a purchase of {InstrumentId} on {Date}: {Quantity} units for {Amount}.")]
    private partial void LogAdded(string instrumentId, DateOnly date, decimal quantity, decimal amount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Removed the purchase of {InstrumentId} on {Date}.")]
    private partial void LogRemoved(string instrumentId, DateOnly date);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not read the purchases in {Path}; it is now at {SetAside}, and the app shows none until it is fixed.")]
    private partial void LogUnreadable(Exception exception, string path, string setAside);

    // The file's shape, kept apart from the domain type so either can change without breaking the other.
    private sealed record PurchaseRecord(DateOnly Date, decimal Quantity, decimal Amount, decimal Fees)
    {
        public static PurchaseRecord From(Purchase purchase) =>
            new(purchase.Date, purchase.Quantity, purchase.Amount, purchase.Fees);

        public Purchase ToPurchase() => new(Date, Quantity, Amount, Fees);
    }
}
