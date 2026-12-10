using Theorycraft.Core.Stats;
using Theorycraft.Simulation.Crits;
using Theorycraft.Simulation.Events;
using Theorycraft.Simulation.Ezreal;
using static Theorycraft.Simulation.Tests.EzrealFixture;

namespace Theorycraft.Simulation.Tests;

/// <summary>
/// Expected values are computed by hand (documented in each test) from:
/// Ezreal level 1: 60 AD, 0.625 AS → attack period 1.6 s, windup 1.6 × 0.188387 = 0.30142 s,
/// attack missile 550 / 2000 = 0.275 s → first hit at 0.57642 s.
/// </summary>
public class SimulatorTests
{
    private const double Tolerance = 1e-6;
    private const double FirstAttackHit = 1.6 * 0.1883865 + 0.275;

    private static SimulationResult Run(
        SimulationScenario scenario,
        IRotation rotation,
        ICritModel? crit = null,
        Action<CombatSession>? configure = null,
        SimulationOptions? options = null) =>
        Simulator.Run(scenario, new EzrealKit(Data), rotation, crit, options, configure);

    // --- Basic attacks ---------------------------------------------------------------------------

    [Fact]
    public void AttacksOnly_Level1_TenSeconds_SixHits()
    {
        // Attacks start at 0, 1.6, ..., 8.0 (hits at +0.576); the 9.6 s attack lands at 10.18 s, after the end.
        var result = Run(Scenario(AtLevel(1)), PriorityRotation.AttacksOnly);

        var hits = result.OfType(SimulationEventType.DamageDealt).ToList();
        Assert.Equal(6, hits.Count);
        Assert.All(hits, h => Assert.Equal(60, h.Amount, Tolerance));
        Assert.Equal(FirstAttackHit, hits[0].Time, Tolerance);
        Assert.Equal(FirstAttackHit + 8.0, hits[5].Time, Tolerance);
        Assert.Equal(360, result.TotalDamage, Tolerance);
    }

    [Fact]
    public void Attack_EventOrder_LaunchThenDamageThenOnHit()
    {
        var result = Run(Scenario(AtLevel(1), duration: 1), PriorityRotation.AttacksOnly);

        Assert.Equal(
            [SimulationEventType.Attack, SimulationEventType.DamageDealt, SimulationEventType.Hit],
            result.Events.Select(e => e.Type));
        Assert.Equal(1.6 * 0.1883865, result.Events[0].Time, Tolerance);
    }

    [Fact]
    public void Armor_IsApplied()
    {
        // 60 AD on 100 armor = 30
        var result = Run(Scenario(AtLevel(1), target: Dummy(armor: 100), duration: 1), PriorityRotation.AttacksOnly);

        Assert.Equal(30, result.TotalDamage, Tolerance);
    }

    [Fact]
    public void Crit_ExpectedValue_FiftyPercent()
    {
        // 60 × (1 + 0.5 × (2 − 1)) = 90 per attack; on_crit raised with weight 0.5.
        var result = Run(
            Scenario(AtLevel(1, new BonusStats(CritChance: 0.5)), duration: 1), PriorityRotation.AttacksOnly);

        Assert.Equal(90, result.TotalDamage, Tolerance);
        Assert.Equal(0.5, Assert.Single(result.OfType(SimulationEventType.Crit)).Weight, Tolerance);
    }

    private sealed class AlwaysCrit : ICritModel
    {
        public CritOutcome Resolve(double critChance, double bonusCritDamage) => new(2, 1);
    }

    [Fact]
    public void CritModel_IsInjected()
    {
        var result = Run(Scenario(AtLevel(1), duration: 1), PriorityRotation.AttacksOnly, crit: new AlwaysCrit());

        Assert.Equal(120, result.TotalDamage, Tolerance);
    }

    // --- Q ---------------------------------------------------------------------------------------

    [Fact]
    public void Q_Level1_Deals98_AtCastPlusTravel()
    {
        // 20 + 1.3 × 60 = 98, lands at 0.25 cast + 550 / 2000 travel = 0.525 s.
        var result = Run(Scenario(AtLevel(1), new AbilityRanks(1, 0, 0, 0), duration: 1), new PriorityRotation(AbilitySlot.Q));

        var q = Assert.Single(result.OfType(SimulationEventType.DamageDealt), e => e.Source == "Q");
        Assert.Equal(98, q.Amount, Tolerance);
        Assert.Equal(0.525, q.Time, Tolerance);
    }

    [Fact]
    public void Q_AppliesOnHitAndOnAttack()
    {
        var result = Run(Scenario(AtLevel(1), new AbilityRanks(1, 0, 0, 0), duration: 1), new PriorityRotation(AbilitySlot.Q));

        Assert.Single(result.OfType(SimulationEventType.Hit), e => e.Source == "Q");
        Assert.Single(result.OfType(SimulationEventType.Attack), e => e.Source == "Q");
    }

