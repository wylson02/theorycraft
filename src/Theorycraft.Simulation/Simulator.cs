using Theorycraft.Core.Champions;
using Theorycraft.Simulation.Crits;
using Theorycraft.Simulation.Events;

namespace Theorycraft.Simulation;

/// <summary>A champion's abilities, as the simulator sees them.</summary>
public interface IChampionKit
{
    /// <summary>Basic attack timing.</summary>
    BasicAttackData BasicAttack { get; }

    /// <summary>Subscribes passives and other permanent effects. Called once per fight.</summary>
    void Attach(CombatSession session);

    /// <summary>True when <paramref name="slot"/> can be cast now (learned, ready, enough mana, champion free).</summary>
    bool CanCast(AbilitySlot slot, CombatSession session);

    /// <summary>Casts <paramref name="slot"/>: spends mana, starts the cooldown, schedules its effects.</summary>
    void Cast(AbilitySlot slot, CombatSession session);
}

/// <summary>Decides what the champion does when it is free.</summary>
public interface IRotation
{
    /// <summary>Called on each step while the champion is free. May cast, attack, or do nothing.</summary>
    void Act(CombatSession session);
}

/// <summary>
/// Casts the first ready ability of <see cref="Priority"/>; otherwise attacks if the attack timer is ready.
/// Abilities are woven between attacks: a cast never waits for the attack timer.
/// </summary>
public sealed class PriorityRotation(params AbilitySlot[] priority) : IRotation
{
    /// <summary>Basic attacks only.</summary>
    public static PriorityRotation AttacksOnly { get; } = new();

    /// <summary>Abilities in order of preference.</summary>
    public IReadOnlyList<AbilitySlot> Priority { get; } = priority;

    /// <inheritdoc />
    public void Act(CombatSession session)
    {
        foreach (var slot in Priority)
        {
            if (session.Kit.CanCast(slot, session))
            {
                session.Kit.Cast(slot, session);
                return;
            }
        }

        if (session.CanAttack)
        {
            session.StartAttack();
        }
    }
}

/// <summary>Outcome of a fight.</summary>
/// <param name="TimeOfKill">When the target died, or null if it survived.</param>
/// <param name="Duration">Simulated time.</param>
/// <param name="TotalDamage">Damage dealt after mitigation (the last hit is capped by the remaining health).</param>
/// <param name="DamageBySource">Damage after mitigation per source (not capped).</param>
/// <param name="Events">Every event, in order.</param>
public sealed record SimulationResult(
    double? TimeOfKill,
    double Duration,
    double TotalDamage,
    IReadOnlyDictionary<string, double> DamageBySource,
    IReadOnlyList<SimulationEvent> Events)
{
    /// <summary>Damage per second over the simulated time.</summary>
    public double DamagePerSecond => Duration > 0 ? TotalDamage / Duration : 0;

    /// <summary>Events of one type.</summary>
    public IEnumerable<SimulationEvent> OfType(SimulationEventType type) => Events.Where(e => e.Type == type);
}

/// <summary>Runs a fight with a fixed-step loop.</summary>
public static class Simulator
{
    /// <summary>
    /// Simulates <paramref name="scenario"/>. <paramref name="configure"/> lets item effects subscribe
    /// to the events before the fight starts.
    /// </summary>
    public static SimulationResult Run(
        SimulationScenario scenario,
        IChampionKit kit,
        IRotation rotation,
        ICritModel? critModel = null,
        SimulationOptions? options = null,
        Action<CombatSession>? configure = null)
    {
        options ??= SimulationOptions.Default;
        var session = new CombatSession(scenario, kit, critModel ?? ExpectedValueCritModel.Instance, options);
        kit.Attach(session);
        configure?.Invoke(session);

        var steps = (long)Math.Ceiling(scenario.MaxDuration * options.TickRate);
        for (long step = 0; step <= steps && !session.TargetDead; step++)
        {
            var time = (double)step / options.TickRate;
            session.RunScheduledUntil(time);
            if (session.TargetDead)
            {
                break;
            }

            if (session.IsFree)
            {
                rotation.Act(session);
            }

            session.Regenerate(options.TickDuration);
        }

        var duration = session.TimeOfKill ?? scenario.MaxDuration;
        return new SimulationResult(
            session.TimeOfKill,
            duration,
            scenario.Target.MaxHealth - session.TargetHealth,
            session.DamageBySource,
            session.Log);
    }
}
