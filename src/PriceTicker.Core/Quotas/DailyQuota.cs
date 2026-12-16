namespace PriceTicker.Core.Quotas;

/// <summary>How much of a provider's daily request allowance has been spent.</summary>
public sealed record DailyQuota
{
    public DailyQuota(
        string provider,
        int used,
        int limit,
        DateTimeOffset resetsAt,
        int? perMinuteLimit = null,
        string? note = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentOutOfRangeException.ThrowIfNegative(used);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        if (perMinuteLimit is { } perMinute)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(perMinute, nameof(perMinuteLimit));
        }

        Provider = provider;
        Used = used;
        Limit = limit;
        ResetsAt = resetsAt;
        PerMinuteLimit = perMinuteLimit;
        Note = note;
    }

    /// <summary>Display name, e.g. "Twelve Data".</summary>
    public string Provider { get; }

    public int Used { get; }

    public int Limit { get; }

    /// <summary>When the allowance starts again from zero.</summary>
    public DateTimeOffset ResetsAt { get; }

    /// <summary>The provider's per-minute allowance, when it has one.</summary>
    public int? PerMinuteLimit { get; }

    /// <summary>Provider-specific explanation for the user, e.g. how many credits a refresh costs.</summary>
    public string? Note { get; }

    public int Left => Math.Max(0, Limit - Used);
}
