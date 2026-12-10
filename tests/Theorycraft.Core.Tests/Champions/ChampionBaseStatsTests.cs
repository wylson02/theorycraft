using Theorycraft.Core.Champions;
using Theorycraft.Core.Tests.Fixtures;

namespace Theorycraft.Core.Tests.Champions;

/// <summary>
/// Parsing of the "stats" object of championFull.json.
/// Expected values = the raw Data Dragon 16.24.1 excerpt in
/// Fixtures/DataDragon/championFull.Ezreal.16.24.1.json.
/// </summary>
public class ChampionBaseStatsTests
{
    private static readonly string EzrealChampionFull =
        Fixture.Read("DataDragon", "championFull.Ezreal.16.24.1.json");

    [Fact]
    public void FromChampionFull_Ezreal_ReadsAllStats()
    {
        var stats = ChampionBaseStats.FromChampionFull(EzrealChampionFull, "Ezreal");

        var expected = new ChampionBaseStats(
            Health: 600,
            HealthPerLevel: 102,
            HealthRegen: 4,
            HealthRegenPerLevel: 0.65,
            Mana: 375,
            ManaPerLevel: 70,
            ManaRegen: 8.5,
            ManaRegenPerLevel: 1,
            Armor: 24,
            ArmorPerLevel: 4.2,
            MagicResist: 33,
            MagicResistPerLevel: 1.1,
            AttackDamage: 60,
            // Data Dragon 16.24.1 says 0; the wiki says 3.75 (V26.03). We parse what the file says.
            AttackDamagePerLevel: 0,
            AttackSpeed: 0.625,
            AttackSpeedPerLevel: 2.5,
            AttackRange: 550,
            MoveSpeed: 325);

        Assert.Equal(expected, stats);
    }

    [Fact]
    public void FromChampionFull_UnknownChampion_Throws()
    {
        Assert.Throws<KeyNotFoundException>(() => ChampionBaseStats.FromChampionFull(EzrealChampionFull, "Teemo"));
    }

    [Fact]
    public void FromChampionFull_ChampionIdIsCaseSensitive()
    {
        Assert.Throws<KeyNotFoundException>(() => ChampionBaseStats.FromChampionFull(EzrealChampionFull, "ezreal"));
    }

    [Fact]
    public void FromChampionFull_MissingStat_ThrowsInsteadOfDefaultingToZero()
    {
        const string json = """{ "data": { "Ezreal": { "stats": { "hp": 600 } } } }""";

        var ex = Assert.Throws<KeyNotFoundException>(() => ChampionBaseStats.FromChampionFull(json, "Ezreal"));
        Assert.Contains("hpperlevel", ex.Message);
    }
}
