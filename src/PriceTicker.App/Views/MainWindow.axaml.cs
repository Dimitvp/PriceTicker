using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform;
using PriceTicker.App.ViewModels;

namespace PriceTicker.App.Views;

/// <summary>Borderless widget window. Code-behind holds window chrome behaviour only.</summary>
public sealed partial class MainWindow : Window
{
    private const int ScreenMargin = 24;

    // Below this width (in device-independent units) the compact layout gives up the least important columns.
    private const double CompactBelowWidth = 900;

    private CornerOffset _offset = new(ScreenMargin, ScreenMargin);
    private bool _isDragging;

    public MainWindow()
    {
        InitializeComponent();
        SizeChanged += (_, _) => MoveToOffset();
        PositionChanged += (_, _) => FollowDrag();
        ScalingChanged += (_, _) => FitToScreen();
        Screens.Changed += (_, _) => OnScreensChanged();
    }

    private Screen? CurrentScreen => Screens.ScreenFromWindow(this) ?? Screens.Primary;

    private PixelSize SizeInPixels => PixelSize.FromSize(ClientSize, DesktopScaling);

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        FitToScreen();
        MoveToOffset();
    }

    // A move with the button up means that the drag, which the operating system runs, is over.
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerMoved(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _isDragging = false;
        }
    }

    // Another resolution or monitor, for example when a remote desktop session connects from a laptop.
    private void OnScreensChanged()
    {
        _isDragging = false;
        FitToScreen();
        MoveToOffset();
    }

    // The window sizes to its content; these limits make the content adapt once the screen is too small for it.
    private void FitToScreen()
    {
        if (CurrentScreen is not { } screen)
        {
            return;
        }

        var available = screen.WorkingArea.Size.ToSize(screen.Scaling);
        var margins = 2 * ScreenMargin / screen.Scaling;
        MaxWidth = Math.Max(available.Width - margins, 0);
        MaxHeight = Math.Max(available.Height - margins, 0);
        SetCompact(MaxWidth < CompactBelowWidth);
    }

    internal void SetCompact(bool isCompact)
    {
        if (Root.Classes.Contains("compact") == isCompact)
        {
            return;
        }

        // Shared columns never become narrower while the scope lives, so a new layout starts a new scope.
        Grid.SetIsSharedSizeScope(Columns, false);
        Root.Classes.Set("compact", isCompact);
        Grid.SetIsSharedSizeScope(Columns, true);
    }

    private void MoveToOffset()
    {
        if (!_isDragging && CurrentScreen is { } screen)
        {
            Position = _offset.ToPosition(SizeInPixels, screen.WorkingArea);
        }
    }

    // Only the user's own moves are remembered: the system also moves windows when the resolution changes.
    private void FollowDrag()
    {
        if (_isDragging && CurrentScreen is { } screen)
        {
            _offset = CornerOffset.Of(new PixelRect(Position, SizeInPixels), screen.WorkingArea);
            FitToScreen();
        }
    }

    private void OnDragAreaPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _isDragging = true;
            BeginMoveDrag(e);
        }
    }

    private void OnHideClicked(object? sender, RoutedEventArgs e) => Hide();

    // Right-click on a row: record or remove purchases of that instrument.
    private async void OnPurchasesClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { DataContext: QuoteItemViewModel item } || DataContext is not TickerViewModel ticker)
        {
            return;
        }

        // An async void handler: an exception here would end the app, so it is logged instead.
        try
        {
            var window = new PurchasesWindow { DataContext = ticker.CreatePurchases(item) };
            await window.ShowDialog(this);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Serilog.Log.Error(ex, "Could not open the purchases of {InstrumentId}.", item.InstrumentId);
        }
    }

    private void OnExitClicked(object? sender, RoutedEventArgs e) => Close();
}
