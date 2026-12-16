using CommunityToolkit.Mvvm.ComponentModel;
using PriceTicker.Core.Quotas;

namespace PriceTicker.App.ViewModels;

/// <summary>The footer counter of a provider's daily allowance, e.g. "Twelve Data: 742 / 800 left today".</summary>
public sealed partial class QuotaViewModel : ObservableObject
{
    /// <summary>Below this many credits left today, the counter turns to the "down" colour.</summary>
    internal const int LowThreshold = 100;

    /// <summary>Empty when no provider has a daily limit; the counter is then hidden.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsVisible))]
    private string _text = string.Empty;

    [ObservableProperty]
    private string? _description;

    [ObservableProperty]
    private bool _isLow;

    public bool IsVisible => Text.Length > 0;

    /// <summary>Shows <paramref name="quota"/>, or hides the counter when it is null.</summary>
    public void Show(DailyQuota? quota, DateTimeOffset now)
    {
        if (quota is null)
        {
            Text = string.Empty;
            Description = null;
            IsLow = false;
            return;
        }

        var perMinute = quota.PerMinuteLimit is { } limit ? $", {limit} a minute" : string.Empty;
        string[] parts =
        [
            $"{quota.Provider} free plan: {quota.Limit} credits a day{perMinute}. Used today: {quota.Used}.",
            $"Resets at {Formats.ClockTime(quota.ResetsAt, now)}.",
            quota.Note ?? string.Empty,
            "Other sources have no published daily limit.",
        ];

        Text = $"{quota.Provider}: {quota.Left} / {quota.Limit} left today";
        Description = string.Join(" ", parts.Where(part => part.Length > 0));
        IsLow = quota.Left < LowThreshold;
    }
}
