using Theorycraft.Core.Champions;

namespace Theorycraft.Simulation.Tests;

/// <summary>
/// Spell numbers read from CommunityDragon 16.24, checked against https://wiki.leagueoflegends.com/en-us/Ezreal (V26.23).
/// Formulas are evaluated with a stat source so that each ratio is checked separately.
/// </summary>
public class EzrealDataTests
{
    private const double Tolerance = 1e-9;

    private sealed class Stats(double totalAd, double bonusAd, double ap) : ISpellStatSource
    {
        public double Get(SpellStat stat, SpellStatFormula formula) => (stat, formula) switch
        {
            (SpellStat.AttackDamage, SpellStatFormula.Total) => totalAd,
            (SpellStat.AttackDamage, SpellStatFormula.Bonus) => bonusAd,
            (SpellStat.AttackDamage, SpellStatFormula.Base) => totalAd - bonusAd,
            (SpellStat.AbilityPower, _) => ap,
            _ => throw new ArgumentOutOfRangeException(nameof(stat)),
        };
    }

    private static readonly EzrealDataProbe Data = new();

    private sealed class EzrealDataProbe
    {
        public SpellData Q { get; } = EzrealFixture.Data.Q;
        public SpellData W { get; } = EzrealFixture.Data.W;
        public SpellData E { get; } = EzrealFixture.Data.E;
        public SpellData R { get; } = EzrealFixture.Data.R;
    }

    [Theory]
    [InlineData(1, 20.0)]
    [InlineData(5, 120.0)]
    public void Q_BaseDamage(int rank, double expected)
    {
        Assert.Equal(expected, Data.Q.Calculate("Damage", rank, new Stats(0, 0, 0)), Tolerance);
    }

    [Fact]
    public void Q_Ratios_130PercentAd_40PercentAp()
    {
        // 120 + 1.3 × 100 + 0.4 × 50 = 270
        Assert.Equal(270, Data.Q.Calculate("Damage", 5, new Stats(totalAd: 100, bonusAd: 0, ap: 50)), Tolerance);
    }

    [Fact]
    public void Q_CostsCooldownsAndRefund()
    {
        Assert.Equal([28.0, 31, 34, 37, 40], Enumerable.Range(1, 5).Select(Data.Q.ManaCost));
        Assert.Equal([5.5, 5.25, 5, 4.75, 4.5], Enumerable.Range(1, 5).Select(Data.Q.Cooldown));
        Assert.Equal(1.5, Data.Q.Value("CDRefund", 1));
        Assert.Equal(0.25, Data.Q.CastTime);
        Assert.Equal(2000, Data.Q.MissileSpeed);
    }

    [Fact]
    public void W_Uses115PercentBonusAd_NotTotal()
    {
        // 300 + 1.15 × 50 bonus AD (total AD 150 ignored) + 1.0 × 0 AP = 357.5
        Assert.Equal(357.5, Data.W.Calculate("Damage", 5, new Stats(totalAd: 150, bonusAd: 50, ap: 0)), Tolerance);
        Assert.Equal(1700, Data.W.MissileSpeed);
        Assert.Equal(4, Data.W.Value("DetonationTimeout", 1));
        Assert.Equal(60, Data.W.Value("ManaReturn", 1));
    }

    [Fact]
    public void E_Damage()
    {
        // 280 + 0.6 × 50 + 0.75 × 100 = 385
        Assert.Equal(385, Data.E.Calculate("Damage", 5, new Stats(150, 50, 100)), Tolerance);
        Assert.Equal([26.0, 23, 20, 17, 14], Enumerable.Range(1, 5).Select(Data.E.Cooldown));
    }

    [Fact]
    public void R_Damage()
    {
        // 850 + 1.1 × 100 + 1.2 × 100 = 1080
        Assert.Equal(1080, Data.R.Calculate("Damage", 3, new Stats(200, 100, 100)), Tolerance);
        Assert.Equal([120.0, 105, 90], Enumerable.Range(1, 3).Select(Data.R.Cooldown));
        Assert.Equal(1, Data.R.CastTime);
    }

    [Fact]
    public void Passive_TenPercentPerStack_FiveStacks_SixSeconds()
    {
        var passive = EzrealFixture.Data.Passive;

        Assert.Equal(0.1, passive.Value("AttackSpeedPerStack", 1));
        Assert.Equal(5, passive.Value("MaxStacks", 1));
        Assert.Equal(6, passive.Value("StackDuration", 1));
    }

    [Fact]
    public void BasicAttack_Windup18Point839Percent()
    {
        // 0.3 + (−0.1116135) = 0.1883865 → wiki: 18.839%
        Assert.Equal(0.18839, EzrealFixture.Data.BasicAttack.WindupPercent, 1e-5);
        Assert.Equal(2000, EzrealFixture.Data.BasicAttack.MissileSpeed);
    }
}
