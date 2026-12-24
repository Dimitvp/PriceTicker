using Avalonia;

namespace PriceTicker.App.Controls;

/// <summary>Decides how far content shrinks to fit the space it is given. Pure, so it can be tested.</summary>
internal static class ContentScale
{
    /// <summary>The smallest scale used to save height: below it text is hard to read, so the content scrolls instead.</summary>
    public const double SmallestForHeight = 0.8;

    /// <summary>
    /// Never enlarges. Height shrinks the content only down to <see cref="SmallestForHeight"/>, but width
    /// has no such limit: the content scrolls vertically only, so a column that does not fit would be lost.
    /// </summary>
    public static double Fit(Size natural, Size available)
    {
        var forWidth = Ratio(available.Width, natural.Width);
        var forHeight = Math.Max(Ratio(available.Height, natural.Height), SmallestForHeight);
        return Math.Min(forWidth, forHeight);
    }

    private static double Ratio(double available, double natural) =>
        natural <= available || natural <= 0 ? 1 : available / natural;
}
