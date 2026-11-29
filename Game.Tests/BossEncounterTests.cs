using Game.Core.Abstractions;
using Game.Core.Analytics;
using Game.Core.Data;
using Game.Core.Domain;
using Game.Core.Engine;
using Game.Core.Models;

namespace Game.Tests;

/// <summary>Bosses (#229): Escort, multi-action, Uniques, field cap, tier gain, sacrifice revive, Siphon, one passive per boss.</summary>
public sealed class BossEncounterTests
{
    [Fact]
    public void Catalog_HorseBossIsGone_AndBossesDefineFourPowerSkillsAndOneUnique()
    {
        var enemies = CombatDataLoader.LoadEnemies(CombatDataLoader.ResolveDefaultEnemiesPath())
            .ToDictionary(enemy => enemy.Id, StringComparer.Ordinal);
        var skills = CombatDataLoader.LoadSkills(CombatDataLoader.ResolveDefaultSkillsPath())
            .ToDictionary(skill => skill.Id, StringComparer.Ordinal);

        Assert.DoesNotContain("horse_boss", enemies.Keys);
        Assert.DoesNotContain(skills.Keys, id => id.StartsWith("horse_boss", StringComparison.Ordinal));
        foreach (var bossId in new[] { "mutated_steed", "chimera", "ankoku_matsuda" })
        {
            var boss = enemies[bossId];
            Assert.Equal(4, boss.Skills.Count(id => skills[id].Role == SkillRole.Power));
            Assert.Single(boss.Skills, id => skills[id].Role == SkillRole.Unique);
            Assert.Equal(4, boss.PassiveIds.Count);
        }

        Assert.Equal(2, enemies["mutated_steed"].ActionsPerTurn);
        Assert.Equal(3, enemies["chimera"].ActionsPerTurn);
        Assert.Equal(2, enemies["ankoku_matsuda"].ActionsPerTurn);
    }

    [Fact]
    public void Encounters_StartWithTheCorrectEscort_AndTierGainFixedAtBattleStart()
    {
        var steed = CreateBossBattle("mutated_steed", corruption: 70); // tier 2
        var archetypes = steed.Enemies.Select(BossRules.ArchetypeOf).ToList();
        Assert.Equal("mutated_steed", archetypes[0]);
        var fairies = archetypes.Skip(1).ToList();
        Assert.All(fairies, id => Assert.StartsWith("fairy_", id));
        Assert.Equal(3, fairies.Distinct().Count());
        Assert.Equal(200, steed.Enemies[0].Health.MaxHp); // 100 + 50 * tier 2
        Assert.Equal(0.18, steed.Enemies[0].Stats.DefenseChance, 3);
        Assert.Equal(0.04, steed.Enemies[0].PassiveRuntime.BattleCritChanceAdditive, 3);
        Assert.Equal(0.06, steed.Enemies[0].PassiveRuntime.BattleAccuracyAdditive, 3);
        Assert.Equal(2, steed.Enemies[0].AI!.ActionsPerTurn);

        var chimera = CreateBossBattle("chimera");
        Assert.Equal(
            ["chimera", "extranger", "extranger", "trap_chest"],
            chimera.Enemies.Select(BossRules.ArchetypeOf));
        Assert.Equal(180, chimera.Enemies[0].Health.MaxHp);

        var ankoku = CreateBossBattle("ankoku_matsuda", corruption: 70);
        Assert.Equal(
            ["ankoku_matsuda", "chimera", "mutated_steed", "mutated_steed"],
            ankoku.Enemies.Select(BossRules.ArchetypeOf));
        Assert.Equal(380 + 120, ankoku.Enemies[0].Health.MaxHp);
        Assert.Equal(180 + 60, ankoku.Enemies[1].Health.MaxHp); // escort gains the same fixed tier
        Assert.Contains("mutated_steed_unique", ankoku.Enemies[2].SkillLoadout.Skills); // Uniques stay active
        Assert.DoesNotContain(ankoku.Enemies.Skip(2).Select(BossRules.ArchetypeOf), id => id.StartsWith("fairy_", StringComparison.Ordinal));

        ankoku.CorruptionValue = 250;
        Assert.Equal(2, ankoku.FixedBossTier);
        EnemySpawnHelper.TryApplyEnemyArchetypeToCombatant(ankoku, ankoku.Enemies[3], "mutated_steed", []);
        Assert.Equal(200, ankoku.Enemies[3].Health.MaxHp);
    }

