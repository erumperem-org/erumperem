using Game.Core.Almanac;
using Game.Core.Config;
using Game.Core.Domain;
using Game.Core.Models;
using Game.Core.Passives;

namespace Game.Core.Engine;

/// <summary>Boss mechanics (#229): use conditions, field cap, tier stat gain, revive by sacrifice, tier bonus doubling.</summary>
public static class BossRules
{
    /// <summary>Maximum living opponents on the field; a summon with a full field fails without spending the action.</summary>
    public const int MaxLivingOpponents = 4;

    public static string ArchetypeOf(Combatant combatant) =>
        EnemyCatalogIdentity.TryResolveEnemyCatalogId(combatant, out var id)
            ? EnemyCatalogIdentity.ToSnakeCase(id)
            : string.Empty;

    private static IEnumerable<Combatant> LivingOtherAllies(BattleState state, Combatant actor) =>
        (actor.Position.Side == Side.Allies ? state.Allies : state.Enemies)
        .Where(other => !other.Health.IsDead && !ReferenceEquals(other, actor));

    public static int CountDeadAllies(BattleState state, Combatant actor) =>
        (actor.Position.Side == Side.Allies ? state.Allies : state.Enemies)
        .Count(other => other.Health.IsDead && !ReferenceEquals(other, actor));

    /// <summary>True when an enemy summon could currently land: field below the cap and a dead slot available.</summary>
    public static bool CanSummonEnemy(BattleState state) =>
        state.Enemies.Count(enemy => !enemy.Health.IsDead) < MaxLivingOpponents &&
        state.Enemies.Any(enemy => enemy.Health.IsDead);

    public static bool AnyLivingAllyWithArchetype(BattleState state, Combatant actor, string archetypeId) =>
        LivingOtherAllies(state, actor).Any(other =>
            string.Equals(ArchetypeOf(other), archetypeId, StringComparison.OrdinalIgnoreCase));

