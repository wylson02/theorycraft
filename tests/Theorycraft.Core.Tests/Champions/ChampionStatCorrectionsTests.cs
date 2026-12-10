using System.Text.Json;
using Theorycraft.Core.Champions;
using Theorycraft.Core.Tests.Fixtures;

namespace Theorycraft.Core.Tests.Champions;

public class ChampionStatCorrectionsTests
{
    private const string Valid = """
        { "corrections": [ {
            "champion": "Ezreal", "stat": "AttackDamagePerLevel", "value": 3.75,
            "verifiedOnPatch": "16.24.1", "reason": "DDragon gives 0", "source": "wiki"
        } ] }
        """;

    [Fact]
    public void RepositoryFile_IsValid_AndFixesEzreal()
    {
        // data/corrections/champion-stats.json, linked into the test output.
        var corrections = ChampionStatCorrections.Parse(Fixture.Read("Corrections", "champion-stats.json"));

        var ezreal = corrections.For("Ezreal").ToDictionary(c => c.Stat, c => c.Value);
        Assert.Equal(3.75, ezreal[nameof(ChampionBaseStats.AttackDamagePerLevel)]);
        Assert.Equal(0.625, ezreal[nameof(ChampionBaseStats.AttackSpeedRatio)]);
    }

    [Fact]
    public void Parse_ReadsEveryField()
    {
        var correction = Assert.Single(ChampionStatCorrections.Parse(Valid).All);

        Assert.Equal(
            new StatCorrection("Ezreal", "AttackDamagePerLevel", 3.75, "16.24.1", "DDragon gives 0", "wiki"),
            correction);
    }

    [Fact]
    public void For_MatchesChampionIgnoringCase()
    {
        Assert.Single(ChampionStatCorrections.Parse(Valid).For("ezreal"));
        Assert.Empty(ChampionStatCorrections.Parse(Valid).For("Garen"));
    }

    [Fact]
    public void Parse_UnknownStat_Throws()
    {
        var json = Valid.Replace("AttackDamagePerLevel", "AdPerLevel");

        var ex = Assert.Throws<InvalidDataException>(() => ChampionStatCorrections.Parse(json));
        Assert.Contains("AdPerLevel", ex.Message);
    }

    [Fact]
    public void Parse_StatNameIsCaseSensitive()
    {
        Assert.Throws<InvalidDataException>(
            () => ChampionStatCorrections.Parse(Valid.Replace("AttackDamagePerLevel", "attackDamagePerLevel")));
    }

    [Fact]
    public void Parse_UnknownProperty_Throws()
    {
        Assert.Throws<JsonException>(() => ChampionStatCorrections.Parse(Valid.Replace("\"reason\"", "\"comment\"")));
    }

    [Fact]
    public void Parse_MissingProperty_Throws()
    {
        Assert.Throws<JsonException>(
            () => ChampionStatCorrections.Parse(Valid.Replace("\"source\": \"wiki\"", "\"source\": null")));
    }

    [Fact]
    public void Parse_EmptyReason_Throws()
    {
        Assert.Throws<InvalidDataException>(
            () => ChampionStatCorrections.Parse(Valid.Replace("DDragon gives 0", " ")));
    }

    [Fact]
    public void Parse_DuplicateCorrection_Throws()
    {
        const string json = """
            { "corrections": [
                { "champion": "Ezreal", "stat": "Armor", "value": 24, "verifiedOnPatch": "16.24.1", "reason": "r", "source": "s" },
                { "champion": "EZREAL", "stat": "Armor", "value": 25, "verifiedOnPatch": "16.24.1", "reason": "r", "source": "s" }
            ] }
            """;

        Assert.Throws<InvalidDataException>(() => ChampionStatCorrections.Parse(json));
    }
}
