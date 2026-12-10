using Theorycraft.Core.Champions;
using Theorycraft.Core.Stats;
using Theorycraft.Core.Tests.Fixtures;

namespace Theorycraft.Core.Tests.Champions;

/// <summary>Real 16.24 data for Ezreal, from both sources, with the repository's corrections file.</summary>
public class ChampionStatsResolverTests
{
    private static readonly ChampionBaseStats DataDragon = ChampionBaseStats.FromChampionFull(
        Fixture.Read("DataDragon", "championFull.Ezreal.16.24.1.json"), "Ezreal");

    private static readonly ChampionBaseStats CommunityDragon = CommunityDragonChampionStats.FromCharacterBin(
        Fixture.Read("CommunityDragon", "ezreal.16.24.bin.json"), "Ezreal");

    private static readonly ChampionStatCorrections Corrections =
        ChampionStatCorrections.Parse(Fixture.Read("Corrections", "champion-stats.json"));

    [Fact]
    public void CommunityDragon_IsTheMainSource_AndCorrectionsAreRedundant()
    {
        var resolved = ChampionStatsResolver.Resolve("Ezreal", CommunityDragon, DataDragon, Corrections);

        Assert.Equal(ChampionStatsSource.CommunityDragon, resolved.Source);
        Assert.Equal(CommunityDragon, resolved.Stats);
        Assert.Equal(2, resolved.Corrections.Count);
        Assert.All(resolved.Corrections, c => Assert.True(c.IsRedundant));
    }

    [Fact]
    public void DataDragonFallback_IsFixedByCorrections()
    {
        var resolved = ChampionStatsResolver.Resolve("Ezreal", communityDragon: null, DataDragon, Corrections);

        Assert.Equal(ChampionStatsSource.DataDragon, resolved.Source);
        Assert.Equal(3.75, resolved.Stats.AttackDamagePerLevel);
        Assert.Equal(0.625, resolved.AttackSpeedRatio);
        Assert.All(resolved.Corrections, c => Assert.False(c.IsRedundant));

        var adFix = resolved.Corrections.Single(c => c.Correction.Stat == nameof(ChampionBaseStats.AttackDamagePerLevel));
        Assert.Equal(0, adFix.PreviousValue);
    }

    [Fact]
    public void BothPaths_GiveTheSameStats()
    {
        var fromCommunityDragon = ChampionStatsResolver.Resolve("Ezreal", CommunityDragon, null, Corrections);
        var fromDataDragon = ChampionStatsResolver.Resolve("Ezreal", null, DataDragon, Corrections);

        Assert.Equal(fromCommunityDragon.Stats, fromDataDragon.Stats);
    }

    [Fact]
    public void ResolvedEzreal_AttackDamageAtLevel18_MatchesWiki()
    {
        // Wiki: 60 + 3.75 × 17 = 123.75. With raw Data Dragon (0 per level) it would stay at 60.
        var stats = ChampionStatsResolver.Resolve("Ezreal", null, DataDragon, Corrections).Stats;

        Assert.Equal(123.75, StatGrowth.StatAtLevel(stats.AttackDamage, stats.AttackDamagePerLevel, 18), 1e-9);
    }

    [Fact]
    public void Discrepancies_FindTheDataDragonError()
    {
        var resolved = ChampionStatsResolver.Resolve("Ezreal", CommunityDragon, DataDragon, Corrections);

        // The AS ratio is missing from Data Dragon: a gap, not reported as a disagreement.
        var discrepancy = Assert.Single(resolved.Discrepancies);
        Assert.Equal(new SourceDiscrepancy(nameof(ChampionBaseStats.AttackDamagePerLevel), 0, 3.75), discrepancy);
    }

    [Fact]
    public void DataDragonWithoutRatioCorrection_Throws()
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => ChampionStatsResolver.Resolve("Ezreal", null, DataDragon, ChampionStatCorrections.None));
        Assert.Contains("AttackSpeedRatio", ex.Message);
    }

    [Fact]
    public void NoSource_Throws()
    {
        Assert.Throws<ArgumentException>(
            () => ChampionStatsResolver.Resolve("Ezreal", null, null, ChampionStatCorrections.None));
    }
}

public class ChampionStatTests
{
    private static readonly ChampionBaseStats Stats = new(
        600, 102, 4, 0.65, 375, 70, 8.5, 1, 24, 4.2, 33, 1.1, 60, 0, 0.625, 2.5, 550, 325);

    [Fact]
    public void Names_CoverEveryProperty()
    {
        var properties = typeof(ChampionBaseStats).GetProperties()
            .Where(p => p.PropertyType == typeof(double) || p.PropertyType == typeof(double?))
            .Select(p => p.Name);

        Assert.Equal(properties.Order(), ChampionStat.Names.Order());
    }

    [Fact]
    public void With_ReplacesOnlyThatStat()
    {
        var corrected = ChampionStat.With(Stats, "AttackDamagePerLevel", 3.75);

        Assert.Equal(Stats with { AttackDamagePerLevel = 3.75 }, corrected);
        Assert.Equal(3.75, ChampionStat.Get(corrected, "AttackDamagePerLevel"));
    }

    [Fact]
    public void Get_UnknownStat_Throws()
    {
        Assert.Throws<KeyNotFoundException>(() => ChampionStat.Get(Stats, "Lethality"));
    }
}
