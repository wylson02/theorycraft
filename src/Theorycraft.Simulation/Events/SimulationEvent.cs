using Theorycraft.Core.Combat;

namespace Theorycraft.Simulation.Events;

/// <summary>Events of a fight. Item and champion effects subscribe to them.</summary>
public enum SimulationEventType
{
    /// <summary>on_attack: an attack is launched (end of windup). Also fired by Ezreal's Q on hit ("applies on-attack effects").</summary>
    Attack,

    /// <summary>on_hit: on-hit effects are applied (basic attack lands, or an ability that applies on-hit, like Ezreal's Q).</summary>
    Hit,

    /// <summary>on_ability_cast: an ability is cast (start of its cast time).</summary>
    AbilityCast,

    /// <summary>on_ability_hit: an ability hits the target.</summary>
    AbilityHit,

    /// <summary>on_damage_dealt: damage was dealt, after mitigation (<see cref="SimulationEvent.Amount"/>).</summary>
    DamageDealt,

    /// <summary>on_crit: an attack critically struck, with <see cref="SimulationEvent.Weight"/> = how much (see ICritModel).</summary>
    Crit,

    /// <summary>on_kill: the target died.</summary>
    Kill,

    /// <summary>on_target_hp_below: the target went below a health threshold (<see cref="SimulationEvent.Amount"/> = threshold).</summary>
    TargetHealthBelow,
}

/// <summary>Where a hit or damage comes from.</summary>
public enum DamageOrigin
{
    /// <summary>A basic attack.</summary>
    BasicAttack,

    /// <summary>A champion ability.</summary>
    Ability,

    /// <summary>An on-hit effect.</summary>
    OnHit,

    /// <summary>An item or rune effect.</summary>
    Item,
}

/// <summary>Something that happened in the fight.</summary>
/// <param name="Type">Kind of event.</param>
/// <param name="Time">Exact game time, in seconds.</param>
/// <param name="Source">What caused it ("BasicAttack", "Q", "W", item name...).</param>
/// <param name="Origin">Basic attack, ability, on-hit or item.</param>
/// <param name="Amount">Damage after mitigation, or health threshold, depending on <paramref name="Type"/>.</param>
/// <param name="DamageType">Damage type for <see cref="SimulationEventType.DamageDealt"/>.</param>
/// <param name="Weight">1, or the crit weight for <see cref="SimulationEventType.Crit"/>.</param>
public sealed record SimulationEvent(
    SimulationEventType Type,
    double Time,
    string Source,
    DamageOrigin Origin,
    double Amount = 0,
    DamageType? DamageType = null,
    double Weight = 1);
