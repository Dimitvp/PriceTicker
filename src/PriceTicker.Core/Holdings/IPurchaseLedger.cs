namespace PriceTicker.Core.Holdings;

/// <summary>Purchases recorded in the app, per instrument Id, kept between runs.</summary>
public interface IPurchaseLedger
{
    /// <summary>Raised after the purchases of an instrument changed, with that instrument's Id.</summary>
    event EventHandler<string>? Changed;

    /// <summary>The instrument's purchases, oldest first; empty when none were recorded.</summary>
    IReadOnlyList<Purchase> PurchasesOf(string instrumentId);

    void Add(string instrumentId, Purchase purchase);

    /// <summary>Removes one recorded purchase equal to <paramref name="purchase"/>; false when there is none.</summary>
    bool Remove(string instrumentId, Purchase purchase);
}
