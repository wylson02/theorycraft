namespace Theorycraft.Core.Combat;

/// <summary>The three damage types of the game.</summary>
public enum DamageType
{
    /// <summary>Reduced by armor.</summary>
    Physical,

    /// <summary>Reduced by magic resistance.</summary>
    Magic,

    /// <summary>Ignores resistances.</summary>
    True,
}

/// <summary>The defensive side of a damage calculation.</summary>
/// <param name="Armor">Target armor, base and bonus.</param>
/// <param name="MagicResist">Target magic resistance, base and bonus.</param>
public sealed record DefenderResistances(Resistance Armor, Resistance MagicResist);

/// <summary>The attacker's reductions and penetrations, per resistance.</summary>
public sealed record AttackerShred(ResistanceShred Armor, ResistanceShred MagicResist)
{
    /// <summary>No reduction, no penetration.</summary>
    public static AttackerShred None { get; } = new(ResistanceShred.None, ResistanceShred.None);
}

/// <summary>Turns raw damage into damage taken.</summary>
public static class DamageCalculator
{
    /// <summary>Damage taken by the defender from <paramref name="rawDamage"/> of type <paramref name="type"/>.</summary>
    public static double DamageTaken(double rawDamage, DamageType type, DefenderResistances defender, AttackerShred attacker)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(rawDamage);

        return type switch
        {
            DamageType.Physical => Mitigation.Mitigate(rawDamage, Mitigation.EffectiveResistance(defender.Armor, attacker.Armor)),
            DamageType.Magic => Mitigation.Mitigate(rawDamage, Mitigation.EffectiveResistance(defender.MagicResist, attacker.MagicResist)),
            DamageType.True => rawDamage,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown damage type."),
        };
    }
}
