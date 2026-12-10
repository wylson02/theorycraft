using System.Text.Json;

namespace Theorycraft.Core.Champions;

/// <summary>
/// Numbers of one spell, read from a CommunityDragon character bin ("mSpell" object).
/// Beware, the arrays are not indexed the same way in the game files:
/// "cooldownTime" and "DataValues" have 7 entries starting at an unused rank 0 (Q: 5.75, 5.5, ...),
/// while "mana" has 6 entries starting at rank 1 (Q: 28, 31, ...). The accessors below hide this.
/// </summary>
/// <param name="CastTime">"spellCastTime": seconds during which the caster is locked.</param>
/// <param name="Cooldowns">"cooldownTime", per rank.</param>
/// <param name="ManaCosts">"mana", per rank, starting at rank 1.</param>
/// <param name="MissileSpeed">Speed of the missile ("mMissileSpec" or "missileSpeed"), 0 when the spell has none.</param>
/// <param name="DataValues">"DataValues": named per-rank numbers ("BaseDamage", "CDRefund"...).</param>
/// <param name="Calculations">"mSpellCalculations": named formulas ("Damage"...).</param>
public sealed record SpellData(
    double CastTime,
    IReadOnlyList<double> Cooldowns,
    IReadOnlyList<double> ManaCosts,
    double MissileSpeed,
    IReadOnlyDictionary<string, IReadOnlyList<double>> DataValues,
    IReadOnlyDictionary<string, SpellCalculation> Calculations)
{
    /// <summary>Formula <paramref name="name"/> evaluated at <paramref name="rank"/>.</summary>
    /// <exception cref="KeyNotFoundException">Unknown formula.</exception>
    public double Calculate(string name, int rank, ISpellStatSource stats) =>
        Calculations.TryGetValue(name, out var calculation)
            ? calculation.Evaluate(this, rank, stats)
            : throw new KeyNotFoundException($"Spell calculation '{name}' not found.");

    /// <summary>Cooldown at <paramref name="rank"/> (1-based).</summary>
    public double Cooldown(int rank) => AtRank(Cooldowns, rank, "cooldownTime");

    /// <summary>Mana cost at <paramref name="rank"/> (1-based). "mana" has no rank 0 entry.</summary>
    public double ManaCost(int rank)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rank, 1);
        return rank - 1 < ManaCosts.Count
            ? ManaCosts[rank - 1]
            : throw new ArgumentOutOfRangeException(nameof(rank), rank, $"No rank {rank} for 'mana'.");
    }

    /// <summary>Data value <paramref name="name"/> at <paramref name="rank"/> (1-based).</summary>
    /// <exception cref="KeyNotFoundException">Unknown data value.</exception>
    public double Value(string name, int rank) =>
        DataValues.TryGetValue(name, out var values)
            ? AtRank(values, rank, name)
            : throw new KeyNotFoundException($"Spell data value '{name}' not found.");

    private static double AtRank(IReadOnlyList<double> values, int rank, string name)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rank, 1);
        return rank < values.Count
            ? values[rank]
            : throw new ArgumentOutOfRangeException(nameof(rank), rank, $"No rank {rank} for '{name}'.");
    }
}

/// <summary>Basic attack timing of a champion.</summary>
/// <param name="WindupPercent">Fraction of the attack time spent before the attack is launched.</param>
/// <param name="MissileSpeed">Speed of the attack missile (0 for melee).</param>
public sealed record BasicAttackData(double WindupPercent, double MissileSpeed)
{
    /// <summary>
    /// Windup of a champion without offset: 30% of the attack time. The character record stores an
    /// offset: Ezreal's −0.11161 gives the 18.839% windup shown on the wiki.
    /// </summary>
    public const double DefaultWindupPercent = 0.3;
}

/// <summary>Reads spell numbers from a CommunityDragon character bin.</summary>
/// <remarks>Values are rounded back from 32-bit floats, like <see cref="CommunityDragonChampionStats"/>.</remarks>
public static class CommunityDragonSpells
{
    /// <summary>Reads "Characters/{championId}/Spells/{spellPath}" (e.g. "EzrealQAbility/EzrealQ").</summary>
    /// <exception cref="KeyNotFoundException">The spell or its "mSpell" object is missing.</exception>
    public static SpellData Read(string binJson, string championId, string spellPath)
    {
        using var document = JsonDocument.Parse(binJson);
        var spell = FindEntry(document.RootElement, $"Characters/{championId}/Spells/{spellPath}")
            .GetProperty("mSpell");

        return new SpellData(
            CastTime: Number(spell, "spellCastTime"),
            Cooldowns: Numbers(spell, "cooldownTime"),
            ManaCosts: Numbers(spell, "mana"),
            MissileSpeed: MissileSpeed(spell),
            DataValues: ReadDataValues(spell),
            Calculations: ReadCalculations(spell));
    }