    [Fact]
    public void Q_DoesNotCrit()
    {
        var result = Run(
            Scenario(AtLevel(1, new BonusStats(CritChance: 1)), new AbilityRanks(1, 0, 0, 0), duration: 1),
            new PriorityRotation(AbilitySlot.Q),
            crit: new AlwaysCrit());

        Assert.Equal(98, result.DamageBySource["Q"], Tolerance);
    }

    [Fact]
    public void Q_HitRefunds1Point5SecondsOfCooldown()
    {
        // Cast at 0, cooldown 5.5 → ready at 5.5; hit at 0.525 refunds 1.5 → second cast at 4.0.
        var result = Run(Scenario(AtLevel(1), new AbilityRanks(1, 0, 0, 0), duration: 4.5), new PriorityRotation(AbilitySlot.Q));

        var casts = result.OfType(SimulationEventType.AbilityCast).Select(e => e.Time).ToList();
        Assert.Equal([0.0, 4.0], casts, new ToleranceComparer(Tolerance));
    }

    // --- W and passive ---------------------------------------------------------------------------

    [Fact]
    public void W_ThenQ_DetonatesMark()
    {
        // Level 3: AD = 60 + 3.75 × 1.475 = 65.53125.
        // W: cast 0, lands 0.25 + 550/1700. Q: cast at the first free step (0.2667), lands after W.
        // Q = 20 + 1.3 × 65.53125 = 105.190625 physical; W detonation = 80 + 1.15 × 0 bonus AD = 80 magic.
        var result = Run(
            Scenario(AtLevel(3), new AbilityRanks(1, 1, 0, 0), duration: 1),
            new PriorityRotation(AbilitySlot.W, AbilitySlot.Q));

        Assert.Equal(105.190625, result.DamageBySource["Q"], Tolerance);
        Assert.Equal(80, result.DamageBySource["W"], Tolerance);
    }

    [Fact]
    public void W_DetonatedByAbility_RefundsSixtyPlusCost()
    {
        double? manaBeforeDetonation = null;
        double? manaAfterDetonation = null;

        Run(
            Scenario(AtLevel(3), new AbilityRanks(1, 1, 0, 0), duration: 1),
            new PriorityRotation(AbilitySlot.W, AbilitySlot.Q),
            configure: s =>
            {
                s.Events.Subscribe(SimulationEventType.DamageDealt, (e, session) =>
                {
                    if (e.Source == "Q")
                    {
                        manaBeforeDetonation = session.Mana;
                    }
                    else if (e.Source == "W")
                    {
                        // The refund happens just after the detonation damage: read it on the next event.
                        session.Schedule(session.Now, "probe", () => manaAfterDetonation = session.Mana);
                    }
                });
            });

        // Max mana 478.25 at level 3: the refund (60 + 28 = 88) is capped by the maximum.
        Assert.NotNull(manaBeforeDetonation);
        Assert.Equal(Math.Min(478.25, manaBeforeDetonation!.Value + 88), manaAfterDetonation!.Value, 1e-6);
    }

    [Fact]
    public void W_DetonatedByBasicAttack()
    {
        // W at 0 (lands 0.5735 s), then attacks: the first attack hit (after W lands) detonates.
        var result = Run(
            Scenario(AtLevel(1), new AbilityRanks(0, 1, 0, 0), duration: 2),
            new PriorityRotation(AbilitySlot.W));

        Assert.Equal(80, result.DamageBySource["W"], Tolerance);
    }

    [Fact]
    public void W_MarkExpiresAfterFourSeconds()
    {
        // Rank 1 W only, no attacks: nothing detonates the mark.
        var result = Run(
            Scenario(AtLevel(1), new AbilityRanks(0, 1, 0, 0), duration: 6),
            new OnlyOnce(AbilitySlot.W));

        Assert.False(result.DamageBySource.ContainsKey("W"));
    }

    [Fact]
    public void Passive_TwoAbilityHits_TwoStacks()
    {
        // Level 3, after W and Q hit: +20% bonus AS from the passive.
        // AS = 0.625 + (0.2 + 0.025 × 1.475) × 0.625 = 0.7730469
        double? attackSpeed = null;

        Run(
            Scenario(AtLevel(3), new AbilityRanks(1, 1, 0, 0), duration: 1),
            new OnlyOnce(AbilitySlot.W, AbilitySlot.Q),
            configure: s => s.Schedule(0.9, "probe", () => attackSpeed = s.AttackSpeed));

        var expected = StatGrowth.AttackSpeedAtLevel(0.625, 0.625, 2.5, 3, bonusAttackSpeedPercent: 20);
        Assert.Equal(expected, attackSpeed!.Value, Tolerance);
        Assert.Equal(0.7730469, expected, 1e-6);
    }

