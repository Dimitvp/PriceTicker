namespace PriceTicker.Core.Instruments;

/// <summary>
/// A provider and the symbol it prices, compared without regard to case: <c>Yahoo / SXR8.DE</c>
/// names the same market as <c>yahoo / sxr8.de</c>.
/// </summary>
public readonly record struct MarketKey
{
    public MarketKey(string providerKey, string symbol)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);

        ProviderKey = providerKey.ToUpperInvariant();
        Symbol = symbol.ToUpperInvariant();
    }

    public string ProviderKey { get; }

    public string Symbol { get; }
}