    /// <summary>
    /// Windup and missile speed of the champion's basic attack: windup = 30% + "mAttackDelayCastOffsetPercent"
    /// of the character record; missile speed from the attack spell ("mAttackName").
    /// </summary>
    public static BasicAttackData ReadBasicAttack(string binJson, string championId)
    {
        using var document = JsonDocument.Parse(binJson);
        var root = FindEntry(document.RootElement, $"Characters/{championId}/CharacterRecords/Root");
        var basicAttack = root.GetProperty("basicAttack");

        var offset = basicAttack.TryGetProperty("mAttackDelayCastOffsetPercent", out var o) ? o.GetDouble() : 0;
        var attackName = basicAttack.GetProperty("mAttackName").GetString()
            ?? throw new KeyNotFoundException("Basic attack without name.");

        var attackSpell = FindEntry(document.RootElement, $"Characters/{championId}/Spells/{attackName}").GetProperty("mSpell");

        return new BasicAttackData(
            WindupPercent: (double)((decimal)BasicAttackData.DefaultWindupPercent + (decimal)(float)offset),
            MissileSpeed: MissileSpeed(attackSpell));
    }

    private static JsonElement FindEntry(JsonElement bin, string key)
    {
        foreach (var entry in bin.EnumerateObject())
        {
            if (string.Equals(entry.Name, key, StringComparison.OrdinalIgnoreCase))
            {
                return entry.Value;
            }
        }

        throw new KeyNotFoundException($"'{key}' not found in CommunityDragon bin.");
    }

    private static double MissileSpeed(JsonElement spell)
    {
        if (spell.TryGetProperty("mMissileSpec", out var spec)
            && spec.TryGetProperty("movementComponent", out var movement)
            && movement.TryGetProperty("mSpeed", out var speed))
        {
            return Clean(speed.GetDouble());
        }

        return spell.TryGetProperty("missileSpeed", out var legacy) ? Clean(legacy.GetDouble()) : 0;
    }

    private static Dictionary<string, IReadOnlyList<double>> ReadDataValues(JsonElement spell)
    {
        var values = new Dictionary<string, IReadOnlyList<double>>(StringComparer.Ordinal);
        if (!spell.TryGetProperty("DataValues", out var dataValues))
        {
            return values;
        }

        foreach (var dataValue in dataValues.EnumerateArray())
        {
            if (dataValue.TryGetProperty("name", out var name) && name.GetString() is { } key
                && dataValue.TryGetProperty("values", out var array))
            {
                values[key] = array.EnumerateArray().Select(v => Clean(v.GetDouble())).ToArray();
            }
        }

        return values;
    }

    private static Dictionary<string, SpellCalculation> ReadCalculations(JsonElement spell)
    {
        var calculations = new Dictionary<string, SpellCalculation>(StringComparer.Ordinal);
        if (!spell.TryGetProperty("mSpellCalculations", out var all))
        {
            return calculations;
        }

        foreach (var entry in all.EnumerateObject())
        {
            // Only plain "GameCalculation" formulas are supported; others are skipped and fail on use.
            if (!entry.Value.TryGetProperty("mFormulaParts", out var parts))
            {
                continue;
            }

            calculations[entry.Name] = new SpellCalculation(
                entry.Name,
                parts.EnumerateArray().Select(part => ReadPart(entry.Name, part)).ToArray());
        }

        return calculations;
    }

    private static SpellCalculationPart ReadPart(string calculation, JsonElement part)
    {
        var type = part.GetProperty("__type").GetString();
        var dataValue = part.TryGetProperty("mDataValue", out var dv) ? dv.GetString() : null;
        var coefficient = part.TryGetProperty("mCoefficient", out var c) ? Clean(c.GetDouble()) : 0;

        return type switch
        {
            "NamedDataValueCalculationPart" => new SpellCalculationPart(dataValue, 0, null, SpellStatFormula.Total),
            "StatByNamedDataValueCalculationPart" or "StatByCoefficientCalculationPart" =>
                new SpellCalculationPart(dataValue, coefficient, ReadStat(calculation, part), ReadFormula(calculation, part)),
            _ => throw new NotSupportedException($"Spell calculation '{calculation}': part type '{type}' is not supported."),
        };
    }

    private static SpellStat ReadStat(string calculation, JsonElement part)
    {
        var code = part.TryGetProperty("mStat", out var s) ? s.GetInt32() : 0;
        return Enum.IsDefined((SpellStat)code)
            ? (SpellStat)code
            : throw new NotSupportedException($"Spell calculation '{calculation}': stat code {code} is not mapped.");
    }

    private static SpellStatFormula ReadFormula(string calculation, JsonElement part)
    {
        var code = part.TryGetProperty("mStatFormula", out var f) ? f.GetInt32() : 0;
        return Enum.IsDefined((SpellStatFormula)code)
            ? (SpellStatFormula)code
            : throw new NotSupportedException($"Spell calculation '{calculation}': stat formula {code} is not mapped.");
    }

    private static double Number(JsonElement owner, string property) =>
        owner.TryGetProperty(property, out var value) ? Clean(value.GetDouble()) : 0;

    private static double[] Numbers(JsonElement owner, string property) =>
        owner.TryGetProperty(property, out var value)
            ? value.EnumerateArray().Select(v => Clean(v.GetDouble())).ToArray()
            : [];

    private static double Clean(double value) => (double)(decimal)(float)value;
}
