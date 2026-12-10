using Theorycraft.Core.Champions;
using Theorycraft.Simulation.Ezreal;

namespace Theorycraft.Simulation.Tests;

/// <summary>Ezreal from the real CommunityDragon 16.24 bin, resolved with the repository's corrections.</summary>
internal static class EzrealFixture
{
    private static readonly string Bin =
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "ezreal.16.24.bin.json"));

    public static readonly EzrealData Data = EzrealData.FromCharacterBin(Bin);

    public static readonly ResolvedChampionStats Stats = ChampionStatsResolver.Resolve(
        "Ezreal",
        CommunityDragonChampionStats.FromCharacterBin(Bin, "Ezreal"),
        dataDragon: null,
        ChampionStatCorrections.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "champion-stats.json"))));

    public static ChampionCombatStats AtLevel(int level, BonusStats? bonus = null) =>
        new(Stats, level, bonus ?? BonusStats.None);

    /// <summary>Training dummy without resistances, with a lot of health.</summary>
    public static TargetDummy Dummy(double health = 100_000, double armor = 0, double magicResist = 0) =>
        new(health, new(armor), new(magicResist));

    public static SimulationScenario Scenario(
        ChampionCombatStats attacker, AbilityRanks? ranks = null, TargetDummy? target = null, double duration = 10) =>
        new(attacker, ranks ?? new AbilityRanks(0, 0, 0, 0), target ?? Dummy(), Distance: 550, MaxDuration: duration);
}
