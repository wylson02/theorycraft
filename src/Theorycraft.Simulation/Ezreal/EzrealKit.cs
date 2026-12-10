using Theorycraft.Core.Champions;
using Theorycraft.Core.Combat;
using Theorycraft.Simulation.Events;

namespace Theorycraft.Simulation.Ezreal;

/// <summary>Ezreal's spell numbers, read from his CommunityDragon character bin.</summary>
public sealed record EzrealData(
    BasicAttackData BasicAttack,
    SpellData Q,
    SpellData W,
    SpellData E,
    SpellData R,
    SpellData Passive)
{
    /// <summary>Reads every spell from ezreal.bin.json.</summary>
    public static EzrealData FromCharacterBin(string binJson) => new(
        CommunityDragonSpells.ReadBasicAttack(binJson, "Ezreal"),
        CommunityDragonSpells.Read(binJson, "Ezreal", "EzrealQAbility/EzrealQ"),
        CommunityDragonSpells.Read(binJson, "Ezreal", "EzrealWAbility/EzrealW"),
        CommunityDragonSpells.Read(binJson, "Ezreal", "EzrealEAbility/EzrealE"),
        CommunityDragonSpells.Read(binJson, "Ezreal", "EzrealRAbility/EzrealR"),
        CommunityDragonSpells.Read(binJson, "Ezreal", "EzrealPassiveAbility/EzrealPassive"));
}

/// <summary>
/// Ezreal against a single target. Numbers come from <see cref="EzrealData"/>; the rules below come
/// from https://wiki.leagueoflegends.com/en-us/Ezreal (V26.23).
/// <list type="bullet">
/// <item><b>Passive</b> (Rising Spell Force): each ability hit gives a stack (+10% bonus AS, 5 max, 6 s, refreshed).</item>
/// <item><b>Q</b> (Mystic Shot): physical; applies on-attack and on-hit effects; cannot crit;
/// on hit, reduces the current cooldowns of all his abilities by 1.5 s.</item>
/// <item><b>W</b> (Essence Flux): the missile marks the target for 4 s; the next basic attack or ability hit
/// detonates it (magic damage). Detonated by an ability: restores 60 mana + that ability's cost.</item>
/// <item><b>E</b> (Arcane Shift): magic damage bolt. The blink is not modelled (the distance does not change).</item>
/// <item><b>R</b> (Trueshot Barrage): magic damage, 1 s cast; single target, so no per-hit reduction.</item>
/// </list>
/// Modelling choices to check in game are listed in docs/learning/04-simulator.md.
/// </summary>
public sealed class EzrealKit(EzrealData data) : IChampionKit
{
    /// <summary>Name of the passive's attack speed bonus.</summary>
    public const string PassiveSource = "Ezreal passive";

    private int _passiveStacks;
    private double _passiveExpiresAt;
    private double _markExpiresAt = double.NegativeInfinity;

    /// <inheritdoc />
    public BasicAttackData BasicAttack => data.BasicAttack;

    /// <summary>Current passive stacks.</summary>
    public int PassiveStacks => _passiveStacks;

    /// <inheritdoc />
    public void Attach(CombatSession session)
    {
        _passiveStacks = 0;
        _markExpiresAt = double.NegativeInfinity;

        // Basic attacks detonate the W mark (no mana refund).
        session.Events.Subscribe(SimulationEventType.Hit, (e, s) =>
        {
            if (e.Origin == DamageOrigin.BasicAttack)
            {
                TryDetonateMark(s, refundManaCost: null);
            }
        });
    }

    /// <inheritdoc />
    public bool CanCast(AbilitySlot slot, CombatSession session)
    {
        var rank = session.Scenario.Ranks.Of(slot);
        return rank > 0
            && session.IsFree
            && session.IsReady(slot)
            && session.Mana >= Spell(slot).ManaCost(rank);
    }

