using Microsoft.Extensions.Time.Testing;
using PriceTicker.App.Configuration;
using PriceTicker.App.ViewModels;
using PriceTicker.Core.Holdings;
using PriceTicker.Core.Quotes;
using PriceTicker.Tests.TestDoubles;

namespace PriceTicker.Tests.App;

public sealed class PurchasesTests
{
    private readonly FakePurchaseLedger _ledger = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2030, 3, 12, 10, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData("0,41257813", "50", "0")]
    [InlineData("0.41257813", "50.00", "0,00")]
    public void Add_RecordsThePurchase_AcceptingADecimalCommaOrPoint(string units, string amount, string fees)
    {
        var purchases = Window();
        purchases.Date = new DateTime(2030, 3, 10);
        purchases.QuantityText = units;
        purchases.AmountText = amount;
        purchases.FeesText = fees;

        purchases.AddCommand.Execute(null);

        Assert.Equal([new Purchase(new DateOnly(2030, 3, 10), 0.41257813m, 50m)], _ledger.PurchasesOf("vuaa"));
        Assert.Equal(string.Empty, purchases.Error);
        Assert.Equal(string.Empty, purchases.QuantityText);
        Assert.Single(purchases.Purchases);
    }

    [Theory]
    [InlineData("", "50", "0", "Units")]
    [InlineData("0", "50", "0", "Units")]
    [InlineData("0.5", "abc", "0", "Amount")]
    [InlineData("0.5", "50", "-1", "Fees")]
    public void Add_WithBadInput_ShowsWhyAndRecordsNothing(string units, string amount, string fees, string expected)
    {
        var purchases = Window();
        purchases.QuantityText = units;
        purchases.AmountText = amount;
        purchases.FeesText = fees;

        purchases.AddCommand.Execute(null);

        Assert.StartsWith(expected, purchases.Error, StringComparison.Ordinal);
        Assert.True(purchases.HasError);
        Assert.Empty(_ledger.PurchasesOf("vuaa"));
    }

    [Theory]
    [InlineData("1,600")]
    [InlineData("1.600")]
    [InlineData("1 600")]
    [InlineData("1,600.50")]
    public void Add_WithAnAmountThatMayHoldAThousandsSeparator_RefusesIt(string amount)
    {
        var purchases = Window();
        purchases.QuantityText = "1";
        purchases.AmountText = amount;

        purchases.AddCommand.Execute(null);

        Assert.StartsWith("Amount", purchases.Error, StringComparison.Ordinal);
        Assert.Empty(_ledger.PurchasesOf("vuaa"));
    }

    [Theory]
    [InlineData("1600,50", 1600.50)]
    [InlineData("0,125", 0.125)]
    [InlineData("50", 50)]
    [InlineData("1.5", 1.5)]
    public void TryParseMoney_ReadsPlainSums(string text, double expected)
    {
        Assert.True(DecimalInput.TryParseMoney(text, out var value));
        Assert.Equal((decimal)expected, value);
    }

    [Fact]
    public void Add_WhenSavingFails_ShowsWhyAndKeepsTheForm()
    {
        var purchases = new PurchasesViewModel("vuaa", "VUAA", null, new FailingLedger(), _clock)
        {
            QuantityText = "1",
            AmountText = "50",
        };

        purchases.AddCommand.Execute(null);

        Assert.StartsWith("Could not save the purchase", purchases.Error, StringComparison.Ordinal);
        Assert.Equal("1", purchases.QuantityText);
    }

    [Fact]
    public void Remove_DeletesThatPurchase()
    {
        _ledger.Add("vuaa", new Purchase(new DateOnly(2030, 3, 10), 0.5m, 50m));
        var purchases = Window();

        purchases.RemoveCommand.Execute(purchases.Purchases[0]);

        Assert.Empty(purchases.Purchases);
        Assert.Empty(_ledger.PurchasesOf("vuaa"));
    }

    [Fact]
    public void Window_DefaultsToTodayAndMentionsTheOpeningBalance()
    {
        var purchases = Window(new Position(1.5m, 175m));

        Assert.Equal(new DateTime(2030, 3, 12), purchases.Date);
        Assert.True(purchases.HasOpening);
        Assert.Contains("1", purchases.OpeningText, StringComparison.Ordinal);
    }

    [Fact]
    public void RecordingAPurchase_UpdatesTheRowAtOnce()
    {
        var holdings = new Dictionary<string, HoldingOptions> { ["vuaa"] = new() { Quantity = 1m, Invested = 100m } };
        var ticker = TestViewModels.Create(FakeQuoteService.PricingEverythingAt(110m), _clock, purchases: _ledger, holdings: holdings, ids: "vuaa");
        var row = ticker.Items[0];
        row.Apply(new QuoteAvailable(new Quote(TestInstruments.Create("vuaa"), 110m, null, "EUR", DateTimeOffset.UnixEpoch)));
        Assert.Equal(Price(100m), row.InvestedText);

        var purchases = ticker.CreatePurchases(row);
        purchases.QuantityText = "1";
        purchases.AmountText = "120";
        purchases.FeesText = "1.25";
        purchases.AddCommand.Execute(null);

        Assert.Equal(Price(220m), row.InvestedText);
        Assert.Equal(Price(2m * 110m), row.PositionValueText);
        Assert.Contains(Price(1.25m), row.InvestedDescription ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public void AnInstrumentWithoutConfiguredHolding_GetsAPositionFromItsFirstPurchase()
    {
        var ticker = TestViewModels.Create(FakeQuoteService.PricingEverythingAt(10m), _clock, purchases: _ledger, ids: "gold");
        Assert.False(ticker.ShowsPositions);

        _ledger.Add("gold", new Purchase(new DateOnly(2030, 3, 10), 2m, 20m));

        Assert.True(ticker.ShowsPositions);
        Assert.True(ticker.Items[0].HasPosition);
    }

    private PurchasesViewModel Window(Position? opening = null) =>
        new("vuaa", "S&P 500 · VUAA", opening, _ledger, _clock);

    private static string Price(decimal value) => Formats.Price(value);

    private sealed class FailingLedger : IPurchaseLedger
    {
        public event EventHandler<string>? Changed { add { } remove { } }

        public IReadOnlyList<Purchase> PurchasesOf(string instrumentId) => [];

        public void Add(string instrumentId, Purchase purchase) => throw new IOException("The file is locked.");

        public bool Remove(string instrumentId, Purchase purchase) => throw new IOException("The file is locked.");
    }
}
