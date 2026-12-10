using Theorycraft.Core.Champions;
using Theorycraft.Core.Tests.Fixtures;

namespace Theorycraft.Core.Tests.Champions;

/// <summary>
/// Fixtures: CommunityDragon 16.24 character bins (Fixtures/CommunityDragon). Ezreal is the full file;
/// the others keep only their CharacterRecords/Root object.
/// Ezreal reference (https://wiki.leagueoflegends.com/en-us/Ezreal): HP 600 (+102), HP5 4 (+0.65),
/// mana 375 (+70), MP5 8.5 (+1), armor 24 (+4.2), MR 33 (+1.1), AD 60 (+3.75), AS 0.625 (+2.5%),
/// AS ratio 0.625, range 550, MS 325.
/// </summary>
public class CommunityDragonChampionStatsTests
{
    private static ChampionBaseStats Read(string champion, string file) =>
        CommunityDragonChampionStats.FromCharacterBin(Fixture.Read("CommunityDragon", file), champion);

    [Fact]
    public void FromCharacterBin_Ezreal_MatchesWiki()
    {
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
            AttackDamagePerLevel: 3.75,     // Data Dragon 16.24.1 says 0
            AttackSpeed: 0.625,
            AttackSpeedPerLevel: 2.5,
            AttackRange: 550,
            MoveSpeed: 325,
            AttackSpeedRatio: 0.625);       // absent from Data Dragon

        Assert.Equal(expected, Read("Ezreal", "ezreal.16.24.bin.json"));
    }

    [Fact]
    public void FromCharacterBin_Garen_ManalessAndMissingFieldsAreZero()
    {
        var garen = Read("Garen", "garen.16.24.root.bin.json");

        Assert.Equal(0, garen.Mana);
        Assert.Equal(0, garen.ManaPerLevel);        // field absent from the bin
        Assert.Equal(0, garen.ManaRegenPerLevel);   // field absent from the bin
        Assert.Equal(8, garen.HealthRegen);         // 1.6 per second × 5
        Assert.Equal(1.55, garen.MagicResistPerLevel);
        Assert.Equal(3.65, garen.AttackSpeedPerLevel);
    }

    [Fact]
    public void FromCharacterBin_Jhin_NoAttackSpeedGrowthAndZeroRatio()
    {
        var jhin = Read("Jhin", "jhin.16.24.root.bin.json");

        Assert.Equal(0, jhin.AttackSpeedPerLevel);  // field absent from the bin
        Assert.Equal(0, jhin.AttackSpeedRatio);     // bonus AS does not raise Jhin's AS
    }

    [Fact]
    public void FromCharacterBin_Volibear_RatioDiffersFromBaseAttackSpeed()
    {
        // Same values as the wiki's worked example (base 0.625, ratio 0.7), see AttackSpeedGrowthTests.
        var volibear = Read("Volibear", "volibear.16.24.root.bin.json");

        Assert.Equal(0.625, volibear.AttackSpeed);
        Assert.Equal(0.7, volibear.AttackSpeedRatio);
    }

    [Fact]
    public void FromCharacterBin_Annie_RatioIsNotTheBaseAttackSpeed()
    {
        // Why the ratio is never guessed from the base AS.
        var annie = Read("Annie", "annie.16.24.root.bin.json");

        Assert.Equal(0.61, annie.AttackSpeed);
        Assert.Equal(0.625, annie.AttackSpeedRatio);
    }

    [Fact]
    public void FromCharacterBin_ReadsUnhashedResourceNames()
    {
        const string json = """
            { "Characters/Test/CharacterRecords/Root": {
                "baseHPModifiable": { "baseValue": 500 },
                "baseArmorModifiable": { "baseValue": 30 },
                "baseMR": { "baseValue": 30 },
                "baseDamageModifiable": { "baseValue": 60 },
                "attackSpeedModifiable": { "baseValue": 0.625 },
                "attackSpeedRatioModifiable": { "baseValue": 0.625 },
                "attackRangeModifiable": { "baseValue": 125 },
                "baseMoveSpeedModifiable": { "baseValue": 340 },
                "primaryAbilityResource": {
                    "arBaseModifiable": { "baseValue": 300 },
                    "arRegenPerLevelModifiable": { "baseValue": 0.2 }
                }
            } }
            """;

        var stats = CommunityDragonChampionStats.FromCharacterBin(json, "Test");

        Assert.Equal(300, stats.Mana);
        Assert.Equal(1, stats.ManaRegenPerLevel);   // 0.2 per second × 5
        Assert.Equal(0, stats.HealthPerLevel);
    }

    [Fact]
    public void FromCharacterBin_MissingRequiredStat_Throws()
    {
        const string json = """{ "Characters/Test/CharacterRecords/Root": { "baseHPModifiable": { "baseValue": 500 } } }""";

        var ex = Assert.Throws<KeyNotFoundException>(() => CommunityDragonChampionStats.FromCharacterBin(json, "Test"));
        Assert.Contains("baseArmorModifiable", ex.Message);
    }

    [Fact]
    public void FromCharacterBin_OtherChampion_Throws()
    {
        Assert.Throws<KeyNotFoundException>(() => Read("Teemo", "ezreal.16.24.bin.json"));
    }

    [Fact]
    public void FromBundle_ReadsTheRightChampion()
    {
        var bundle = $$"""
            { "Ezreal": {{Fixture.Read("CommunityDragon", "ezreal.16.24.bin.json")}},
              "Garen": {{Fixture.Read("CommunityDragon", "garen.16.24.root.bin.json")}} }
            """;

        Assert.Equal(60, CommunityDragonChampionStats.FromBundle(bundle, "Ezreal").AttackDamage);
        Assert.Equal(69, CommunityDragonChampionStats.FromBundle(bundle, "Garen").AttackDamage);
        Assert.Throws<KeyNotFoundException>(() => CommunityDragonChampionStats.FromBundle(bundle, "Annie"));
    }
}