    [Fact]
    public void ActionsPerTurn_SteedTwo_ChimeraThree_AnkokuMandatoryChaosOnce()
    {
        foreach (var (bossId, expected) in new[] { ("mutated_steed", 2), ("chimera", 3) })
        {
            var battle = CreateBossBattle(bossId);
            var simulator = new BattleSimulator(new SeededRandomSource(7), new CombatEventCollector());
            Assert.Equal(expected, PlayTurn(battle, simulator, battle.Enemies[0], out _));
        }

        var ankoku = CreateBossBattle("ankoku_matsuda");
        var ankokuCollector = new CombatEventCollector();
        var ankokuSimulator = new BattleSimulator(new SeededRandomSource(3), ankokuCollector);
        PlayTurn(ankoku, ankokuSimulator, ankoku.Enemies[0], out var used);
        Assert.Equal(1, used.Count(id => id == "ankoku_matsuda_skill4"));
        Assert.Contains("ankoku_matsuda_skill4", used.Take(2));
    }

    [Fact]
    public void AnkokuMatsuda_CaosControlado_UsedOncePerTurn_EvenAfterItGrantsItselfBonusAction()
    {
        var battle = CreateBossBattle("ankoku_matsuda");
        var ankoku = battle.Enemies[0];
        var simulator = new BattleSimulator(new ConstRandomSource(0.0), new CombatEventCollector());

        PlayTurn(battle, simulator, ankoku, out var used);

        Assert.Equal(1, used.Count(id => id == "ankoku_matsuda_skill4"));
        Assert.True(used.Count > 1, "Caos controlado grants a BonusAction that Ankoku must spend on another skill.");
    }

    [Fact]
    public void Relincho_OnlyFirstActionAndUnderThreeFairies_SummonsFairy_BuffsTeam_SpendsAllActions()
    {
        var battle = CreateBossBattle("mutated_steed");
        var steed = battle.Enemies[0];
        var simulator = new BattleSimulator(new ConstRandomSource(0.0), new CombatEventCollector());
        var relincho = battle.SkillsById["mutated_steed_unique"];

        Assert.False(BossRules.IsUsable(battle, steed, relincho)); // 3 fairies alive

        battle.Enemies[1].Health.IsDead = true;
        battle.Enemies[1].Health.CurrentHp = 0;
        Assert.True(simulator.TryPrepareActorTurn(battle, steed));
        Assert.Equal(1, steed.Tokens.GetStacks(TokenType.BonusAction));
        Assert.True(BossRules.IsUsable(battle, steed, relincho));

        simulator.ResolveChosenAction(battle, new ChosenAction
        {
            Actor = steed, Target = steed, Skill = relincho, ActionType = ActionType.Skill,
        });

        Assert.Equal(3, battle.Enemies.Count(enemy => !enemy.Health.IsDead && BossRules.ArchetypeOf(enemy).StartsWith("fairy_")));
        Assert.Equal(1, steed.Tokens.GetStacks(TokenType.PermaStrength));
        Assert.All(battle.Enemies.Where(enemy => !enemy.Health.IsDead), enemy =>
            Assert.Equal(1, enemy.Tokens.GetStacks(TokenType.PermaStrength)));
        Assert.Equal(0, steed.Tokens.GetStacks(TokenType.BonusAction));
        Assert.False(BattleSimulator.ShouldActorRetainTurn(steed));

        battle.Enemies[2].Health.IsDead = true;
        Assert.False(BossRules.IsUsable(battle, steed, relincho)); // no longer the first action
    }

