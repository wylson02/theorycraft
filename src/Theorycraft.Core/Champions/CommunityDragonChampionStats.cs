using System.Text.Json;

namespace Theorycraft.Core.Champions;

/// <summary>
/// Reads champion base stats from CommunityDragon's character bin
/// (game/data/characters/{id}/{id}.bin.json): the values the game client actually uses.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Stats live in the "Characters/{Id}/CharacterRecords/Root" object, each as
/// <c>{ "baseValue": x, "__type": "ModifiableFloat" }</c>.</item>
/// <item>The game stores 32-bit floats (4.2 becomes 4.199999809265137): values are rounded back
/// to the float's shortest decimal form (4.2).</item>
/// <item>Bin files omit fields equal to their default: a missing per-level, regeneration or
/// resource field means 0 (Garen has no mana, Jhin no attack speed growth). The fields every
/// champion must have (base HP, AD, armor, MR, AS, AS ratio, range, move speed) are required.</item>
/// <item>Regeneration is stored per second; it is converted to per 5 seconds (Data Dragon unit).</item>
/// <item>Some resource field names are hashed in the dump. They were identified with the FNV-1a hash
/// of the lowercase name: {726ee5cd} = arBaseModifiable, {6216bf7b} = arPerLevelModifiable,
/// {c4ab3550} = arBaseStaticRegenModifiable, {3a509002} = arRegenPerLevelModifiable.</item>
/// </list>
/// </remarks>
public static class CommunityDragonChampionStats
{
    private const string BaseResource = "arBaseModifiable";
    private const string ResourcePerLevel = "arPerLevelModifiable";
    private const string BaseResourceRegen = "arBaseStaticRegenModifiable";
    private const string ResourceRegenPerLevel = "arRegenPerLevelModifiable";

    /// <summary>Hashed names of the resource fields, as they appear in CommunityDragon's dump.</summary>
    private static readonly Dictionary<string, string> HashedNames = new()
    {
        [BaseResource] = "{726ee5cd}",
        [ResourcePerLevel] = "{6216bf7b}",
        [BaseResourceRegen] = "{c4ab3550}",
        [ResourceRegenPerLevel] = "{3a509002}",
    };

    /// <summary>Reads the stats of <paramref name="championId"/> from its character bin.</summary>
    /// <param name="binJson">Content of {id}.bin.json.</param>
    /// <param name="championId">Data Dragon champion id (e.g. "Ezreal"). Matched case-insensitively.</param>
    /// <exception cref="KeyNotFoundException">No character record for the champion, or a required stat is missing.</exception>
    public static ChampionBaseStats FromCharacterBin(string binJson, string championId)
    {
        using var document = JsonDocument.Parse(binJson);
        return FromCharacterBin(document.RootElement, championId);
    }

    /// <summary>
    /// Reads the stats of <paramref name="championId"/> from a bundle of character bins,
    /// <c>{ "Ezreal": { ...Ezreal bin... }, "Garen": { ... } }</c>, as stored by the ingestion.
    /// </summary>
    /// <exception cref="KeyNotFoundException">The champion is not in the bundle, or its bin is incomplete.</exception>
    public static ChampionBaseStats FromBundle(string bundleJson, string championId)
    {
        using var document = JsonDocument.Parse(bundleJson);

        if (!document.RootElement.TryGetProperty(championId, out var bin))
        {
            throw new KeyNotFoundException($"Champion '{championId}' not found in the CommunityDragon bundle.");
        }

        return FromCharacterBin(bin, championId);
    }

    private static ChampionBaseStats FromCharacterBin(JsonElement bin, string championId)
    {
        var record = FindRootRecord(bin, championId);
        var resource = record.TryGetProperty("primaryAbilityResource", out var r) ? r : (JsonElement?)null;

        double Required(string field) =>
            ReadModifiable(record, field)
            ?? throw new KeyNotFoundException($"Stat '{field}' missing for champion '{championId}' in CommunityDragon.");

        double Optional(string field) => ReadModifiable(record, field) ?? 0;

        double Resource(string field) =>
            resource is { } res
                ? ReadModifiable(res, field) ?? ReadModifiable(res, HashedNames[field]) ?? 0
                : 0;

        return new ChampionBaseStats(
            Health: Required("baseHPModifiable"),
            HealthPerLevel: Optional("hpPerLevelModifiable"),
            HealthRegen: PerFiveSeconds(Optional("baseStaticHPRegenModifiable")),
            HealthRegenPerLevel: PerFiveSeconds(Optional("hpRegenPerLevelModifiable")),
            Mana: Resource(BaseResource),
            ManaPerLevel: Resource(ResourcePerLevel),
            ManaRegen: PerFiveSeconds(Resource(BaseResourceRegen)),
            ManaRegenPerLevel: PerFiveSeconds(Resource(ResourceRegenPerLevel)),
            Armor: Required("baseArmorModifiable"),
            ArmorPerLevel: Optional("armorPerLevelModifiable"),
            MagicResist: Required("baseMR"),
            MagicResistPerLevel: Optional("mrPerLevel"),
            AttackDamage: Required("baseDamageModifiable"),
            AttackDamagePerLevel: Optional("damagePerLevelModifiable"),
            AttackSpeed: Required("attackSpeedModifiable"),
            AttackSpeedPerLevel: Optional("attackSpeedPerLevelModifiable"),
            AttackRange: Required("attackRangeModifiable"),
            MoveSpeed: Required("baseMoveSpeedModifiable"),
            AttackSpeedRatio: Required("attackSpeedRatioModifiable"));
    }

    private static JsonElement FindRootRecord(JsonElement bin, string championId)
    {
        var key = $"Characters/{championId}/CharacterRecords/Root";

        foreach (var entry in bin.EnumerateObject())
        {
            if (string.Equals(entry.Name, key, StringComparison.OrdinalIgnoreCase))
            {
                return entry.Value;
            }
        }

        throw new KeyNotFoundException($"No CharacterRecords/Root for champion '{championId}' in CommunityDragon bin.");
    }

    private static double? ReadModifiable(JsonElement owner, string field) =>
        owner.TryGetProperty(field, out var value) && value.TryGetProperty("baseValue", out var baseValue)
            ? FromFloat32(baseValue.GetDouble())
            : null;

    /// <summary>4.199999809265137 → 4.2: the shortest decimal that gives back the same 32-bit float.</summary>
    private static double FromFloat32(double value) => (double)(decimal)(float)value;

    /// <summary>Per second → per 5 seconds, in decimal so that 0.13 × 5 is exactly 0.65.</summary>
    private static double PerFiveSeconds(double perSecond) => (double)((decimal)perSecond * 5);
}
