using Avalonia;

namespace PriceTicker.App.Views;

/// <summary>
/// Where the window sits, as its distance in pixels from the top-right corner of the screen's working
/// area. Unlike an absolute position it survives a change of resolution, and it keeps the right edge in
/// place while the window's width changes.
/// </summary>
internal readonly record struct CornerOffset(int FromRight, int FromTop)
{
    public static CornerOffset Of(PixelRect window, PixelRect area) =>
        new(area.Right - window.Right, window.Y - area.Y);

    /// <summary>The top-left position for a window of this size, moved as needed to keep it inside the area.</summary>
    public PixelPoint ToPosition(PixelSize window, PixelRect area) =>
        new(Within(area.Right - FromRight - window.Width, area.X, area.Right - window.Width),
            Within(area.Y + FromTop, area.Y, area.Bottom - window.Height));

    // A window larger than the area keeps its left or top edge visible.
    private static int Within(int value, int min, int max) => Math.Max(min, Math.Min(value, max));
}
