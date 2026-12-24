using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.Time.Testing;
using PriceTicker.App.Configuration;
using PriceTicker.App.Controls;
using PriceTicker.App.Views;
using PriceTicker.Tests.TestDoubles;

namespace PriceTicker.Tests.App;

public sealed class MainWindowLayoutTests
{
    [AvaloniaFact]
    public void FewRows_AreShownAtFullSizeWithoutScrolling()
    {
        var window = Show(rows: 3);

        Assert.Null(Root(window).RenderTransform);
        Assert.False(Scrolls(window));
    }

    [AvaloniaFact]
    public void SlightlyTooManyRows_ShrinkInsteadOfScrolling()
    {
        var window = Show(rows: 10);

        Resize(window, maxHeight: window.Bounds.Height * 0.9);

        Assert.InRange(Scale(window), 0.85, 0.95);
        Assert.False(Scrolls(window));
    }

    [AvaloniaFact]
    public void FarTooManyRows_ScrollWithinTheScreen()
    {
        var window = Show(rows: 60);

        var screen = window.Screens.Primary!.WorkingArea;
        Assert.True(window.Bounds.Height <= screen.Height);
        Assert.Equal(ContentScale.SmallestForHeight, Scale(window), precision: 6);
        Assert.True(Scrolls(window));
    }

    [AvaloniaFact]
    public void RoomAgain_RestoresFullSize()
    {
        var window = Show(rows: 10);
        var natural = window.Bounds.Size;

        Resize(window, maxHeight: natural.Height * 0.5);
        Assert.True(Scrolls(window));
        Resize(window, maxHeight: natural.Height * 2);

        Assert.Equal(natural, window.Bounds.Size);
        Assert.Null(Root(window).RenderTransform);
    }

    [AvaloniaFact]
    public void NarrowScreen_KeepsTheWholeWidthVisible()
    {
        var window = Show(rows: 3);
        var maxWidth = window.Bounds.Width * 0.6;

        window.MaxWidth = maxWidth;
        Dispatcher.UIThread.RunJobs();

        var root = Root(window);
        Assert.True(root.Bounds.Width * Scale(window) <= maxWidth + 1);
        Assert.InRange(Scale(window), 0.55, 0.65);
    }

    [AvaloniaFact]
    public void CompactLayout_IsNarrower_AndGoesBackToFullWidth()
    {
        var window = Show(rows: 3);
        var natural = window.Bounds.Width;

        window.SetCompact(true);
        Dispatcher.UIThread.RunJobs();
        // The charts give up 80 units and the "Held since" column the rest.
        Assert.True(window.Bounds.Width < natural - 140);

        window.SetCompact(false);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(natural, window.Bounds.Width);
    }

    private static MainWindow Show(int rows)
    {
        string[] ids = [.. Enumerable.Range(1, rows).Select(number => $"row-{number}")];
        var holdings = ids.ToDictionary(id => id, _ => new HoldingOptions
        {
            PurchasePrice = 1m,
            Quantity = 10m,
            Invested = 10m,
            FirstPurchase = new DateOnly(2026, 1, 2),
        });
        var window = new MainWindow
        {
            DataContext = TestViewModels.Create(
                FakeQuoteService.PricingEverythingAt(2m), new FakeTimeProvider(), holdings: holdings, ids: ids),
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static void Resize(MainWindow window, double maxHeight)
    {
        window.MaxHeight = maxHeight;
        Dispatcher.UIThread.RunJobs();
    }

    private static Control Root(MainWindow window) =>
        window.GetVisualDescendants().OfType<ShrinkToFit>().Single().Child!;

    private static double Scale(MainWindow window) => Root(window).RenderTransform?.Value.M11 ?? 1;

    private static bool Scrolls(MainWindow window)
    {
        var scroller = Root(window).GetVisualDescendants().OfType<ScrollViewer>().Single(viewer => viewer.Content is StackPanel);
        return scroller.Extent.Height > scroller.Viewport.Height + 1;
    }
}
