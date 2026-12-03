using PriceTicker.Core.Holdings;

namespace PriceTicker.Tests.TestDoubles;

/// <summary>An in-memory ledger that raises <see cref="Changed"/> like the file-backed one.</summary>
internal sealed class FakePurchaseLedger : IPurchaseLedger
{
    private readonly Dictionary<string, List<Purchase>> _purchases = new(StringComparer.OrdinalIgnoreCase);

    public event EventHandler<string>? Changed;

    public IReadOnlyList<Purchase> PurchasesOf(string instrumentId) =>
        _purchases.TryGetValue(instrumentId, out var list) ? [.. list] : [];

    public void Add(string instrumentId, Purchase purchase)
    {
        if (!_purchases.TryGetValue(instrumentId, out var list))
        {
            _purchases[instrumentId] = list = [];
        }

        list.Add(purchase);
        Changed?.Invoke(this, instrumentId);
    }

    public bool Remove(string instrumentId, Purchase purchase)
    {
        var removed = _purchases.TryGetValue(instrumentId, out var list) && list.Remove(purchase);
        if (removed)
        {
            Changed?.Invoke(this, instrumentId);
        }

        return removed;
    }
}
