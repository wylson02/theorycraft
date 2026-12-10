using Theorycraft.Core.Combat;

namespace Theorycraft.Core.Tests.Combat;

/// <summary>Every expected value is a worked example of the wiki (Armor, Armor penetration, Magic penetration).</summary>
public class MitigationTests
{
    private const double Tolerance = 1e-9;

    [Theory]
    [InlineData(0, 1000.0)]
    [InlineData(25, 800.0)]         // "1000 ÷ 1.25 = 800"
    [InlineData(100, 500.0)]        // "1000 ÷ 2 = 500"
    [InlineData(200, 1000.0 / 3)]   // "1000 ÷ 3 = 333.3"
    public void Mitigate_PositiveResistance(double resistance, double expected)
    {
        Assert.Equal(expected, Mitigation.Mitigate(1000, resistance), Tolerance);
    }

    [Theory]
    [InlineData(-100, 1.5)]          // 2 − 100/200: "66.67%" effective health
    [InlineData(-12, 2 - 100.0 / 112)]
    public void DamageMultiplier_NegativeResistanceAmplifiesDamage(double resistance, double expected)
    {
        Assert.Equal(expected, Mitigation.DamageMultiplier(resistance), Tolerance);
    }

    [Fact]
    public void DamageMultiplier_IsContinuousAtZero_AndCappedAtTwo()
    {
        Assert.Equal(1, Mitigation.DamageMultiplier(-1e-12), 1e-9);
        Assert.True(Mitigation.DamageMultiplier(-1e9) < 2);
    }

    [Fact]
    public void EffectiveHealth_SixtyArmor_Takes1600ToKill1000Health()
    {
        Assert.Equal(1600, Mitigation.EffectiveHealth(1000, 60), Tolerance);
    }

    [Fact]
    public void EffectiveHealth_MinusHundred_IsTwoThirds()
    {
        Assert.Equal(1000.0 * 2 / 3, Mitigation.EffectiveHealth(1000, -100), Tolerance);
    }

    // --- Each step alone -------------------------------------------------------------------------

    [Fact]
    public void FlatReduction_IsSplitProportionally()
    {
        // 15 reduction on 20 base / 40 bonus: base −5, bonus −10 → 45.
        Assert.Equal(45, Mitigation.EffectiveResistance(new(20, 40), new(FlatReduction: 15)), Tolerance);
    }

    [Fact]
    public void FlatReduction_CanGoBelowZero()
    {
        Assert.Equal(-15, Mitigation.EffectiveResistance(new(10), new(FlatReduction: 25)), Tolerance);
    }

    [Fact]
    public void PercentReduction()
    {
        Assert.Equal(42, Mitigation.EffectiveResistance(new(20, 40), new(PercentReduction: 0.3)), Tolerance);
    }

    [Theory]
    [InlineData(200, 120.0)]    // 40% of 200 = 80 removed
    [InlineData(50, 30.0)]      // 40% of 50 = 20 removed
    public void PercentReduction_FortyPercent(double armor, double expected)
    {
        Assert.Equal(expected, Mitigation.EffectiveResistance(new(armor), new(PercentReduction: 0.4)), Tolerance);
    }

    [Fact]
    public void PercentPenetration()
    {
        Assert.Equal(42, Mitigation.EffectiveResistance(new(20, 40), new(PercentPenetration: 0.3)), Tolerance);
    }

    [Fact]
    public void PercentBonusPenetration_OnlyHitsBonus()
    {
        // 20 + 40 × 0.7 = 48
        Assert.Equal(48, Mitigation.EffectiveResistance(new(20, 40), new(PercentBonusPenetration: 0.3)), Tolerance);
    }

    [Fact]
    public void PercentAndBonusPenetration_AreMultiplicative()
    {
        // 20 × 0.9 + 40 × 0.7 × 0.9 = 43.2
        var shred = new ResistanceShred(PercentPenetration: 0.1, PercentBonusPenetration: 0.3);

        Assert.Equal(43.2, Mitigation.EffectiveResistance(new(20, 40), shred), Tolerance);
    }

    [Fact]
    public void Lethality_IsFlat()
    {
        Assert.Equal(10, Mitigation.EffectiveResistance(new(30), new(FlatPenetration: 20)), Tolerance);
    }

    [Fact]
    public void FlatPenetration_CannotGoBelowZero()
    {
        Assert.Equal(0, Mitigation.EffectiveResistance(new(30), new(FlatPenetration: 50)), Tolerance);
    }

    [Fact]
    public void Stacking_TwentyThenThirtyPercent_IsFortyFour()
    {
        Assert.Equal(0.44, Stacking.Multiplicative(0.2, 0.3), Tolerance);
        Assert.Equal(0, Stacking.Multiplicative(), Tolerance);
    }

    // --- Full worked examples (order of operations) ----------------------------------------------

    private static readonly ResistanceShred ArmorExample = new(
        FlatReduction: 30, PercentReduction: 0.3, PercentBonusPenetration: 0.45, FlatPenetration: 10);

    [Fact]
    public void ArmorExample_TargetA_300Armor_Gives122Point3()
    {
        // 300 → 270 (90/180) → 189 (63/126) → 132.3 (63/69.3) → 122.3
        Assert.Equal(122.3, Mitigation.EffectiveResistance(new(100, 200), ArmorExample), Tolerance);
    }

    [Fact]
    public void ArmorExample_TargetB_18Armor_StopsAtMinus12()
    {
        // 18 → −12 after the flat reduction; percent and flat penetration are then ignored.
        Assert.Equal(-12, Mitigation.EffectiveResistance(new(18), ArmorExample), Tolerance);
    }

    private static readonly ResistanceShred MagicExample = new(
        FlatReduction: 20, PercentReduction: 0.3, PercentPenetration: 0.35, FlatPenetration: 10);

    [Fact]
    public void MagicExample_TargetA_80MagicResist_Gives17Point3()
    {
        // 80 → 60 → 42 → 27.3 → 17.3
        Assert.Equal(17.3, Mitigation.EffectiveResistance(new(80), MagicExample), Tolerance);
    }

    [Fact]
    public void MagicExample_TargetB_18MagicResist_StopsAtMinus2()
    {
        Assert.Equal(-2, Mitigation.EffectiveResistance(new(18), MagicExample), Tolerance);
    }

    [Fact]
    public void OrderMatters_PenetrationBeforeLethality()
    {
        // 100 armor, 30% pen and 20 lethality: (100 × 0.7) − 20 = 50, not (100 − 20) × 0.7 = 56.
        var shred = new ResistanceShred(PercentPenetration: 0.3, FlatPenetration: 20);

        Assert.Equal(50, Mitigation.EffectiveResistance(new(100), shred), Tolerance);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void PercentOutsideZeroToOne_Throws(double percent)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Mitigation.EffectiveResistance(new(100), new(PercentPenetration: percent)));
    }
}
