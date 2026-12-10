using Theorycraft.Core.Stats;

namespace Theorycraft.Core.Tests.Stats;

/// <summary>
/// Formula (https://wiki.leagueoflegends.com/en-us/Champion_statistic, "Growing statistics"):
///   stat(n) = base + g × (n − 1) × (0.7025 + 0.0175 × (n − 1))
/// Multiplier (n − 1) × (0.7025 + 0.0175 × (n − 1)):
///   n = 1 → 0 ; n = 6 → 3.95 ; n = 11 → 8.775 ; n = 18 → 17 (the wiki: "base + 17 × growth").
/// Ezreal (https://wiki.leagueoflegends.com/en-us/Ezreal): HP 600 + 102, armor 24 + 4.2, AD 60 + 3.75.
/// </summary>
public class StatGrowthTests
{
    private const double Tolerance = 1e-9;

    [Theory]
    [InlineData(1, 600.0)]      // level 1 = base
    [InlineData(6, 1002.9)]     // 600 + 102 × 3.95
    [InlineData(11, 1495.05)]   // 600 + 102 × 8.775
    [InlineData(18, 2334.0)]    // 600 + 102 × 17
    public void StatAtLevel_EzrealHealth(int level, double expected)
    {
        Assert.Equal(expected, StatGrowth.StatAtLevel(600, 102, level), Tolerance);
    }

    [Theory]
    [InlineData(1, 24.0)]
    [InlineData(18, 95.4)]      // 24 + 4.2 × 17
    public void StatAtLevel_EzrealArmor(int level, double expected)
    {
        Assert.Equal(expected, StatGrowth.StatAtLevel(24, 4.2, level), Tolerance);
    }

    [Theory]
    [InlineData(1, 60.0)]
    [InlineData(18, 123.75)]    // 60 + 3.75 × 17 (wiki value, Data Dragon 16.24.1 has growth 0)
    public void StatAtLevel_EzrealAttackDamage(int level, double expected)
    {
        Assert.Equal(expected, StatGrowth.StatAtLevel(60, 3.75, level), Tolerance);
    }

    [Theory]
    [InlineData(1, 0.0)]
    [InlineData(2, 0.72)]       // 1 × (0.7025 + 0.0175)
    [InlineData(6, 3.95)]       // 5 × (0.7025 + 0.0875)
    [InlineData(11, 8.775)]     // 10 × (0.7025 + 0.175)
    [InlineData(18, 17.0)]      // 17 × (0.7025 + 0.2975) — the wiki's "base + 17 × growth"
    public void GrowthMultiplier_KnownValues(int level, double expected)
    {
        Assert.Equal(expected, StatGrowth.GrowthMultiplier(level), Tolerance);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(19)]
    public void GrowthMultiplier_LevelOutsideOneToEighteen_Throws(int level)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => StatGrowth.GrowthMultiplier(level));
        Assert.Equal("level", ex.ParamName);
    }

    [Fact]
    public void StatAtLevel_ZeroGrowth_StaysAtBase()
    {
        Assert.Equal(550.0, StatGrowth.StatAtLevel(550, 0, 18), Tolerance);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(19)]
    public void StatAtLevel_LevelOutsideOneToEighteen_Throws(int level)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => StatGrowth.StatAtLevel(600, 102, level));
        Assert.Equal("level", ex.ParamName);
    }
}

/// <summary>
/// Formula (https://wiki.leagueoflegends.com/en-us/Champion_statistic, "Attack speed growth"):
///   AS(n) = ASbase + [ASbonus + g × (n − 1) × (0.7025 + 0.0175 × (n − 1))] × ASratio
/// Ezreal: base AS 0.625, bonus AS growth 2.5%, AS ratio "N/A" = equal to base AS → 0.625
/// ("The Wiki opts to always list both stats and show the AS ratio as "N/A" if the two are equal.").
/// </summary>
public class AttackSpeedGrowthTests
{
    private const double Tolerance = 1e-9;

    [Fact]
    public void AttackSpeedAtLevel_EzrealLevel1_IsBaseAttackSpeed()
    {
        Assert.Equal(0.625, StatGrowth.AttackSpeedAtLevel(0.625, 0.625, 2.5, level: 1), Tolerance);
    }

    [Fact]
    public void AttackSpeedAtLevel_EzrealLevel18()
    {
        // 0.625 + (0.025 × 17) × 0.625 = 0.625 + 0.265625
        Assert.Equal(0.890625, StatGrowth.AttackSpeedAtLevel(0.625, 0.625, 2.5, level: 18), Tolerance);
    }

    [Fact]
    public void AttackSpeedAtLevel_WikiWorkedExample_Volibear()
    {
        // Worked example printed on the wiki: base 0.625, ratio 0.7, growth 2%, level 3, +25% bonus AS
        // 0.625 + [0.25 + 0.02 × (3 − 1) × (0.7025 + 0.0175 × (3 − 1))] × 0.7 = 0.82065
        var actual = StatGrowth.AttackSpeedAtLevel(0.625, 0.7, 2, level: 3, bonusAttackSpeedPercent: 25);

        Assert.Equal(0.82065, actual, Tolerance);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(19)]
    public void AttackSpeedAtLevel_LevelOutsideOneToEighteen_Throws(int level)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(
            () => StatGrowth.AttackSpeedAtLevel(0.625, 0.625, 2.5, level));
        Assert.Equal("level", ex.ParamName);
    }
}