    [Fact]
    public void Passive_ExpiresAfterSixSeconds()
    {
        double? before = null;
        double? after = null;

        Run(
            Scenario(AtLevel(1), new AbilityRanks(1, 0, 0, 0), duration: 7),
            new OnlyOnce(AbilitySlot.Q),
            configure: s =>
            {
                s.Schedule(6.5, "probe", () => before = s.AttackSpeed);    // Q lands 0.525 → expires 6.525
                s.Schedule(6.55, "probe", () => after = s.AttackSpeed);
            });

        Assert.Equal(0.625 * 1.1, before!.Value, Tolerance);
        Assert.Equal(0.625, after!.Value, Tolerance);
    }

    // --- Kill and thresholds ---------------------------------------------------------------------

    [Fact]
    public void Kill_StopsTheFight()
    {
        // 200 HP, 60 per hit: the 4th hit kills at 0.57642 + 3 × 1.6.
        var result = Run(Scenario(AtLevel(1), target: Dummy(200)), PriorityRotation.AttacksOnly);

        Assert.Equal(FirstAttackHit + 4.8, result.TimeOfKill!.Value, Tolerance);
        Assert.Single(result.OfType(SimulationEventType.Kill));
        Assert.Equal(200, result.TotalDamage, Tolerance);
        Assert.DoesNotContain(result.Events, e => e.Time > result.TimeOfKill + Tolerance);
    }

    [Fact]
    public void HealthThreshold_FiresOnceWhenCrossed()
    {
        // 200 HP: 140 after hit 1, 80 after hit 2 → below 50% at the 2nd hit.
        var thresholdTimes = new List<double>();

        Run(
            Scenario(AtLevel(1), target: Dummy(200)),
            PriorityRotation.AttacksOnly,
            configure: s => s.Events.SubscribeHealthBelow(0.5, (e, _) => thresholdTimes.Add(e.Time)));

        Assert.Equal([FirstAttackHit + 1.6], thresholdTimes, new ToleranceComparer(Tolerance));
    }

    [Fact]
    public void HealthThreshold_CanDealDamage()
    {
        // An "execute" effect: 1000 true damage below 50% → the target dies at the 2nd hit.
        var result = Run(
            Scenario(AtLevel(1), target: Dummy(200)),
            PriorityRotation.AttacksOnly,
            configure: s => s.Events.SubscribeHealthBelow(0.5, (_, session) =>
                session.DealDamage("Execute", DamageOrigin.Item, 1000, Core.Combat.DamageType.True)));

        Assert.Equal(FirstAttackHit + 1.6, result.TimeOfKill!.Value, Tolerance);
    }

    // --- Engine ----------------------------------------------------------------------------------

    [Fact]
    public void SameScenario_SameResult()
    {
        var scenario = Scenario(AtLevel(9, new BonusStats(AttackDamage: 40, CritChance: 0.25)), new AbilityRanks(5, 1, 1, 0));
        var rotation = new PriorityRotation(AbilitySlot.W, AbilitySlot.Q, AbilitySlot.E);

        Assert.Equal(Run(scenario, rotation).TotalDamage, Run(scenario, rotation).TotalDamage);
    }

    [Fact]
    public void ExactEventTimes_DoNotDependOnTickRate()
    {
        // Attacks only: decisions fall on exact multiples of 1.6 s at 30 and 60 Hz alike.
        var at30 = Run(Scenario(AtLevel(1)), PriorityRotation.AttacksOnly, options: new(30));
        var at60 = Run(Scenario(AtLevel(1)), PriorityRotation.AttacksOnly, options: new(60));

        Assert.Equal(
            at30.OfType(SimulationEventType.DamageDealt).Select(e => e.Time),
            at60.OfType(SimulationEventType.DamageDealt).Select(e => e.Time),
            new ToleranceComparer(Tolerance));
    }

    [Fact]
    public void AbilityHaste_ReducesCooldowns()
    {
        // 100 haste: Q cooldown 5.5 → 2.75, minus the 1.5 refund → second cast at 1.25 (first free step: 1.2667).
        var result = Run(
            Scenario(AtLevel(1, new BonusStats(AbilityHaste: 100)), new AbilityRanks(1, 0, 0, 0), duration: 1.5),
            new PriorityRotation(AbilitySlot.Q));

        var casts = result.OfType(SimulationEventType.AbilityCast).Select(e => e.Time).ToList();
        Assert.Equal([0.0, 38 / 30.0], casts, new ToleranceComparer(Tolerance));
    }

    /// <summary>Casts each listed ability once, in order, then does nothing.</summary>
    private sealed class OnlyOnce(params AbilitySlot[] slots) : IRotation
    {
        private int _next;

        public void Act(CombatSession session)
        {
            if (_next < slots.Length && session.Kit.CanCast(slots[_next], session))
            {
                session.Kit.Cast(slots[_next++], session);
            }
        }
    }

    private sealed class ToleranceComparer(double tolerance) : IEqualityComparer<double>
    {
        public bool Equals(double x, double y) => Math.Abs(x - y) <= tolerance;

        public int GetHashCode(double obj) => 0;
    }
}
