namespace Theorycraft.Core.Combat;

/// <summary>
/// Damage mitigation by armor and magic resistance.
/// Sources: https://wiki.leagueoflegends.com/en-us/Armor, /Armor_penetration, /Magic_penetration.
/// The same rules apply to armor (physical damage) and magic resistance (magic damage).
/// </summary>
public static class Mitigation
{
    /// <summary>
    /// Fraction of the damage that goes through a resistance <paramref name="resistance"/>:
    /// 100 / (100 + R) when R ≥ 0, and 2 − 100 / (100 − R) when R &lt; 0
    /// (negative resistance amplifies damage, up to ×2).
    /// </summary>
    public static double DamageMultiplier(double resistance) =>
        resistance >= 0
            ? 100 / (100 + resistance)
            : 2 - 100 / (100 - resistance);

    /// <summary>Damage left after the resistance.</summary>
    public static double Mitigate(double rawDamage, double resistance) => rawDamage * DamageMultiplier(resistance);

    /// <summary>Raw damage needed to deal <paramref name="health"/> damage through <paramref name="resistance"/>.</summary>
    public static double EffectiveHealth(double health, double resistance) => health / DamageMultiplier(resistance);

    /// <summary>
    /// Resistance used in the damage calculation, after the attacker's reductions and penetrations,
    /// applied in the wiki's order:
    /// <list type="number">
    /// <item>flat reduction: split proportionally between base and bonus; can go below 0;</item>
    /// <item>percent reduction;</item>
    /// <item>percent penetration (base and bonus), and percent bonus penetration (bonus only);</item>
    /// <item>flat penetration (lethality): cannot go below 0.</item>
    /// </list>
    /// Steps 2 to 4 are skipped when the resistance is already 0 or less.
    /// </summary>
    /// <remarks>
    /// The wiki says both that flat reduction is "distributed proportionally" and that it affects
    /// "the bonus amount first". Its worked examples are proportional (15 on 20 base / 40 bonus
    /// gives 15 / 30): we follow the examples.
    /// </remarks>
    public static double EffectiveResistance(Resistance target, ResistanceShred shred)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(shred.FlatReduction, nameof(shred.FlatReduction));
        ArgumentOutOfRangeException.ThrowIfNegative(shred.FlatPenetration, nameof(shred.FlatPenetration));
        Percent.ThrowIfNotFraction(shred.PercentReduction);
        Percent.ThrowIfNotFraction(shred.PercentPenetration);
        Percent.ThrowIfNotFraction(shred.PercentBonusPenetration);

        var (baseValue, bonus) = (target.Base, target.Bonus);

        // 1. Flat reduction, proportional to each part.
        if (shred.FlatReduction > 0)
        {
            var total = baseValue + bonus;
            if (total > 0 && baseValue >= 0 && bonus >= 0)
            {
                baseValue -= shred.FlatReduction * baseValue / total;
                bonus -= shred.FlatReduction * bonus / total;
            }
            else
            {
                baseValue -= shred.FlatReduction;
            }
        }

        if (baseValue + bonus <= 0)
        {
            return baseValue + bonus;
        }

        // 2. Percent reduction.
        baseValue *= 1 - shred.PercentReduction;
        bonus *= 1 - shred.PercentReduction;

        // 3. Percent penetration, then bonus-only penetration (multiplicative with each other).
        baseValue *= 1 - shred.PercentPenetration;
        bonus *= (1 - shred.PercentPenetration) * (1 - shred.PercentBonusPenetration);

        // 4. Flat penetration, floored at 0.
        return Math.Max(0, baseValue + bonus - shred.FlatPenetration);
    }
}