    [Fact]
    public void HuntingParty_SummonsTrapChestOrExtranger_OncePerDeath_FirstActionOnly()
    {
        var battle = CreateBossBattle("chimera");
        var chimera = battle.Enemies[0];
        var simulator = new BattleSimulator(new ConstRandomSource(0.0), new CombatEventCollector());
        var unique = battle.SkillsById["chimera_unique"];
        Assert.False(BossRules.IsUsable(battle, chimera, unique));

        battle.Enemies[1].Health.IsDead = true; // an Extranger died; Trap Chest still alive
        battle.Enemies[1].Health.CurrentHp = 0;
        Assert.True(simulator.TryPrepareActorTurn(battle, chimera));
        var chosen = simulator.ChooseAiAction(battle, chimera);
        Assert.Equal("chimera_unique", chosen!.Skill.Id);
        simulator.ResolveChosenAction(battle, chosen);
        Assert.Equal("extranger", BossRules.ArchetypeOf(battle.Enemies[1]));
        Assert.False(battle.Enemies[1].Health.IsDead);
        Assert.False(BossRules.IsUsable(battle, chimera, unique)); // nothing died since

        battle.Enemies[3].Health.IsDead = true; // the Trap Chest died
        battle.Enemies[3].Health.CurrentHp = 0;
        chimera.PassiveRuntime.BeginTurn();
        Assert.True(BossRules.IsUsable(battle, chimera, unique));
        simulator.ResolveChosenAction(battle, new ChosenAction
        {
            Actor = chimera, Target = chimera, Skill = unique, ActionType = ActionType.Skill,
        });
        Assert.Equal("trap_chest", BossRules.ArchetypeOf(battle.Enemies[3]));

        battle.Enemies[2].Health.IsDead = true;
        Assert.False(BossRules.IsUsable(battle, chimera, unique)); // already acted this turn
    }

    [Fact]
    public void Devour_NeedsThreeLivingAllies_AndHealsDamageDealt()
    {
        var battle = CreateBossBattle("chimera");
        var chimera = battle.Enemies[0];
        var devour = battle.SkillsById["chimera_skill1"];
        Assert.True(BossRules.IsUsable(battle, chimera, devour));

        chimera.Health.CurrentHp = 100;
        var collector = Resolve(battle, new ConstRandomSource(0.0), chimera, battle.Allies[0], "chimera_skill1");
        Assert.True(DamageDealt(collector) > 0);
        Assert.Equal(100 + DamageDealt(collector), chimera.Health.CurrentHp);

        battle.Enemies[1].Health.IsDead = true;
        Assert.False(BossRules.IsUsable(battle, chimera, devour));
    }

    [Fact]
    public void Siphon_NeedsBarAtLeast200AndHpBelow250_ResetsBarAndHeals100()
    {
        var battle = CreateBossBattle("ankoku_matsuda");
        var ankoku = battle.Enemies[0];
        var siphon = battle.SkillsById["ankoku_matsuda_unique"];

        battle.CorruptionValue = 199;
        ankoku.Health.CurrentHp = 100;
        Assert.False(BossRules.IsUsable(battle, ankoku, siphon));
        battle.CorruptionValue = 230;
        ankoku.Health.CurrentHp = 250;
        Assert.False(BossRules.IsUsable(battle, ankoku, siphon));
        ankoku.Health.CurrentHp = 249;
        Assert.True(BossRules.IsUsable(battle, ankoku, siphon));

        Resolve(battle, new ConstRandomSource(0.0), ankoku, ankoku, "ankoku_matsuda_unique");
        Assert.Equal(100, battle.CorruptionValue);
        Assert.Equal(349, ankoku.Health.CurrentHp);
    }

    [Fact]
    public void SummonWithFullField_FailsWithoutSpawning_AndSummonSkillIsUnusable()
    {
        var battle = CreateBossBattle("chimera");
        var chimera = battle.Enemies[0];
        var collector = new CombatEventCollector();
        Assert.False(BossRules.CanSummonEnemy(battle));

        new BattleSimulator(new ConstRandomSource(0.0), collector).ResolveChosenAction(battle, new ChosenAction
        {
            Actor = chimera, Target = chimera, Skill = battle.SkillsById["chimera_unique"], ActionType = ActionType.Skill,
        });
        Assert.DoesNotContain(collector.Events, evt => evt.EventType == BattleEventType.CombatantSpawned);
        Assert.Equal(4, battle.Enemies.Count(enemy => !enemy.Health.IsDead));

        battle.Enemies[2].Health.IsDead = true;
        Assert.True(BossRules.CanSummonEnemy(battle));
    }

