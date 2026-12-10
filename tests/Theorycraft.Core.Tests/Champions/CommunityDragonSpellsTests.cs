using Theorycraft.Core.Champions;
using Theorycraft.Core.Tests.Fixtures;

namespace Theorycraft.Core.Tests.Champions;

/// <summary>Ezreal Q in CommunityDragon 16.24 (wiki V26.23: 20-120 (+130% AD) (+40% AP), 28-40 mana, 5.5-4.5 s).</summary>
public class CommunityDragonSpellsTests
{
    private static readonly string Bin = Fixture.Read("CommunityDragon", "ezreal.16.24.bin.json");

    private static readonly SpellData Q = CommunityDragonSpells.Read(Bin, "Ezreal", "EzrealQAbility/EzrealQ");

    private sealed class FixedStats(double ad, double ap) : ISpellStatSource
    {
        public double Get(SpellStat stat, SpellStatFormula formula) => stat == SpellStat.AttackDamage ? ad : ap;
    }

    [Fact]
    public void Cooldowns_HaveARankZeroEntry_ManaDoesNot()
    {
        // Raw arrays: cooldownTime [5.75, 5.5, ...] (7 entries), mana [28, 31, ...] (6 entries).
        Assert.Equal(7, Q.Cooldowns.Count);
        Assert.Equal(6, Q.ManaCosts.Count);

        Assert.Equal(5.5, Q.Cooldown(1));
        Assert.Equal(28, Q.ManaCost(1));
        Assert.Equal(4.5, Q.Cooldown(5));
        Assert.Equal(40, Q.ManaCost(5));
    }

    [Fact]
    public void DataValues_AreIndexedByRank_AndFloatNoiseIsRemoved()
    {
        Assert.Equal(20, Q.Value("BaseDamage", 1));
        Assert.Equal(1.3, Q.Value("BaseDamageADRatio", 1));   // 1.2999999523162842 in the file
    }

    [Fact]
    public void Calculation_IsEvaluatedFromItsParts()
    {
        // Level 1 Ezreal, 60 AD, 0 AP: 20 + 1.3 × 60 = 98.
        Assert.Equal(98, Q.Calculate("Damage", 1, new FixedStats(60, 0)), 1e-9);
    }

    [Fact]
    public void UnknownRankOrValue_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Q.Cooldown(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Q.ManaCost(7));
        Assert.Throws<KeyNotFoundException>(() => Q.Value("Nope", 1));
        Assert.Throws<KeyNotFoundException>(() => CommunityDragonSpells.Read(Bin, "Ezreal", "EzrealZAbility/EzrealZ"));
    }

    [Fact]
    public void BasicAttack_WindupFromOffset()
    {
        var attack = CommunityDragonSpells.ReadBasicAttack(Bin, "Ezreal");

        Assert.Equal(0.1883865, attack.WindupPercent, 1e-9);
        Assert.Equal(2000, attack.MissileSpeed);
    }
}
