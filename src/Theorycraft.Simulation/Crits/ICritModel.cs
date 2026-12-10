using Theorycraft.Core.Combat;

namespace Theorycraft.Simulation.Crits;

/// <summary>Result of a crit check for one attack.</summary>
/// <param name="DamageMultiplier">Multiplier applied to the attack damage.</param>
/// <param name="CritWeight">
/// How much of a critical strike happened: 0 or 1 for a random model, the crit chance for the
/// expected-value model. "On crit" effects are scaled by this weight.
/// </param>
public readonly record struct CritOutcome(double DamageMultiplier, double CritWeight);

/// <summary>
/// How critical strikes are resolved. Injected into the simulator so that the model can change
/// (expected value now, seeded Monte-Carlo later) without touching the rest of the engine.
/// </summary>
public interface ICritModel
{
    /// <summary>Resolves one attack that can crit.</summary>
    /// <param name="critChance">Crit chance (fraction, not capped yet).</param>
    /// <param name="bonusCritDamage">Bonus crit damage (fraction).</param>
    CritOutcome Resolve(double critChance, double bonusCritDamage);
}

/// <summary>
/// Every attack deals its average damage: 1 + chance × (crit multiplier − 1). Deterministic,
/// so two builds are compared without luck. "On crit" effects get the crit chance as weight.
/// </summary>
public sealed class ExpectedValueCritModel : ICritModel
{
    /// <summary>Shared instance (the model has no state).</summary>
    public static ExpectedValueCritModel Instance { get; } = new();

    /// <inheritdoc />
    public CritOutcome Resolve(double critChance, double bonusCritDamage) =>
        new(CriticalStrike.ExpectedMultiplier(critChance, bonusCritDamage), CriticalStrike.EffectiveChance(critChance));
}