    [Fact]
    public void Ankoku_RevivesBySacrificingAllies_UntilNoneLeft_AndHeroHitsFeedCorruption()
    {
        var battle = CreateBossBattle("ankoku_matsuda", extraSkills: [HeroHit("test_hit_999", 999)]);
        var ankoku = battle.Enemies[0];
        var escort = battle.Enemies.Skip(1).ToList();
        escort[0].Health.CurrentHp = 10;
        escort[1].Health.CurrentHp = 20;
        escort[2].Health.CurrentHp = 30;
        var random = new ConstRandomSource(0.99);

        for (var sacrifice = 1; sacrifice <= 3; sacrifice++)
        {
            var hpBefore = escort.ToDictionary(unit => unit, unit => unit.Health.CurrentHp);
            var deadBefore = escort.Where(unit => unit.Health.IsDead).ToHashSet();
            Resolve(battle, random, battle.Allies[0], ankoku, "test_hit_999");
            Assert.False(ankoku.Health.IsDead);
            Assert.Equal(sacrifice, escort.Count(unit => unit.Health.IsDead));
            var newlyDead = escort.Single(unit => unit.Health.IsDead && !deadBefore.Contains(unit));
            Assert.Equal(hpBefore[newlyDead], ankoku.Health.CurrentHp);
        }

        Assert.Equal(6, battle.CorruptionValue); // +2% per damaging hero hit
        Resolve(battle, random, battle.Allies[0], ankoku, "test_hit_999");
        Assert.True(ankoku.Health.IsDead);
    }

    [Fact]
    public void Passive_Steed_GainsStrengthWhenAnAllyReceivesABuff()
    {
        var battle = CreateBossBattle("mutated_steed");
        var steed = battle.Enemies[0];
        var fairy = battle.Enemies[1];
        var weakSpecial = $"{BossRules.ArchetypeOf(fairy)}_weak_special";

        Resolve(battle, new ConstRandomSource(0.0), fairy, fairy, weakSpecial);

        Assert.Equal(1, steed.Tokens.GetStacks(TokenType.Strength));
    }

    [Fact]
    public void Passive_Chimera_ControlledInstabilityRisesOnDamageAndFallsOnSkillUse()
    {
        var battle = CreateBossBattle("chimera", extraSkills: [HeroHit("test_hit_3", 3)]);
        var chimera = battle.Enemies[0];

        Resolve(battle, new ConstRandomSource(0.99), battle.Allies[0], chimera, "test_hit_3");
        Assert.Equal(1, chimera.Tokens.GetStacks(TokenType.ControlledInstability));

        Resolve(battle, new ConstRandomSource(0.99), chimera, battle.Allies[0], "chimera_skill3");
        Assert.Equal(0, chimera.Tokens.GetStacks(TokenType.ControlledInstability));
    }

    [Fact]
    public void Passive_Ankoku_BuffsTeamAndDebuffsHeroesOnDamage_AndRayRaisesCorruption()
    {
        var battle = CreateBossBattle("ankoku_matsuda");
        var ankoku = battle.Enemies[0];

        Resolve(battle, new ConstRandomSource(0.0), ankoku, battle.Allies[0], "ankoku_matsuda_skill1");

        Assert.Equal(8, battle.CorruptionValue);
        Assert.True(battle.Allies[0].Tokens.Entries.Any(entry => entry.Stacks > 0), "hero should carry a random debuff");
        Assert.True(battle.Enemies[1].Tokens.Entries.Any(entry => entry.Stacks > 0), "the team should carry the random buff");
    }

