using Theorycraft.Core.Combat;
using Theorycraft.Simulation.Crits;
using Theorycraft.Simulation.Events;

namespace Theorycraft.Simulation;

/// <summary>
/// State of one fight, and the operations champion kits and item effects use:
/// schedule something later, deal damage, apply on-hit effects, change attack speed, cooldowns, mana.
/// </summary>
/// <remarks>
/// Time model: the loop advances by fixed steps (<see cref="SimulationOptions.TickRate"/>). Decisions
/// (attack, cast) are taken on step boundaries, like the game server. Scheduled actions (windup end,
/// projectile arrival, buff expiry) keep their <b>exact</b> time: they run during the first step that
/// reaches it, with <see cref="Now"/> set to the exact time, so delays do not accumulate rounding errors.
/// </remarks>
public sealed class CombatSession
{
    private readonly PriorityQueue<ScheduledAction, (double Time, long Order)> _scheduled = new();
    private readonly Dictionary<AbilitySlot, double> _cooldownReadyAt = [];
    private readonly Dictionary<string, double> _temporaryAttackSpeed = [];
    private readonly Dictionary<string, double> _damageBySource = [];
    private readonly HashSet<double> _crossedThresholds = [];
    private readonly List<SimulationEvent> _log = [];
    private long _order;

    internal CombatSession(SimulationScenario scenario, IChampionKit kit, ICritModel critModel, SimulationOptions options)
    {
        Scenario = scenario;
        Kit = kit;
        Crit = critModel;
        Options = options;
        TargetHealth = scenario.Target.MaxHealth;
        Mana = scenario.Attacker.MaxMana;
    }

    /// <summary>
    /// Tolerance on time comparisons: 3 × 1.6 is 4.800000000000001 in floating point, and must not
    /// push an attack ready "at 4.8" to the next step.
    /// </summary>
    public const double TimeEpsilon = 1e-9;

    private sealed record ScheduledAction(string Label, Action Run);

    /// <summary>What is simulated.</summary>
    public SimulationScenario Scenario { get; }

    /// <summary>Champion stats.</summary>
    public ChampionCombatStats Attacker => Scenario.Attacker;

    /// <summary>The champion's abilities.</summary>
    public IChampionKit Kit { get; }

    /// <summary>Crit model.</summary>
    public ICritModel Crit { get; }

    /// <summary>Engine settings.</summary>
    public SimulationOptions Options { get; }

    /// <summary>Events of the fight; effects subscribe here.</summary>
    public EventBus Events { get; } = new();

    /// <summary>Current game time (exact time while a scheduled action runs).</summary>
    public double Now { get; private set; }

    /// <summary>Target's current health.</summary>
    public double TargetHealth { get; private set; }

    /// <summary>Champion's current mana.</summary>
    public double Mana { get; private set; }

    /// <summary>True once the target is dead.</summary>
    public bool TargetDead { get; private set; }

    /// <summary>Time of death of the target, or null.</summary>
    public double? TimeOfKill { get; private set; }

    /// <summary>The champion cannot act before this time (attack windup, cast time).</summary>
    public double BusyUntil { get; private set; }

    /// <summary>Next basic attack can start at this time.</summary>
    public double AttackReadyAt { get; private set; }

    /// <summary>Every event, in order.</summary>
    public IReadOnlyList<SimulationEvent> Log => _log;

    /// <summary>Damage after mitigation, per source.</summary>
    public IReadOnlyDictionary<string, double> DamageBySource => _damageBySource;

    /// <summary>Current attack speed, with temporary bonuses.</summary>
    public double AttackSpeed => Attacker.AttackSpeed(_temporaryAttackSpeed.Values.Sum());

    // --- Scheduling ------------------------------------------------------------------------------

    /// <summary>Runs <paramref name="action"/> at time <paramref name="at"/> (not before <see cref="Now"/>).</summary>
    public void Schedule(double at, string label, Action action) =>
        _scheduled.Enqueue(new ScheduledAction(label, action), (Math.Max(at, Now), _order++));

    /// <summary>Time for a projectile of <paramref name="speed"/> to reach the target (0 for instant).</summary>
    public double TravelTime(double speed) => speed > 0 ? Scenario.Distance / speed : 0;

    /// <summary>The champion is locked until <see cref="Now"/> + <paramref name="duration"/>.</summary>
    public void Lock(double duration) => BusyUntil = Math.Max(BusyUntil, Now + duration);

    // --- Attack speed, cooldowns, mana -------------------------------------------------------------

    /// <summary>Sets a temporary bonus attack speed (fraction); 0 removes it.</summary>
    public void SetTemporaryAttackSpeed(string source, double fraction)
    {
        if (fraction == 0)
        {
            _temporaryAttackSpeed.Remove(source);
        }
        else
        {
            _temporaryAttackSpeed[source] = fraction;
        }
    }

    /// <summary>True when <paramref name="slot"/> is off cooldown.</summary>
    public bool IsReady(AbilitySlot slot) => Now + TimeEpsilon >= CooldownReadyAt(slot);

    /// <summary>Time at which <paramref name="slot"/> comes back.</summary>
    public double CooldownReadyAt(AbilitySlot slot) => _cooldownReadyAt.GetValueOrDefault(slot);

    /// <summary>Puts <paramref name="slot"/> on cooldown (ability haste applied).</summary>
    public void StartCooldown(AbilitySlot slot, double baseCooldown) =>
        _cooldownReadyAt[slot] = Now + Attacker.CooldownAfterHaste(baseCooldown);

