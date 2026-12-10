namespace Theorycraft.Core.Champions;

/// <summary>
/// Stat referenced by a spell formula ("mStat" in the game files).
/// Only the codes observed and verified against the wiki are mapped; any other code fails loudly.
/// </summary>
public enum SpellStat
{
    /// <summary>mStat absent or 0 (Ezreal Q "BaseDamageAPRatio": 40% AP on the wiki).</summary>
    AbilityPower = 0,

    /// <summary>mStat 2 (Ezreal Q "BaseDamageADRatio": 130% AD on the wiki).</summary>
    AttackDamage = 2,
}

/// <summary>Which part of the stat a formula uses ("mStatFormula").</summary>
public enum SpellStatFormula
{
    /// <summary>mStatFormula absent or 0.</summary>
    Total = 0,

    /// <summary>mStatFormula 1.</summary>
    Base = 1,

    /// <summary>mStatFormula 2 (Ezreal W: 115% bonus AD on the wiki).</summary>
    Bonus = 2,
}

/// <summary>Gives the caster's stats to a spell formula.</summary>
public interface ISpellStatSource
{
    /// <summary>Value of <paramref name="stat"/> (total, base or bonus part).</summary>
    double Get(SpellStat stat, SpellStatFormula formula);
}

/// <summary>One term of a spell formula.</summary>
/// <param name="DataValue">Named data value used as amount or ratio, or null.</param>
/// <param name="Coefficient">Fixed ratio ("mCoefficient"), used when <paramref name="DataValue"/> is null.</param>
/// <param name="Stat">Stat multiplied by the ratio, or null for a flat amount.</param>
/// <param name="Formula">Total, base or bonus part of <paramref name="Stat"/>.</param>
public sealed record SpellCalculationPart(string? DataValue, double Coefficient, SpellStat? Stat, SpellStatFormula Formula);

/// <summary>
/// A spell formula ("mSpellCalculations" entry), e.g. Ezreal Q "Damage":
/// BaseDamage + BaseDamageADRatio × AD + BaseDamageAPRatio × AP.
/// </summary>
public sealed record SpellCalculation(string Name, IReadOnlyList<SpellCalculationPart> Parts)
{
    /// <summary>Value of the formula at <paramref name="rank"/> for a caster with <paramref name="stats"/>.</summary>
    public double Evaluate(SpellData spell, int rank, ISpellStatSource stats) =>
        Parts.Sum(part =>
        {
            var amount = part.DataValue is null ? part.Coefficient : spell.Value(part.DataValue, rank);
            return part.Stat is { } stat ? amount * stats.Get(stat, part.Formula) : amount;
        });
}
