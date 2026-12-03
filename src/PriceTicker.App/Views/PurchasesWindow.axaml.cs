using Avalonia.Controls;

namespace PriceTicker.App.Views;

/// <summary>Records purchases of one instrument; all behaviour is in <see cref="ViewModels.PurchasesViewModel"/>.</summary>
public sealed partial class PurchasesWindow : Window
{
    public PurchasesWindow() => InitializeComponent();
}
