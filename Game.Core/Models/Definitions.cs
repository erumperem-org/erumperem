using System.Text.Json.Serialization;
using Game.Core.Config;
using Game.Core.Data;
using Game.Core.Domain;

namespace Game.Core.Models;

public sealed class DamageRange
{
    public required int Min { get; init; }
    public required int Max { get; init; }
}

public sealed class EffectSpec
{
    public required EffectType Type { get; init; }
    public TokenType? Token { get; init; }
    public DotType? Dot { get; init; }
    public int Stacks { get; init; }
    public int Potency { get; init; }

    /// <summary>
    /// When &gt; <see cref="Potency"/> for <see cref="EffectType.HealHp"/>, heal amount rolls in [Potency, AmountMax].
    /// </summary>
    public int AmountMax { get; init; }

    public int Duration { get; init; }
    public int Steps { get; init; }
    public double Chance { get; init; } = 1.0;

    /// <summary>
    /// Who receives this effect relative to the hit.
    /// Default = the primary hit target; Self = caster; AllAllies / AllEnemies = living combatants on that side.
    /// </summary>
    public EffectScope EffectScope { get; init; } = EffectScope.Default;

    /// <summary>
    /// Optional: extra stacks from actor token count when applying ApplyToken.
    /// Final stacks = Stacks + (GetStacks(ScaleFromToken) * ScaleStacksPerSourceStack) / max(1, ScaleStacksSourceDivisor).
    /// </summary>
    public TokenType? ScaleFromToken { get; init; }

    public int ScaleStacksPerSourceStack { get; init; }

    /// <summary>Divisor for <see cref="ScaleFromToken"/> (e.g. +1 Defense per 2 ControlledInstability → divisor 2).</summary>
    public int ScaleStacksSourceDivisor { get; init; } = 1;

    /// <summary>Pool sampled by <see cref="EffectType.ApplyRandomToken"/>.</summary>
    public RandomTokenPool? TokenPool { get; init; }

    /// <summary>When true, the random token goes to one random living same-side combatant (self included) instead of the hit target.</summary>
    public bool PickRandomLivingAlly { get; init; }

    /// <summary>
    /// Non-default scopes (Self/AllAllies/...) normally apply once per skill (first landed hit).
    /// When true the effect applies on every landed hit instead (Suila, multi-hit specials).
    /// </summary>
    public bool PerHit { get; init; }
}

public sealed class SkillDefinition
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required ElementType Element { get; init; }
    public required string Type { get; init; }
    public required DamageRange BaseDamage { get; init; }
    public required double BaseCritChance { get; init; }
    public required double Accuracy { get; init; }
    public SkillTargetKind TargetKind { get; init; } = SkillTargetKind.OneEnemy;
    public IReadOnlyList<EffectSpec> EffectsOnHit { get; init; } = [];

    /// <summary>
    /// Probabilidade absoluta (0..1) de a IA considerar esta skill quando ela é elegível. Default 1.0 (sempre considerada).
    /// Skills "especiais" devem usar valores baixos (ex.: 0.20 para um golpe raro).
    /// Se nenhuma skill passar no roll, o pool elegível inteiro é usado como fallback (a IA nunca fica sem opção).
    /// </summary>
    public double ChanceToUse { get; init; } = 1.0;

    /// <summary>
    /// Trava de HP do próprio actor: a skill só fica elegível quando <c>CurrentHp / MaxHp &lt; SelfHpPercentBelow</c>.
    /// Default 1.0 (sem trava). Use 0.15 para um especial liberado abaixo de 15% de HP.
    /// </summary>
    public double SelfHpPercentBelow { get; init; } = 1.0;

    /// <summary>
    /// When a <see cref="Faction.Player"/> uses this skill, applied to world corruption: positive increases, <c>0</c> no change, negative reduces.
    /// Omitted in JSON defaults to <see cref="CorruptionRules.DefaultSkillCorruptionCost"/>.
    /// </summary>
    public double CorruptionCost { get; init; } = CorruptionRules.DefaultSkillCorruptionCost;

    /// <summary>How many independent hit/damage rolls against each primary target (Unload=3, Frenzy=5).</summary>
    public int HitCount { get; init; } = 1;

    /// <summary>0..1 chance the actor keeps their turn (grants <see cref="TokenType.BonusAction"/>).</summary>
    public double ChanceToNotEndTurn { get; init; }

    /// <summary>Skills resolved immediately after this one, same selected target (Guns for all).</summary>
    public IReadOnlyList<string> FollowUpSkillIds { get; init; } = [];

    /// <summary>When true, applies <see cref="TokenType.BonusAction"/> to self and living allies after a successful cast.</summary>
    public bool GrantsBonusActionsToAllies { get; init; }

    /// <summary>Subtracted from accuracy once per living enemy on the opposite side (Juggling).</summary>
    public double AccuracyPenaltyPerLivingEnemy { get; init; }

    /// <summary>Flat bonus damage per stack of this token on the caster (Shield Charge + Defense).</summary>
    public TokenType? BonusDamagePerOwnToken { get; init; }

    public int BonusDamagePerOwnTokenStacks { get; init; } = 1;

    /// <summary>Flat bonus damage per stack of this token on the primary target (Trap Chest + Bleeding). Not consumed.</summary>
    public TokenType? BonusDamagePerTargetToken { get; init; }

    public int BonusDamagePerTargetTokenStacks { get; init; } = 1;

    /// <summary>When true, Strangle-style: damage/crit/accuracy scale with distinct debuff types on the target.</summary>
    public bool ComputeFromDebuffTypesOnTarget { get; init; }

    public int DamagePerDistinctDebuffType { get; init; }

    public double CritChancePerDistinctDebuffType { get; init; }

    public double AccuracyPerDistinctDebuffType { get; init; }

    /// <summary>Allow SelfAndAlly / OneAlly pools to include dead allies (Resurrection Hymn MVP).</summary>
    public bool CanTargetDeadAllies { get; init; }

    /// <summary>Enemy AI role (weights 40/20/20/20). <see cref="SkillRole.None"/> for skills outside the enemy roster.</summary>
    public SkillRole Role { get; init; } = SkillRole.None;
}

public sealed class EnemyDefinition
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required int Size { get; init; }
    public required StatsComponent BaseStats { get; init; }
    public required HealthComponent BaseHealth { get; init; }
    public required ResistanceComponent Resistances { get; init; }
    public required IReadOnlyList<string> Skills { get; init; }
    public required string AiPolicy { get; init; }
    public ElementType Element { get; init; }

    /// <summary>Passive ids from passives.json always shown in the enemy almanac (Horse Boss summon, etc.).</summary>
    public IReadOnlyList<string> PassiveIds { get; init; } = [];
}

public sealed class SkillTreeNodeDefinition
{
    public required string Id { get; init; }
    public required string Type { get; init; }

    [JsonConverter(typeof(SkillTreeNodeCostJsonConverter))]
    public required int Cost { get; init; }
    public IReadOnlyList<string> Requires { get; init; } = [];
}

public sealed class SkillTreeTierDefinition
{
    public required int Tier { get; init; }
    public IReadOnlyList<SkillTreeNodeDefinition> Nodes { get; init; } = [];
}

public sealed class SkillTreeDefinition
{
    public required ElementType Element { get; init; }
    public IReadOnlyList<SkillTreeTierDefinition> Tiers { get; init; } = [];
}

public sealed class CharacterSkillTreesDefinition
{
    public required string CharacterId { get; init; }
    public IReadOnlyList<SkillTreeDefinition> Trees { get; init; } = [];
}
