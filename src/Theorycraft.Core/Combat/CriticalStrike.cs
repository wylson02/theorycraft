namespace Theorycraft.Core.Combat;

/// <summary>
/// Critical strikes. Source: https://wiki.leagueoflegends.com/en-us/Critical_strike.
/// Crit chance is a fraction (0.25 = 25%).
/// </summary>
public static class CriticalStrike
{
    /// <summary>
    /// Damage multiplier of a critical strike without bonus crit damage: 200%.
    /// It was 175% from V10.23 and went back to 200% in V26.01; CommunityDragon 16.24 agrees
    /// (critDamageMultiplier: 2 in ezreal.bin.json).
    /// </summary>
    public const double BaseDamageMultiplier = 2.0;

    /// <summary>
    /// Multiplier of one critical strike: base + bonus crit damage (bonuses stack additively).
    /// </summary>
    /// <param name="bonusCritDamage">Sum of the bonus crit damage (0.4 = +40%).</param>
    public static double DamageMultiplier(double bonusCritDamage = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bonusCritDamage);
        return BaseDamageMultiplier + bonusCritDamage;
    }

    /// <summary>Crit chance actually used: capped to [0, 1] ("cannot exceed 100%").</summary>
    public static double EffectiveChance(double critChance) => Math.Clamp(critChance, 0, 1);

    /// <summary>
    /// Average damage multiplier of a basic attack: 1 + chance × (crit multiplier − 1)
    /// (wiki: 1 + chance × (1 + bonus crit damage); 50% crit chance gives 1.5).
    /// The game uses pseudo-random crits, but the long-run average crit rate is the displayed chance.
    /// </summary>
    public static double ExpectedMultiplier(double critChance, double bonusCritDamage = 0) =>
        1 + EffectiveChance(critChance) * (DamageMultiplier(bonusCritDamage) - 1);
}