    /// <inheritdoc />
    public void Cast(AbilitySlot slot, CombatSession session)
    {
        if (!CanCast(slot, session))
        {
            throw new InvalidOperationException($"Ezreal cannot cast {slot} now.");
        }

        var spell = Spell(slot);
        var rank = session.Scenario.Ranks.Of(slot);
        var manaCost = spell.ManaCost(rank);

        session.TrySpendMana(manaCost);
        session.StartCooldown(slot, spell.Cooldown(rank));
        session.Lock(spell.CastTime);
        session.Raise(SimulationEventType.AbilityCast, slot.ToString(), DamageOrigin.Ability);

        var hitTime = session.Now + spell.CastTime + session.TravelTime(spell.MissileSpeed);
        session.Schedule(hitTime, $"{slot} hit", () => OnAbilityHit(slot, rank, manaCost, session));
    }

    private void OnAbilityHit(AbilitySlot slot, int rank, double manaCost, CombatSession session)
    {
        var spell = Spell(slot);
        var source = slot.ToString();

        switch (slot)
        {
            case AbilitySlot.Q:
                session.DealDamage(source, DamageOrigin.Ability, spell.Calculate("Damage", rank, session.Attacker), DamageType.Physical);
                session.Raise(SimulationEventType.Attack, source, DamageOrigin.Ability);
                session.ApplyOnHit(source, DamageOrigin.Ability);
                session.ReduceCooldowns(spell.Value("CDRefund", rank));
                break;

            case AbilitySlot.W:
                _markExpiresAt = session.Now + spell.Value("DetonationTimeout", rank);
                session.Raise(SimulationEventType.AbilityHit, source, DamageOrigin.Ability);
                GainPassiveStack(session);
                return; // The W missile does not detonate a mark.

            case AbilitySlot.E:
            case AbilitySlot.R:
                session.DealDamage(source, DamageOrigin.Ability, spell.Calculate("Damage", rank, session.Attacker), DamageType.Magic);
                break;
        }

        session.Raise(SimulationEventType.AbilityHit, source, DamageOrigin.Ability);
        GainPassiveStack(session);
        TryDetonateMark(session, refundManaCost: manaCost);
    }

    /// <param name="refundManaCost">Mana cost of the detonating ability, or null for a basic attack.</param>
    private void TryDetonateMark(CombatSession session, double? refundManaCost)
    {
        if (session.Now > _markExpiresAt || session.TargetDead)
        {
            return;
        }

        _markExpiresAt = double.NegativeInfinity;
        var rank = session.Scenario.Ranks.W;
        session.DealDamage("W", DamageOrigin.Ability, data.W.Calculate("Damage", rank, session.Attacker), DamageType.Magic);

        if (refundManaCost is { } cost)
        {
            session.RestoreMana(data.W.Value("ManaReturn", rank) + cost);
        }
    }

    private void GainPassiveStack(CombatSession session)
    {
        var maxStacks = (int)data.Passive.Value("MaxStacks", 1);
        var duration = data.Passive.Value("StackDuration", 1);
        var perStack = data.Passive.Value("AttackSpeedPerStack", 1);

        if (session.Now > _passiveExpiresAt)
        {
            _passiveStacks = 0;
        }

        _passiveStacks = Math.Min(maxStacks, _passiveStacks + 1);
        _passiveExpiresAt = session.Now + duration;
        session.SetTemporaryAttackSpeed(PassiveSource, _passiveStacks * perStack);

        var expiresAt = _passiveExpiresAt;
        session.Schedule(expiresAt, "passive expiry", () =>
        {
            // A later stack refreshed the duration: this expiry is obsolete.
            if (_passiveExpiresAt == expiresAt)
            {
                _passiveStacks = 0;
                session.SetTemporaryAttackSpeed(PassiveSource, 0);
            }
        });
    }

    private SpellData Spell(AbilitySlot slot) => slot switch
    {
        AbilitySlot.Q => data.Q,
        AbilitySlot.W => data.W,
        AbilitySlot.E => data.E,
        AbilitySlot.R => data.R,
        _ => throw new ArgumentOutOfRangeException(nameof(slot)),
    };
}
