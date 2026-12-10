namespace Theorycraft.Ingestion;

/// <summary>
/// Guard rail on the Summoner's Rift item filter: a large change in the number of shop items
/// between two patches usually means Riot changed something in item.json (new id scheme, new
/// flags...) rather than a real balance patch, and the filter heuristics must be re-checked.
/// </summary>
public static class ShopItemCountCheck
{
    /// <summary>Variation above which the change is reported, in percent of the previous count.</summary>
    public const int MaxVariationPercent = 10;

    /// <summary>
    /// True when <paramref name="current"/> differs from <paramref name="previous"/> by strictly more
    /// than <see cref="MaxVariationPercent"/>% of <paramref name="previous"/>.
    /// Integer arithmetic: exactly 10% is not reported, whatever floating-point rounding would say.
    /// </summary>
    /// <remarks>An empty previous shop is suspicious as soon as the new one is not empty.</remarks>
    public static bool IsSuspicious(int previous, int current)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(previous);
        ArgumentOutOfRangeException.ThrowIfNegative(current);

        return Math.Abs(current - previous) * 100L > (long)previous * MaxVariationPercent;
    }
}
