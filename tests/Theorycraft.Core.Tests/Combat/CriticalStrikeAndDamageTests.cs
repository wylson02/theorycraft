using Theorycraft.Core.Combat;

namespace Theorycraft.Core.Tests.Combat;

/// <summary>Wiki, Critical strike: base crit damage 200% (since V26.01), average multiplier 1 + chance × (1 + bonus).</summary>
public class CriticalStrikeTests
{
    private const double Tolerance = 1e-9;

    [Fact]
    public void DamageMultiplier_Base_Is200Percent()
    {
        Assert.Equal(2.0, CriticalStrike.DamageMultiplier(), Tolerance);
    }

    [Fact]
    public void DamageMultiplier_BonusesStackAdditively()
    {
        Assert.Equal(2.4, CriticalStrike.DamageMultiplier(0.25 + 0.15), Tolerance);
    }

    [Fact]
    public void ExpectedMultiplier_FiftyPercentChance_IsOnePointFive()
    {
        // Wiki: "50% crit with base crit damage gives 150%".
        Assert.Equal(1.5, CriticalStrike.ExpectedMultiplier(0.5), Tolerance);
    }

    [Theory]
    [InlineData(0, 1.0)]
    [InlineData(1, 2.0)]
    [InlineData(1.4, 2.0)]      // crit chance cannot exceed 100%
    [InlineData(-0.2, 1.0)]
    public void ExpectedMultiplier_ChanceIsCapped(double chance, double expected)
    {
        Assert.Equal(expected, CriticalStrike.ExpectedMultiplier(chance), Tolerance);
    }

    [Fact]
    public void ExpectedMultiplier_WithBonusCritDamage()
    {
        // 1 + 0.6 × (2.4 − 1) = 1.84
        Assert.Equal(1.84, CriticalStrike.ExpectedMultiplier(0.6, 0.4), Tolerance);
    }
}

public class DamageCalculatorTests
{
    private const double Tolerance = 1e-9;

    private static readonly DefenderResistances Target = new(Armor: new(100), MagicResist: new(25));

    [Fact]
    public void Physical_UsesArmor()
    {
        Assert.Equal(500, DamageCalculator.DamageTaken(1000, DamageType.Physical, Target, AttackerShred.None), Tolerance);
    }

    [Fact]
    public void Magic_UsesMagicResist()
    {
        Assert.Equal(800, DamageCalculator.DamageTaken(1000, DamageType.Magic, Target, AttackerShred.None), Tolerance);
    }

    [Fact]
    public void True_IgnoresResistancesAndShred()
    {
        var shred = new AttackerShred(new(FlatPenetration: 50), new(FlatPenetration: 50));

        Assert.Equal(1000, DamageCalculator.DamageTaken(1000, DamageType.True, Target, shred), Tolerance);
    }

    [Fact]
    public void ArmorShred_DoesNotAffectMagicDamage()
    {
        var armorOnly = new AttackerShred(new(FlatPenetration: 100), ResistanceShred.None);

        Assert.Equal(0.5 * 1000, DamageCalculator.DamageTaken(1000, DamageType.Physical, Target, AttackerShred.None), Tolerance);
        Assert.Equal(1000, DamageCalculator.DamageTaken(1000, DamageType.Physical, Target, armorOnly), Tolerance);
        Assert.Equal(800, DamageCalculator.DamageTaken(1000, DamageType.Magic, Target, armorOnly), Tolerance);
    }

    [Fact]
    public void CritThroughArmor_IsMultiplierTimesMitigation()
    {
        // 100 AD crit (×2) on 100 armor: 200 × 0.5 = 100.
        var raw = 100 * CriticalStrike.DamageMultiplier();

        Assert.Equal(100, DamageCalculator.DamageTaken(raw, DamageType.Physical, Target, AttackerShred.None), Tolerance);
    }
}
