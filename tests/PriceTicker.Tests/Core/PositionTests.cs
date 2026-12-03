using PriceTicker.Core.Holdings;

namespace PriceTicker.Tests.Core;

public sealed class PositionTests
{
    [Fact]
    public void ValueAndGain_AreForTheWholePositionAgainstTheMoneyPutIn()
    {
        var position = new Position(quantity: 2.5m, invested: 250m);

        Assert.Equal(275m, position.ValueAt(110m));
        Assert.Equal(10m, position.GainPercent(110m));
        Assert.Equal(-20m, position.GainPercent(80m));
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(1, 0)]
    [InlineData(-1, 100)]
    public void Constructor_WithNonPositiveQuantityOrInvested_Throws(decimal quantity, decimal invested)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Position(quantity, invested));
    }

    [Fact]
    public void Holding_WithoutPurchasePrice_HasNoPriceGain()
    {
        var holding = new Holding(null, PriceAlerts.None, new Position(1m, 100m));

        Assert.Null(holding.GainPercent(120m));
    }

    [Fact]
    public void Gain_IsMeasuredAgainstTheTotalCost_FeesIncluded()
    {
        var position = new Position(quantity: 2m, invested: 1000m, fees: 5m);

        Assert.Equal(1005m, position.TotalCost);
        Assert.Equal(0.5m, position.GainPercent(505.0125m));
    }

    [Fact]
    public void Constructor_WithNegativeFees_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Position(1m, 100m, fees: -1m));
    }

    [Fact]
    public void From_AddsRecordedPurchasesToTheOpeningBalance()
    {
        var opening = new Position(1.5m, 175m, new DateOnly(2030, 3, 10));
        Purchase[] purchases =
        [
            new(new DateOnly(2030, 4, 2), 0.25m, 50m, 1.25m),
            new(new DateOnly(2030, 1, 5), 0.5m, 100m),
        ];

        var position = Position.From(opening, purchases)!;

        Assert.Equal(2.25m, position.Quantity);
        Assert.Equal(325m, position.Invested);
        Assert.Equal(1.25m, position.Fees);
        Assert.Equal(new DateOnly(2030, 1, 5), position.FirstPurchase);
    }

    [Fact]
    public void From_WithoutOpeningBalance_StartsFromTheFirstPurchase()
    {
        var position = Position.From(null, [new Purchase(new DateOnly(2030, 4, 2), 0.25m, 50m)])!;

        Assert.Equal(new Position(0.25m, 50m, new DateOnly(2030, 4, 2)), position);
    }

    [Fact]
    public void From_OpeningWithoutADate_StaysWithoutOne()
    {
        var position = Position.From(new Position(1m, 100m), [new Purchase(new DateOnly(2030, 4, 2), 1m, 50m)])!;

        Assert.Null(position.FirstPurchase);
    }

    [Fact]
    public void From_WithNothing_IsNoPosition()
    {
        Assert.Null(Position.From(null, []));
    }

    [Theory]
    [InlineData(0, 50, 0)]
    [InlineData(1, 0, 0)]
    [InlineData(1, 50, -1)]
    public void Purchase_WithNonPositiveUnitsOrAmountOrNegativeFees_Throws(decimal quantity, decimal amount, decimal fees)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Purchase(new DateOnly(2030, 1, 1), quantity, amount, fees));
    }

    [Fact]
    public void Purchase_PriceIsTheAmountPerUnit()
    {
        Assert.Equal(131.65m, new Purchase(new DateOnly(2030, 1, 1), 2m, 263.30m).Price);
    }
}
