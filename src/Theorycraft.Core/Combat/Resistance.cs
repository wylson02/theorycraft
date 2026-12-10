namespace Theorycraft.Core.Combat;

/// <summary>
/// A target's armor or magic resistance, split into base and bonus parts: some penetration effects
/// only apply to the bonus part, so the split must be kept until the end of the calculation.
/// </summary>
/// <param name="Base">Base resistance (champion stats at its level).</param>
/// <param name="Bonus">Bonus resistance (items, runes, buffs).</param>
public readonly record struct Resistance(double Base, double Bonus = 0)
{
    /// <summary>Base + bonus.</summary>
    public double Total => Base + Bonus;
}

/// <summary>
/// Everything that lowers the resistance used in a damage calculation, for one damage type.
/// Percentages are fractions (0.3 = 30%); combine several sources with <see cref="Stacking.Multiplicative"/>.
/// </summary>
/// <param name="FlatReduction">Flat armor/MR reduction. Lowers the target's real resistance and can make it negative.</param>
/// <param name="PercentReduction">Percent armor/MR reduction (fraction).</param>
/// <param name="PercentPenetration">Percent armor/magic penetration (fraction), applies to base and bonus.</param>
/// <param name="PercentBonusPenetration">Percent bonus armor penetration (fraction), applies to bonus resistance only.</param>
/// <param name="FlatPenetration">Flat penetration: lethality for armor (1:1 since V14.1), flat magic penetration for MR.</param>
public sealed record ResistanceShred(
    double FlatReduction = 0,
    double PercentReduction = 0,
    double PercentPenetration = 0,
    double PercentBonusPenetration = 0,
    double FlatPenetration = 0)
{
    /// <summary>No reduction, no penetration.</summary>
    public static ResistanceShred None { get; } = new();
}

/// <summary>How several sources of the same percent effect combine.</summary>
public static class Stacking
{
    /// <summary>
    /// 1 − Π(1 − pᵢ): 20% then 30% reduction gives 44%, not 50% (wiki, Armor penetration).
    /// Used for percent reduction and percent penetration.
    /// </summary>
    public static double Multiplicative(params ReadOnlySpan<double> fractions)
    {
        double remaining = 1;
        foreach (var fraction in fractions)
        {
            Percent.ThrowIfNotFraction(fraction);
            remaining *= 1 - fraction;
        }

        return 1 - remaining;
    }
}

internal static class Percent
{
    public static void ThrowIfNotFraction(double value, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(value))] string? paramName = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 0, paramName);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 1, paramName);
    }
}