    /// <summary>Boss use condition plus the implicit free-slot rule for summon skills.</summary>
    public static bool IsUsable(BattleState state, Combatant actor, SkillDefinition skill)
    {
        if (skill.EffectsOnHit.Any(effect => effect.Type == EffectType.SummonEnemy) && !CanSummonEnemy(state))
        {
            return false;
        }

        var use = skill.Use;
        if (use is null)
        {
            return true;
        }

        if (use.FirstActionOnly && actor.PassiveRuntime.ActionsTakenThisTurn > 0)
        {
            return false;
        }

        if (use.LivingAlliesBelow > 0)
        {
            var prefix = use.AllyArchetypePrefix ?? string.Empty;
            var living = LivingOtherAllies(state, actor)
                .Count(other => ArchetypeOf(other).StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            if (living >= use.LivingAlliesBelow)
            {
                return false;
            }
        }

        if (use.MinLivingOtherAllies > 0 && LivingOtherAllies(state, actor).Count() < use.MinLivingOtherAllies)
        {
            return false;
        }

        if (use.MinCorruption > 0 && state.CorruptionValue < use.MinCorruption)
        {
            return false;
        }

        if (use.SelfHpBelowFlat > 0 && actor.Health.CurrentHp >= use.SelfHpBelowFlat)
        {
            return false;
        }

        if (use.RequiresAllyDiedSinceLastUse)
        {
            var baseline = actor.PassiveRuntime.DeadAlliesAtLastUseBySkillId.GetValueOrDefault(skill.Id);
            if (CountDeadAllies(state, actor) <= baseline)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Records the dead-ally baseline after a skill that checks <see cref="SkillUseCondition.RequiresAllyDiedSinceLastUse"/>.</summary>
    public static void RecordSkillUsed(BattleState state, Combatant actor, SkillDefinition skill)
    {
        if (skill.Use?.RequiresAllyDiedSinceLastUse == true)
        {
            actor.PassiveRuntime.DeadAlliesAtLastUseBySkillId[skill.Id] = CountDeadAllies(state, actor);
        }
    }

    /// <summary>Adds the per-Corruption-Tier gain to a freshly templated combatant. The tier is fixed on first use for the fight.</summary>
    public static void ApplyTierGain(BattleState state, Combatant combatant, EnemyDefinition template)
    {
        if (template.TierGain is null)
        {
            return;
        }

        state.FixedBossTier ??= state.CorruptionTier;
        var tier = state.FixedBossTier.Value;
        if (tier <= 0)
        {
            return;
        }

        var gain = template.TierGain;
        var maxHp = combatant.Health.MaxHp + (gain.MaxHp * tier);
        combatant.Health = new HealthComponent
        {
            CurrentHp = maxHp,
            MaxHp = maxHp,
            IsDead = false,
            IsDeathblowPending = false,
        };
        combatant.Stats = new StatsComponent
        {
            Speed = combatant.Stats.Speed,
            Accuracy = combatant.Stats.Accuracy,
            CritChance = combatant.Stats.CritChance,
            DefenseChance = combatant.Stats.DefenseChance + (gain.DefenseChance * tier),
        };
        combatant.PassiveRuntime.BattleCritChanceAdditive += gain.CritChance * tier;
        combatant.PassiveRuntime.BattleAccuracyAdditive += gain.Accuracy * tier;
    }

    /// <summary>Extra copy of the global tier bonus for allies of a living DoubleTierBonusForAllies holder.</summary>
    public static bool HasDoubledTierBonus(BattleState state, Combatant actor)
    {
        var roster = actor.Position.Side == Side.Allies ? state.Allies : state.Enemies;
        foreach (var holder in roster)
        {
            if (holder.Health.IsDead || ReferenceEquals(holder, actor))
            {
                continue;
            }

            if (PassiveRuleApplier.EnumerateActivePassives(holder, state)
                .Any(passive => passive.EffectKind == PassiveEffectKind.DoubleTierBonusForAllies))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Ankoku passive: at 0 HP sacrifice a random living ally and continue with that ally's current HP.
    /// Returns true when the victim survives (caller must not mark it dead).
    /// </summary>
    internal static bool TryReviveBySacrifice(
        BattleState state,
        Combatant victim,
        BattleCombatEventEmitter? emitter)
    {
        if (!PassiveRuleApplier.EnumerateActivePassives(victim, state)
                .Any(passive => passive.EffectKind == PassiveEffectKind.ReviveBySacrifice))
        {
            return false;
        }

        var candidates = LivingOtherAllies(state, victim).ToList();
        if (candidates.Count == 0)
        {
            return false;
        }

        var sacrifice = candidates[state.PassiveTriggerRandom.Next(0, candidates.Count)];
        var revivedHp = Math.Clamp(sacrifice.Health.CurrentHp, 1, victim.Health.MaxHp);
        sacrifice.Health.CurrentHp = 0;
        sacrifice.Health.IsDead = true;
        victim.Health.CurrentHp = revivedHp;
        emitter?.Emit(state, BattleEventType.CombatantDied, actorId: victim.Identity.Id, targetId: sacrifice.Identity.Id);
        emitter?.Emit(
            state,
            BattleEventType.PassiveCombatNarrative,
            actorId: victim.Identity.Id,
            targetId: victim.Identity.Id,
            passiveEffectKindName: PassiveEffectKind.ReviveBySacrifice.ToString(),
            passiveAuxInt: revivedHp);
        return true;
    }

    /// <summary>Changes the corruption bar (may be negative or absolute) and emits CorruptionAdjusted.</summary>
    internal static void ChangeCorruption(
        BattleState state,
        BattleCombatEventEmitter? emitter,
        double delta,
        string actorId,
        string skillId)
    {
        if (double.IsNaN(delta) || double.IsInfinity(delta) || Math.Abs(delta) < 1e-12)
        {
            return;
        }

        var previousTier = CorruptionTierCalculator.GetTier(state.CorruptionValue);
        state.CorruptionValue = Math.Max(CorruptionRules.MinCorruptionValue, state.CorruptionValue + delta);
        emitter?.Emit(
            state,
            BattleEventType.CorruptionAdjusted,
            actorId: actorId,
            skillId: skillId,
            corruptionDelta: delta,
            previousCorruptionTier: previousTier);
    }

    /// <summary>Applies corruption deltas queued by passives (they have no emitter).</summary>
    internal static void DrainPendingCorruption(BattleState state, BattleCombatEventEmitter emitter, string actorId)
    {
        if (state.PendingCorruptionDeltas.Count == 0)
        {
            return;
        }

        var pending = state.PendingCorruptionDeltas.ToList();
        state.PendingCorruptionDeltas.Clear();
        foreach (var delta in pending)
        {
            // The value was already applied by the passive; only report it.
            var previousTier = CorruptionTierCalculator.GetTier(state.CorruptionValue - delta);
            emitter.Emit(
                state,
                BattleEventType.CorruptionAdjusted,
                actorId: actorId,
                corruptionDelta: delta,
                previousCorruptionTier: previousTier);
        }
    }
}
