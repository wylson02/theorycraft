using System.Text.Json;

namespace Theorycraft.Core.Champions;

/// <summary>
/// Base statistics of a champion at level 1 and their per-level growth.
/// Units follow Data Dragon's championFull.json ("stats" object), whatever the source.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><see cref="AttackSpeedPerLevel"/> is a percentage (2.5 means +2.5% bonus AS per level).</item>
/// <item>Regeneration values are per 5 seconds.</item>
/// <item><see cref="AttackSpeedRatio"/> is null when the source does not publish it (Data Dragon):
/// it is not always equal to the base attack speed (Annie: 0.61 base, 0.625 ratio), so it is never guessed.</item>
/// </list>
/// </remarks>
public sealed record ChampionBaseStats(
    double Health,
    double HealthPerLevel,
    double HealthRegen,
    double HealthRegenPerLevel,
    double Mana,
    double ManaPerLevel,
    double ManaRegen,
    double ManaRegenPerLevel,
    double Armor,
    double ArmorPerLevel,
    double MagicResist,
    double MagicResistPerLevel,
    double AttackDamage,
    double AttackDamagePerLevel,
    double AttackSpeed,
    double AttackSpeedPerLevel,
    double AttackRange,
    double MoveSpeed,
    double? AttackSpeedRatio = null)
{
    /// <summary>
    /// Reads the base stats of <paramref name="championId"/> from a championFull.json document.
    /// </summary>
    /// <param name="championFullJson">Content of Data Dragon's championFull.json (or champion/{id}.json).</param>
    /// <param name="championId">Data Dragon id, case-sensitive (e.g. "Ezreal", "MonkeyKing").</param>
    /// <exception cref="KeyNotFoundException">The champion, or one of its stats, is not in the document.</exception>
    public static ChampionBaseStats FromChampionFull(string championFullJson, string championId)
    {
        using var document = JsonDocument.Parse(championFullJson);

        if (!document.RootElement.GetProperty("data").TryGetProperty(championId, out var champion))
        {
            throw new KeyNotFoundException($"Champion '{championId}' not found in championFull.json.");
        }

        var stats = champion.GetProperty("stats");

        double Read(string key) =>
            stats.TryGetProperty(key, out var value)
                ? value.GetDouble()
                : throw new KeyNotFoundException($"Stat '{key}' missing for champion '{championId}'.");

        return new ChampionBaseStats(
            Health: Read("hp"),
            HealthPerLevel: Read("hpperlevel"),
            HealthRegen: Read("hpregen"),
            HealthRegenPerLevel: Read("hpregenperlevel"),
            Mana: Read("mp"),
            ManaPerLevel: Read("mpperlevel"),
            ManaRegen: Read("mpregen"),
            ManaRegenPerLevel: Read("mpregenperlevel"),
            Armor: Read("armor"),
            ArmorPerLevel: Read("armorperlevel"),
            MagicResist: Read("spellblock"),
            MagicResistPerLevel: Read("spellblockperlevel"),
            AttackDamage: Read("attackdamage"),
            AttackDamagePerLevel: Read("attackdamageperlevel"),
            AttackSpeed: Read("attackspeed"),
            AttackSpeedPerLevel: Read("attackspeedperlevel"),
            AttackRange: Read("attackrange"),
            MoveSpeed: Read("movespeed"));
    }
}
