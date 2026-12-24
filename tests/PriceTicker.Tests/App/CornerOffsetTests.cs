using Avalonia;
using PriceTicker.App.Views;

namespace PriceTicker.Tests.App;

public sealed class CornerOffsetTests
{
    private static readonly PixelRect Desktop = new(0, 0, 3840, 2100);
    private static readonly PixelRect Laptop = new(0, 0, 1920, 1020);

    [Fact]
    public void ToPosition_WiderWindow_KeepsTheRightEdgeInPlace()
    {
        var offset = new CornerOffset(24, 24);

        Assert.Equal(new PixelPoint(3016, 24), offset.ToPosition(new PixelSize(800, 900), Desktop));
        Assert.Equal(new PixelPoint(2816, 24), offset.ToPosition(new PixelSize(1000, 900), Desktop));
    }

    [Fact]
    public void ToPosition_SmallerScreen_MovesTheWindowInside_AndBackOnTheLargeOne()
    {
        var window = new PixelRect(200, 1100, 1000, 900);
        var offset = CornerOffset.Of(window, Desktop);

        Assert.Equal(new PixelPoint(0, 120), offset.ToPosition(window.Size, Laptop));
        Assert.Equal(window.Position, offset.ToPosition(window.Size, Desktop));
    }

    [Fact]
    public void ToPosition_SecondMonitor_IsRelativeToItsOwnWorkingArea()
    {
        var second = new PixelRect(-1920, 40, 1920, 1000);

        Assert.Equal(new PixelPoint(-824, 64), new CornerOffset(24, 24).ToPosition(new PixelSize(800, 600), second));
    }

    [Fact]
    public void ToPosition_WindowLargerThanTheScreen_KeepsItsTopLeftVisible()
    {
        Assert.Equal(new PixelPoint(0, 0), new CornerOffset(24, 24).ToPosition(new PixelSize(2500, 1500), Laptop));
    }
}
