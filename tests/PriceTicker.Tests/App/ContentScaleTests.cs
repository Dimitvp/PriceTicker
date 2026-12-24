using Avalonia;
using PriceTicker.App.Controls;

namespace PriceTicker.Tests.App;

public sealed class ContentScaleTests
{
    [Theory]
    [InlineData(1000, 800, 2000, 1500, 1)] // Room to spare: never enlarged.
    [InlineData(1000, 800, 1000, 800, 1)]
    [InlineData(1000, 800, 1000, 720, 0.9)] // Slightly too tall: shrinks to fit.
    [InlineData(1000, 800, 1000, 400, ContentScale.SmallestForHeight)] // Much too tall: the rest scrolls.
    [InlineData(1000, 800, 850, 720, 0.85)] // The tighter of the two sides decides.
    [InlineData(1000, 800, 500, 800, 0.5)] // Width has no floor: nothing scrolls sideways.
    [InlineData(1000, 800, 1000, double.PositiveInfinity, 1)]
    [InlineData(0, 0, 500, 500, 1)]
    public void Fit_ShrinksOnlyAsFarAsNeeded(
        double width, double height, double availableWidth, double availableHeight, double expected)
    {
        var scale = ContentScale.Fit(new Size(width, height), new Size(availableWidth, availableHeight));

        Assert.Equal(expected, scale, precision: 6);
    }
}
