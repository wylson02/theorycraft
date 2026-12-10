using Theorycraft.Core.Champions;
using Theorycraft.Core.Combat;
using Theorycraft.Core.Stats;

namespace Theorycraft.Simulation;

/// <summary>
/// Stats granted by items, runes and other sources. Percentages are fractions (0.25 = 25%).
/// </summary>
public sealed record BonusStats(
    double AttackDamage = 0,
    double AbilityPower = 0,
    double AttackSpeed = 0,
    double CritChance = 0,
    double CritDamage = 0,
    double Lethality = 0,
    double ArmorPenetration = 0,
    double MagicPenetration = 0,
    double MagicPenetrationPercent = 0,
    double AbilityHaste = 0,
    double Mana = 0)
{
    /// <summary>No bonus.</summary>
    public static BonusStats None { get; } = new();
}

/// <summary>
/// Stats of a champion at a given level with its bonuses, ready for a fight.
/// Attack speed is computed on demand, because temporary bonuses (Ezreal's passive) change during the fight.
/// </summary>
public sealed class ChampionCombatStats : ISpellStatSource
{
    /// <summary>Attack speed cap of the game (wiki, Attack speed).</summary>
    public const double AttackSpeedCap = 2.5;

    private readonly ChampionBaseStats _base;

    /// <param name="stats">Resolved stats (the attack speed ratio must be known).</param>
    /// <param name="level">Champion level (1-18).</param>
    /// <param name="bonus">Items, runes...</param>
    public ChampionCombatStats(ResolvedChampionStats stats, int level, BonusStats bonus)
    {
        _base = stats.Stats;
        Level = level;
        Bonus = bonus;
        AttackSpeedRatio = stats.AttackSpeedRatio;
        BaseAttackDamage = StatGrowth.StatAtLevel(_base.AttackDamage, _base.AttackDamagePerLevel, level);
        MaxMana = StatGrowth.StatAtLevel(_base.Mana, _base.ManaPerLevel, level) + bonus.Mana;
        ManaRegenPerFiveSeconds = StatGrowth.StatAtLevel(_base.ManaRegen, _base.ManaRegenPerLevel, level);
    }

    /// <summary>Champion level.</summary>
    public int Level { get; }

    /// <summary>Bonuses applied.</summary>
    public BonusStats Bonus { get; }

    /// <summary>AD from the champion's level.</summary>
    public double BaseAttackDamage { get; }

    /// <summary>Base + bonus AD.</summary>
    public double AttackDamage => BaseAttackDamage + Bonus.AttackDamage;

    /// <summary>Attack speed ratio (CommunityDragon or corrections).</summary>
    public double AttackSpeedRatio { get; }

    /// <summary>Maximum mana.</summary>
    public double MaxMana { get; }

    /// <summary>Mana regeneration per 5 seconds.</summary>
    public double ManaRegenPerFiveSeconds { get; }

    /// <summary>Armor shred of the champion's damage.</summary>
    public ResistanceShred ArmorShred => new(PercentPenetration: Bonus.ArmorPenetration, FlatPenetration: Bonus.Lethality);

    /// <summary>Magic resistance shred of the champion's damage.</summary>
    public ResistanceShred MagicShred =>
        new(PercentPenetration: Bonus.MagicPenetrationPercent, FlatPenetration: Bonus.MagicPenetration);

    /// <summary>
    /// Attack speed with <paramref name="temporaryBonus"/> (fraction) on top of the item bonus:
    /// base + (bonus + growth) × ratio, capped at <see cref="AttackSpeedCap"/>.
    /// </summary>
    public double AttackSpeed(double temporaryBonus = 0) =>
        Math.Min(
            AttackSpeedCap,
            StatGrowth.AttackSpeedAtLevel(
                _base.AttackSpeed,
                AttackSpeedRatio,
                _base.AttackSpeedPerLevel,
                Level,
                (Bonus.AttackSpeed + temporaryBonus) * 100));

    /// <summary>Cooldown after ability haste: cooldown × 100 / (100 + haste).</summary>
    public double CooldownAfterHaste(double cooldown) => cooldown * 100 / (100 + Bonus.AbilityHaste);

    /// <inheritdoc />
    public double Get(SpellStat stat, SpellStatFormula formula) => (stat, formula) switch
    {
        (SpellStat.AttackDamage, SpellStatFormula.Total) => AttackDamage,
        (SpellStat.AttackDamage, SpellStatFormula.Base) => BaseAttackDamage,
        (SpellStat.AttackDamage, SpellStatFormula.Bonus) => Bonus.AttackDamage,
        (SpellStat.AbilityPower, _) => Bonus.AbilityPower,
        _ => throw new ArgumentOutOfRangeException(nameof(stat), $"{stat} / {formula} is not supported."),
    };
}

/// <summary>A target that does not fight back (training dummy).</summary>
/// <param name="MaxHealth">Maximum health.</param>
/// <param name="Armor">Armor, base and bonus.</param>
/// <param name="MagicResist">Magic resistance, base and bonus.</param>
public sealed record TargetDummy(double MaxHealth, Resistance Armor, Resistance MagicResist)
{
    /// <summary>Resistances as used by the damage calculator.</summary>
    public DefenderResistances Resistances => new(Armor, MagicResist);
}

/// <summary>Ability ranks (0 = not learned).</summary>
public sealed record AbilityRanks(int Q, int W, int E, int R)
{
    /// <summary>Rank of <paramref name="slot"/>.</summary>
    public int Of(AbilitySlot slot) => slot switch
    {
        AbilitySlot.Q => Q,
        AbilitySlot.W => W,
        AbilitySlot.E => E,
        AbilitySlot.R => R,
        _ => throw new ArgumentOutOfRangeException(nameof(slot)),
    };
}

/// <summary>Ability keys.</summary>
public enum AbilitySlot
{
    /// <summary>First ability.</summary>
    Q,

    /// <summary>Second ability.</summary>
    W,

    /// <summary>Third ability.</summary>
    E,

    /// <summary>Ultimate.</summary>
    R,
}

/// <summary>Engine settings.</summary>
/// <param name="TickRate">Simulation steps per second. 30 = the game server tick rate.</param>
public sealed record SimulationOptions(int TickRate = 30)
{
    /// <summary>Default settings.</summary>
    public static SimulationOptions Default { get; } = new();

    /// <summary>Duration of one step, in seconds.</summary>
    public double TickDuration => 1.0 / TickRate;
}

/// <summary>What is simulated.</summary>
/// <param name="Attacker">Champion stats.</param>
/// <param name="Ranks">Ability ranks.</param>
/// <param name="Target">Target dummy.</param>
/// <param name="Distance">Distance to the target (projectile travel time).</param>
/// <param name="MaxDuration">The fight stops after this many seconds, or when the target dies.</param>
public sealed record SimulationScenario(
    ChampionCombatStats Attacker,
    AbilityRanks Ranks,
    TargetDummy Target,
    double Distance,
    double MaxDuration);
