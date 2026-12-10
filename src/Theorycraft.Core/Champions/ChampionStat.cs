namespace Theorycraft.Core.Champions;

/// <summary>
/// Reads and replaces a <see cref="ChampionBaseStats"/> property by its name, so that corrections
/// and source comparisons can refer to stats as data ("AttackDamagePerLevel").
/// </summary>
public static class ChampionStat
{
    private sealed record Accessor(
        Func<ChampionBaseStats, double?> Get,
        Func<ChampionBaseStats, double, ChampionBaseStats> With);

    private static readonly Dictionary<string, Accessor> Accessors = new(StringComparer.Ordinal)
    {
        [nameof(ChampionBaseStats.Health)] = new(s => s.Health, (s, v) => s with { Health = v }),
        [nameof(ChampionBaseStats.HealthPerLevel)] = new(s => s.HealthPerLevel, (s, v) => s with { HealthPerLevel = v }),
        [nameof(ChampionBaseStats.HealthRegen)] = new(s => s.HealthRegen, (s, v) => s with { HealthRegen = v }),
        [nameof(ChampionBaseStats.HealthRegenPerLevel)] = new(s => s.HealthRegenPerLevel, (s, v) => s with { HealthRegenPerLevel = v }),
        [nameof(ChampionBaseStats.Mana)] = new(s => s.Mana, (s, v) => s with { Mana = v }),
        [nameof(ChampionBaseStats.ManaPerLevel)] = new(s => s.ManaPerLevel, (s, v) => s with { ManaPerLevel = v }),
        [nameof(ChampionBaseStats.ManaRegen)] = new(s => s.ManaRegen, (s, v) => s with { ManaRegen = v }),
        [nameof(ChampionBaseStats.ManaRegenPerLevel)] = new(s => s.ManaRegenPerLevel, (s, v) => s with { ManaRegenPerLevel = v }),
        [nameof(ChampionBaseStats.Armor)] = new(s => s.Armor, (s, v) => s with { Armor = v }),
        [nameof(ChampionBaseStats.ArmorPerLevel)] = new(s => s.ArmorPerLevel, (s, v) => s with { ArmorPerLevel = v }),
        [nameof(ChampionBaseStats.MagicResist)] = new(s => s.MagicResist, (s, v) => s with { MagicResist = v }),
        [nameof(ChampionBaseStats.MagicResistPerLevel)] = new(s => s.MagicResistPerLevel, (s, v) => s with { MagicResistPerLevel = v }),
        [nameof(ChampionBaseStats.AttackDamage)] = new(s => s.AttackDamage, (s, v) => s with { AttackDamage = v }),
        [nameof(ChampionBaseStats.AttackDamagePerLevel)] = new(s => s.AttackDamagePerLevel, (s, v) => s with { AttackDamagePerLevel = v }),
        [nameof(ChampionBaseStats.AttackSpeed)] = new(s => s.AttackSpeed, (s, v) => s with { AttackSpeed = v }),
        [nameof(ChampionBaseStats.AttackSpeedPerLevel)] = new(s => s.AttackSpeedPerLevel, (s, v) => s with { AttackSpeedPerLevel = v }),
        [nameof(ChampionBaseStats.AttackRange)] = new(s => s.AttackRange, (s, v) => s with { AttackRange = v }),
        [nameof(ChampionBaseStats.MoveSpeed)] = new(s => s.MoveSpeed, (s, v) => s with { MoveSpeed = v }),
        [nameof(ChampionBaseStats.AttackSpeedRatio)] = new(s => s.AttackSpeedRatio, (s, v) => s with { AttackSpeedRatio = v }),
    };

    /// <summary>Every stat name, in declaration order.</summary>
    public static IReadOnlyCollection<string> Names => Accessors.Keys;

    /// <summary>True when <paramref name="name"/> is a <see cref="ChampionBaseStats"/> property (case-sensitive).</summary>
    public static bool IsKnown(string name) => Accessors.ContainsKey(name);

    /// <summary>Value of the stat; null only for <see cref="ChampionBaseStats.AttackSpeedRatio"/> when unknown.</summary>
    /// <exception cref="KeyNotFoundException">Unknown stat name.</exception>
    public static double? Get(ChampionBaseStats stats, string name) => Find(name).Get(stats);

    /// <summary>Copy of <paramref name="stats"/> with the stat replaced by <paramref name="value"/>.</summary>
    /// <exception cref="KeyNotFoundException">Unknown stat name.</exception>
    public static ChampionBaseStats With(ChampionBaseStats stats, string name, double value) => Find(name).With(stats, value);

    private static Accessor Find(string name) =>
        Accessors.TryGetValue(name, out var accessor)
            ? accessor
            : throw new KeyNotFoundException($"Unknown champion stat '{name}'.");
}
