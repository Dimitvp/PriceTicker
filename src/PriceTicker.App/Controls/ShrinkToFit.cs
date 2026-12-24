using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace PriceTicker.App.Controls;

/// <summary>
/// Shows its child at full size when there is room, and scaled down by <see cref="ContentScale"/> when
/// there is not. A <see cref="ScrollViewer"/> inside the child takes up what scaling alone cannot save.
/// </summary>
public sealed class ShrinkToFit : Decorator
{
    private double _scale = 1;

    public ShrinkToFit()
    {
        // A scroller hides its content's growth from layout, so rows added while it scrolls must ask for a new fit.
        AddHandler(ScrollViewer.ScrollChangedEvent, OnScrollChanged);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Child is not { } child)
        {
            return default;
        }

        child.Measure(Size.Infinity);
        _scale = ContentScale.Fit(child.DesiredSize, availableSize);
        child.Measure(availableSize / _scale);
        return child.DesiredSize * _scale;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Child is { } child)
        {
            child.RenderTransformOrigin = RelativePoint.TopLeft;
            child.RenderTransform = _scale < 1 ? new ScaleTransform(_scale, _scale) : null;
            child.Arrange(new Rect(finalSize / _scale));
        }

        return finalSize;
    }

    private void OnScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (e.ExtentDelta.Y != 0)
        {
            InvalidateMeasure();
        }
    }
}
