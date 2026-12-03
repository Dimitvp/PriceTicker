using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PriceTicker.Core.Holdings;

namespace PriceTicker.App.ViewModels;

/// <summary>
/// The purchases window of one instrument: lists the purchases recorded in the app and records a new
/// one. The widget recomputes the position as soon as the ledger changes.
/// </summary>
public sealed partial class PurchasesViewModel : ObservableObject
{
    private readonly string _instrumentId;
    private readonly IPurchaseLedger _ledger;

    [ObservableProperty]
    private DateTime? _date;

    [ObservableProperty]
    private string _quantityText = string.Empty;

    [ObservableProperty]
    private string _amountText = string.Empty;

    [ObservableProperty]
    private string _feesText = "0";

    [ObservableProperty]
    private string _error = string.Empty;

    public PurchasesViewModel(string instrumentId, string displayName, Position? opening, IPurchaseLedger ledger, TimeProvider clock)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instrumentId);
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(clock);

        _instrumentId = instrumentId;
        _ledger = ledger;
        Title = $"Purchases · {displayName}";
        OpeningText = opening is null
            ? string.Empty
            : $"Plus the opening balance from appsettings.Local.json: {opening.Quantity.ToString("0.########", CultureInfo.CurrentCulture)} units for {Formats.Price(opening.Invested)} + {Formats.Price(opening.Fees)} fees.";
        _date = clock.GetLocalNow().Date;
        Reload();
    }

    public string Title { get; }

    /// <summary>What the configuration already counts, so a purchase is not entered twice.</summary>
    public string OpeningText { get; }

    public bool HasOpening => OpeningText.Length > 0;

    public ObservableCollection<PurchaseRowViewModel> Purchases { get; } = [];

    public bool HasError => Error.Length > 0;

    partial void OnErrorChanged(string value) => OnPropertyChanged(nameof(HasError));

    [RelayCommand]
    private void Add()
    {
        if (Date is not { } date)
        {
            Error = "Pick the date of the purchase.";
            return;
        }

        if (!DecimalInput.TryParse(QuantityText, out var quantity) || quantity <= 0m)
        {
            Error = "Units must be a number above zero, e.g. 0.41257813.";
            return;
        }

        if (!DecimalInput.TryParseMoney(AmountText, out var amount) || amount <= 0m)
        {
            Error = "Amount must be a sum in EUR above zero, without thousands separators, e.g. 50 or 1600,50.";
            return;
        }

        if (!DecimalInput.TryParseMoney(FeesText, out var fees) || fees < 0m)
        {
            Error = "Fees must be a sum in EUR, zero or more, e.g. 1,25.";
            return;
        }

        try
        {
            _ledger.Add(_instrumentId, new Purchase(DateOnly.FromDateTime(date), quantity, amount, fees));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error = $"Could not save the purchase: {ex.Message}";
            return;
        }

        QuantityText = AmountText = string.Empty;
        FeesText = "0";
        Error = string.Empty;
        Reload();
    }

    [RelayCommand]
    private void Remove(PurchaseRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        try
        {
            _ledger.Remove(_instrumentId, row.Purchase);
            Error = string.Empty;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error = $"Could not remove the purchase: {ex.Message}";
        }

        Reload();
    }

    private void Reload()
    {
        Purchases.Clear();
        foreach (var purchase in _ledger.PurchasesOf(_instrumentId).Reverse())
        {
            Purchases.Add(new PurchaseRowViewModel(purchase));
        }
    }
}

/// <summary>One recorded purchase, newest first.</summary>
public sealed class PurchaseRowViewModel(Purchase purchase)
{
    public Purchase Purchase { get; } = purchase;

    public string DateText => Formats.Date(Purchase.Date);

    public string QuantityText => Purchase.Quantity.ToString("0.########", CultureInfo.CurrentCulture);

    public string AmountText => Formats.Price(Purchase.Amount);

    public string FeesText => Formats.Price(Purchase.Fees);

    public string PriceText => Formats.ExactPrice(Purchase.Price);
}

/// <summary>Reads a number typed with either a decimal comma (Bulgarian) or a decimal point.</summary>
internal static class DecimalInput
{
    public static bool TryParse(string? text, out decimal value) =>
        decimal.TryParse(
            text?.Trim().Replace(',', '.'),
            NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture,
            out value);

    /// <summary>
    /// Like <see cref="TryParse"/>, for a sum of money. Rejects "1,600" and "1.600": with exactly three
    /// digits after the separator it may be a thousands separator, and reading it as 1.6 would record a
    /// sum a thousand times too small.
    /// </summary>
    public static bool TryParseMoney(string? text, out decimal value)
    {
        var trimmed = text?.Trim() ?? string.Empty;
        var separator = trimmed.IndexOfAny([',', '.']);
        var whole = separator > 0 ? trimmed[..separator].TrimStart('-') : string.Empty;
        var fraction = separator > 0 ? trimmed[(separator + 1)..] : string.Empty;
        var looksLikeThousands = whole is not ("" or "0") && fraction.Length == 3 && fraction.All(char.IsAsciiDigit);

        value = 0m;
        return !looksLikeThousands && TryParse(trimmed, out value);
    }
}
