namespace Theorycraft.Core.Stats;

/// <summary>Per-level stat growth formulas.</summary>
/// <remarks>Source: https://wiki.leagueoflegends.com/en-us/Champion_statistic (Growing statistics).</remarks>
public static class StatGrowth
{
    /// <summary>Lowest champion level.</summary>
    public const int MinLevel = 1;

    /// <summary>Highest champion level.</summary>
    public const int MaxLevel = 18;

    /// <summary>Value of a growing statistic at <paramref name="level"/> (1-18), without bonuses.</summary>
    /// <param name="baseValue">Value at level 1.</param>
    /// <param name="growth">Per-level growth as listed by the game (the stat gains 17 × growth from 1 to 18).</param>
    /// <param name="level">Champion level (1-18).</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> is outside 1-18.</exception>
    public static double StatAtLevel(double baseValue, double growth, int level) =>
        baseValue + growth * GrowthMultiplier(level);

    /// <summary>Total attack speed at <paramref name="level"/>.</summary>
    /// <param name="baseAttackSpeed">Base AS (level 1, no bonus).</param>
    /// <param name="attackSpeedRatio">AS ratio applied to bonus AS (equal to base AS for most champions).</param>
    /// <param name="growthPercent">Bonus AS gained per level, in percent (2.5 = 2.5%).</param>
    /// <param name="level">Champion level (1-18).</param>
    /// <param name="bonusAttackSpeedPercent">Bonus AS from other sources (items, runes...), in percent.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> is outside 1-18.</exception>
    public static double AttackSpeedAtLevel(
        double baseAttackSpeed,
        double attackSpeedRatio,
        double growthPercent,
        int level,
        double bonusAttackSpeedPercent = 0)
    {
        double growthBonus = growthPercent / 100 * GrowthMultiplier(level);
        double totalBonus = bonusAttackSpeedPercent / 100 + growthBonus;

        return baseAttackSpeed + totalBonus * attackSpeedRatio;
    }

    /// <summary>
    /// How many "growth units" a stat has gained at <paramref name="level"/>:
    /// (n − 1) × (0.7025 + 0.0175 × (n − 1)). 0 at level 1, 17 at level 18.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> is outside 1-18.</exception>
    public static double GrowthMultiplier(int level)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, MinLevel);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(level, MaxLevel);

        int levelsGained = level - 1;
        return levelsGained * (0.7025 + 0.0175 * levelsGained);
    }
}