    [Fact]
    public void Passive_Ankoku_DoublesTierAccuracyBonusForAllies()
    {
        var battle = CreateBossBattle("ankoku_matsuda", corruption: 40, extraSkills: [HeroHit("test_hit_3", 3)]);
        var chimera = battle.Enemies[1];
        var skill = new SkillDefinition
        {
            Id = "probe", Name = "probe", Element = ElementType.None, Type = "Active",
            BaseDamage = new DamageRange { Min = 1, Max = 1 }, BaseCritChance = 0, Accuracy = 0.3,
        };

        var withAnkoku = CombatDamageCalculator.ComputeEffectiveHitChanceFraction(battle, chimera, battle.Allies[0], skill);
        battle.Enemies[0].Health.IsDead = true;
        var withoutAnkoku = CombatDamageCalculator.ComputeEffectiveHitChanceFraction(battle, chimera, battle.Allies[0], skill);

        var tierBonus = battle.BalanceConfig.GetTierModifiers(battle.CorruptionTier).GlobalAccuracyBonus;
        Assert.True(tierBonus > 0);
        Assert.Equal(tierBonus, withAnkoku - withoutAnkoku, 3);
    }

    private static BattleState CreateBossBattle(
        string bossId,
        double corruption = 0,
        IReadOnlyList<SkillDefinition>? extraSkills = null)
    {
        var skills = CombatDataLoader.LoadSkills(CombatDataLoader.ResolveDefaultSkillsPath()).ToList();
        skills.AddRange(extraSkills ?? []);
        var passives = CombatDataLoader.LoadPassives(CombatDataLoader.ResolveDefaultPassivesPath())
            .ToDictionary(passive => passive.Id, StringComparer.Ordinal);
        var definitions = CombatDataLoader.BuildEnemyDefinitionIndex(
            CombatDataLoader.LoadEnemies(CombatDataLoader.ResolveDefaultEnemiesPath()));

        var battle = BattleFactory.CreateSampleBattle(
            skills,
            allyCount: 2,
            enemyCount: 4,
            corruptionValue: corruption,
            passivesById: passives,
            enemyDefinitionsById: definitions);
        foreach (var hero in battle.Allies)
        {
            hero.Health = new HealthComponent { CurrentHp = 9999, MaxHp = 9999 };
            hero.ElementAffinity = new ElementAffinityComponent { Element = ElementType.None };
        }

        var placed = EnemySpawnHelper.ApplyBossEncounter(battle, bossId, 0, new SeededRandomSource(5));
        Assert.Equal(4, placed.Count);
        return battle;
    }

    private static int PlayTurn(BattleState battle, BattleSimulator simulator, Combatant actor, out List<string> usedSkillIds)
    {
        usedSkillIds = [];
        Assert.True(simulator.TryPrepareActorTurn(battle, actor));
        var actions = 0;
        while (actions < 10)
        {
            var action = simulator.ChooseAiAction(battle, actor);
            if (action is null)
            {
                break;
            }

            usedSkillIds.Add(action.Skill.Id);
            simulator.ResolveChosenAction(battle, action);
            actions++;
            if (!BattleSimulator.ShouldActorRetainTurn(actor))
            {
                break;
            }

            actor.PassiveRuntime.ShouldRetainTurnForBonusAction = false;
            actor.Tokens.ConsumeOne(TokenType.BonusAction);
        }

        return actions;
    }

    private static CombatEventCollector Resolve(
        BattleState battle,
        IRandomSource random,
        Combatant actor,
        Combatant target,
        string skillId)
    {
        var collector = new CombatEventCollector();
        new BattleSimulator(random, collector).ResolveChosenAction(battle, new ChosenAction
        {
            Actor = actor,
            Target = target,
            Skill = battle.SkillsById[skillId],
            ActionType = ActionType.Skill,
        });
        return collector;
    }

    private static int DamageDealt(CombatEventCollector collector) =>
        collector.Events.Where(evt => evt.EventType == BattleEventType.DamageApplied).Sum(evt => evt.DamageAmount);

    private static SkillDefinition HeroHit(string id, int damage) =>
        new()
        {
            Id = id, Name = id, Element = ElementType.None, Type = "Active",
            BaseDamage = new DamageRange { Min = damage, Max = damage },
            BaseCritChance = 0, Accuracy = 1.0, CorruptionCost = 0,
        };

    private sealed class ConstRandomSource(double value) : IRandomSource
    {
        public int Next(int minValue, int maxValue) => minValue;

        public double NextDouble() => value;
    }
}
