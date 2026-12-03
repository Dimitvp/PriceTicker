namespace PriceTicker.App.Diagnostics;

/// <summary>
/// The app's own data folder, <c>%LOCALAPPDATA%\PriceTicker</c>. Kept apart from the exe's folder,
/// so installing a new exe can never overwrite what was recorded in the app.
/// </summary>
internal static class AppData
{
    public static string Folder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PriceTicker");

    /// <summary>The purchases recorded with "Purchases…" on a row.</summary>
    public static string PurchasesFile { get; } = Path.Combine(Folder, "purchases.json");
}
