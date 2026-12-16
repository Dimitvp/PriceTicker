using PriceTicker.Core.Instruments;

namespace PriceTicker.Tests.Core;

public sealed class MarketKeyTests
{
    [Fact]
    public void SameProviderAndSymbol_InAnyCase_IsTheSameMarket()
    {
        var mine = new Instrument("sxr8", "S&P 500", "SXR8.DE", "Yahoo");
        var second = new Instrument("sxr8-b", "S&P 500", "sxr8.de", "yahoo");

        Assert.Equal(mine.Market, second.Market);
    }

    [Fact]
    public void DifferentProvider_IsADifferentMarket()
    {
        var yahoo = new Instrument("a", "A", "BTC/EUR", "Yahoo");
        var twelveData = new Instrument("b", "B", "BTC/EUR", "TwelveData");

        Assert.NotEqual(yahoo.Market, twelveData.Market);
    }
}