    /// <summary>Reduces the remaining cooldown of every ability by <paramref name="seconds"/>.</summary>
    public void ReduceCooldowns(double seconds)
    {
        foreach (var slot in _cooldownReadyAt.Keys.ToArray())
        {
            _cooldownReadyAt[slot] = Math.Max(Now, _cooldownReadyAt[slot] - seconds);
        }
    }

    /// <summary>Spends <paramref name="amount"/> mana; false (and nothing spent) if not enough.</summary>
    public bool TrySpendMana(double amount)
    {
        if (Mana < amount)
        {
            return false;
        }

        Mana -= amount;
        return true;
    }

    /// <summary>Restores mana, up to the maximum.</summary>
    public void RestoreMana(double amount) => Mana = Math.Min(Attacker.MaxMana, Mana + amount);

    // --- Events and damage -----------------------------------------------------------------------

    /// <summary>Logs <paramref name="simulationEvent"/> and calls its subscribers.</summary>
    public void Raise(SimulationEvent simulationEvent)
    {
        _log.Add(simulationEvent);
        Events.Publish(simulationEvent, this);
    }

    /// <summary>Shortcut for <see cref="Raise(SimulationEvent)"/> at <see cref="Now"/>.</summary>
    public void Raise(SimulationEventType type, string source, DamageOrigin origin, double amount = 0, double weight = 1) =>
        Raise(new SimulationEvent(type, Now, source, origin, amount, Weight: weight));

    /// <summary>
    /// Mitigates and deals damage to the target, then raises on_damage_dealt,
    /// on_target_hp_below and on_kill as needed. Returns the damage after mitigation.
    /// </summary>
    public double DealDamage(string source, DamageOrigin origin, double rawDamage, DamageType type)
    {
        if (TargetDead)
        {
            return 0;
        }

        var shred = new AttackerShred(Attacker.ArmorShred, Attacker.MagicShred);
        var damage = DamageCalculator.DamageTaken(rawDamage, type, Scenario.Target.Resistances, shred);

        TargetHealth = Math.Max(0, TargetHealth - damage);
        _damageBySource[source] = _damageBySource.GetValueOrDefault(source) + damage;
        Raise(new SimulationEvent(SimulationEventType.DamageDealt, Now, source, origin, damage, type));

        foreach (var (threshold, handler) in Events.HealthThresholds)
        {
            if (TargetHealth < threshold * Scenario.Target.MaxHealth && _crossedThresholds.Add(threshold))
            {
                var below = new SimulationEvent(SimulationEventType.TargetHealthBelow, Now, source, origin, threshold);
                _log.Add(below);
                handler(below, this);
            }
        }

        if (TargetHealth <= 0 && !TargetDead)
        {
            TargetDead = true;
            TimeOfKill = Now;
            Raise(SimulationEventType.Kill, source, origin);
        }

        return damage;
    }

    /// <summary>
    /// Raises on_hit for <paramref name="source"/>: on-hit effects (items) subscribe to it.
    /// Called by basic attacks and by abilities that apply on-hit effects (Ezreal's Q).
    /// </summary>
    public void ApplyOnHit(string source, DamageOrigin origin) => Raise(SimulationEventType.Hit, source, origin);

    // --- Basic attacks ---------------------------------------------------------------------------

    /// <summary>True when the champion is free and its attack timer is ready.</summary>
    public bool CanAttack => IsFree && Now + TimeEpsilon >= AttackReadyAt;

    /// <summary>True when no windup or cast time locks the champion.</summary>
    public bool IsFree => Now + TimeEpsilon >= BusyUntil;

    /// <summary>
    /// Starts a basic attack: the windup locks the champion, the attack is launched at the end of the
    /// windup (on_attack), and lands after the projectile travel (damage, on_crit, on_hit).
    /// The attack period is fixed when the attack starts.
    /// </summary>
    public void StartAttack()
    {
        if (!CanAttack)
        {
            throw new InvalidOperationException("The champion cannot attack now.");
        }

        var period = 1 / AttackSpeed;
        var windup = period * Kit.BasicAttack.WindupPercent;
        AttackReadyAt = Now + period;
        Lock(windup);

        Schedule(Now + windup, "attack launch", () =>
        {
            Raise(SimulationEventType.Attack, "BasicAttack", DamageOrigin.BasicAttack);
            var crit = Crit.Resolve(Attacker.Bonus.CritChance, Attacker.Bonus.CritDamage);

            Schedule(Now + TravelTime(Kit.BasicAttack.MissileSpeed), "attack hit", () =>
            {
                DealDamage("BasicAttack", DamageOrigin.BasicAttack, Attacker.AttackDamage * crit.DamageMultiplier, DamageType.Physical);
                if (crit.CritWeight > 0)
                {
                    Raise(SimulationEventType.Crit, "BasicAttack", DamageOrigin.BasicAttack, weight: crit.CritWeight);
                }

                ApplyOnHit("BasicAttack", DamageOrigin.BasicAttack);
            });
        });
    }

    // --- Loop --------------------------------------------------------------------------------------

    /// <summary>Runs scheduled actions due by <paramref name="time"/>, in time order.</summary>
    internal void RunScheduledUntil(double time)
    {
        while (!TargetDead && _scheduled.TryPeek(out var action, out var key) && key.Time <= time + TimeEpsilon)
        {
            _scheduled.Dequeue();
            Now = key.Time;
            action.Run();
        }

        Now = time;
    }

    /// <summary>Mana regeneration over one step.</summary>
    internal void Regenerate(double seconds) => RestoreMana(Attacker.ManaRegenPerFiveSeconds / 5 * seconds);
}
