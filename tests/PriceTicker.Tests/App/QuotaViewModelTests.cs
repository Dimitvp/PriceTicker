using PriceTicker.App.ViewModels;
using PriceTicker.Core.Quotas;

namespace PriceTicker.Tests.App;

public sealed class QuotaViewModelTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Show_DescribesTheProvidersOwnLimitsAndNote()
    {
        var quota = new QuotaViewModel();

        quota.Show(new DailyQuota("Twelve Data", 750, 800, Now.AddHours(12), perMinuteLimit: 8, note: "Each refresh uses 2."), Now);

        Assert.Equal("Twelve Data: 50 / 800 left today", quota.Text);
        Assert.True(quota.IsLow);
        Assert.Contains("800 credits a day, 8 a minute", quota.Description, StringComparison.Ordinal);
        Assert.Contains("Each refresh uses 2.", quota.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void Show_WithoutAPerMinuteLimit_LeavesItOut()
    {
        var quota = new QuotaViewModel();

        quota.Show(new DailyQuota("Other", 0, 100, Now.AddHours(1)), Now);

        Assert.DoesNotContain("a minute", quota.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void Show_Null_HidesTheCounter()
    {
        var quota = new QuotaViewModel();
        quota.Show(new DailyQuota("Twelve Data", 1, 800, Now), Now);

        quota.Show(null, Now);

        Assert.False(quota.IsVisible);
        Assert.Null(quota.Description);
    }
}
