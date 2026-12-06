using Game.Core.Abstractions;
using Game.Core.Analytics;
using Game.Core.Data;
using Game.Core.Domain;
using Game.Core.Engine;
using Game.Core.Models;

namespace Game.Tests;

/// <summary>Common-enemy roster (#226): catalog integrity plus one test per non-trivial passive / capability.</summary>
public sealed class EnemyCommonRosterTests
{
    private static readonly string[] CommonEnemyIds =
    [
        "miner", "miner_agate", "miner_amethyst", "miner_emerald", "extranger", "trap_chest",
        "obsticken", "corvus", "fairy_burnt", "fairy_ghost", "fairy_plant", "fairy_rotten",
        "beacon", "suila", "forged_robot",
    ];

    private static readonly string[] ControlTokens = ["Hypnosis", "Dizzy", "Confusion"];

    [Fact]
    public void Catalog_EveryCommonEnemy_HasFourRoleSkills_AndSpiderIsGone()
    {
        var enemies = CombatDataLoader.LoadEnemies(CombatDataLoader.ResolveDefaultEnemiesPath())
            .ToDictionary(enemy => enemy.Id, StringComparer.Ordinal);
        var skills = CombatDataLoader.LoadSkills(CombatDataLoader.ResolveDefaultSkillsPath())
            .ToDictionary(skill => skill.Id, StringComparer.Ordinal);
        var passives = CombatDataLoader.LoadPassives(CombatDataLoader.ResolveDefaultPassivesPath())
            .Select(passive => passive.Id).ToHashSet(StringComparer.Ordinal);

        foreach (var enemyId in CommonEnemyIds)
        {
            var enemy = enemies[enemyId];
            Assert.Equal(
                [SkillRole.Weak, SkillRole.Strong, SkillRole.WeakSpecial, SkillRole.StrongSpecial],
                enemy.Skills.Select(id => skills[id].Role));
            Assert.All(enemy.PassiveIds, passiveId => Assert.Contains(passiveId, passives));
        }

        Assert.DoesNotContain("enemy_stunner_spider", enemies.Keys);
        Assert.DoesNotContain("spider_bite", skills.Keys);
        Assert.Empty(BattleFactory.DefaultEnemySkillIds);
        Assert.NotEmpty(enemies["corrupted_fairy"].Skills);

        Assert.Equal(60, enemies["miner"].BaseHealth.MaxHp);
        Assert.Equal(0.25, enemies["miner"].BaseStats.DefenseChance);
        Assert.Equal(1.0, enemies["trap_chest"].BaseStats.CritChance);
        Assert.Equal(22, enemies["fairy_plant"].BaseHealth.MaxHp);
        Assert.Equal(27, enemies["forged_robot"].BaseHealth.MaxHp);
    }

    [Fact]
    public void Catalog_MinerVariants_ScaleAsSpecified()
    {
        var skills = CombatDataLoader.LoadSkills(CombatDataLoader.ResolveDefaultSkillsPath())
            .ToDictionary(skill => skill.Id, StringComparer.Ordinal);

        Assert.Equal(7, skills["miner_agate_weak_special"].BaseDamage.Min);
        Assert.All(skills["miner_agate_strong_special"].EffectsOnHit, effect => Assert.Equal(2, effect.Stacks));

        var amethystWeak = skills["miner_amethyst_weak"];
        Assert.Equal(3, amethystWeak.BaseDamage.Min);
        Assert.Equal(0.5, amethystWeak.EffectsOnHit[0].Chance, 3);
        Assert.Equal(2, amethystWeak.EffectsOnHit[0].Stacks);

        var emeraldStrong = skills["miner_emerald_strong"];
        Assert.Equal(5, emeraldStrong.BaseDamage.Min);
        Assert.Equal(0.7, emeraldStrong.Accuracy, 3);
        Assert.Equal(0.75, emeraldStrong.EffectsOnHit[0].Chance, 3);
        Assert.Equal(1.1, skills["miner_emerald_strong_special"].Accuracy, 3);
    }

    [Fact]
    public void Loader_RejectsEnemyWithoutSkills()
    {
        var path = Path.Combine(Path.GetTempPath(), $"enemies_{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """
            [{ "id": "bare", "name": "Bare", "size": 1,
               "baseStats": { "speed": 1, "accuracy": 1, "critChance": 0 },
               "baseHealth": { "currentHp": 1, "maxHp": 1 },
               "resistances": { "burnRes": 0, "blightRes": 0, "moveRes": 0, "stunRes": 0, "deathblowRes": 0 },
               "skills": [], "aiPolicy": "KillThenWeighted" }]
            """);
        try
        {
            Assert.Throws<InvalidDataException>(() => CombatDataLoader.LoadEnemies(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void BleedDot_UsesBleedResistance_NotBlight()
    {
        var battle = CreateBattle(["obsticken"], extraSkills: [BleedSkill()]);
        battle.Enemies[0].Resistances = new ResistanceComponent
        {
            BurnRes = 0, BlightRes = 0, BleedRes = 1.0, MoveRes = 0, StunRes = 0, DeathblowRes = 0,
        };

        var collector = Resolve(battle, new ConstRandomSource(0.5), battle.Allies[0], battle.Enemies[0], "test_bleed");

        Assert.DoesNotContain(collector.Events, evt => evt.EventType == BattleEventType.DotInflicted);
    }

    [Fact]
    public void Miner_Passive_GainsTwoDefense_OnlyWhenHeroDealsOneToFiveFinalDamage()
    {
        var battle = CreateBattle(["miner"], extraSkills: [HeroHit("test_hit_3", 3), HeroHit("test_hit_20", 20)]);
        var miner = battle.Enemies[0];

        Resolve(battle, new ConstRandomSource(0.99), battle.Allies[0], miner, "test_hit_20");
        Assert.Equal(0, miner.Tokens.GetStacks(TokenType.Defense));

        Resolve(battle, new ConstRandomSource(0.99), battle.Allies[0], miner, "test_hit_3");
        Assert.Equal(2, miner.Tokens.GetStacks(TokenType.Defense));
    }

    [Fact]
    public void Extranger_Passive_AddsTenPercentDamagePerCorrosionStackOnTarget()
    {
        var plain = CreateBattle(["extranger"]);
        plain.Allies[0].ElementAffinity = new ElementAffinityComponent { Element = ElementType.None };
        var plainCollector = Resolve(plain, new ConstRandomSource(0.99), plain.Enemies[0], plain.Allies[0], "extranger_weak");

        var corroded = CreateBattle(["extranger"]);
        corroded.Allies[0].ElementAffinity = new ElementAffinityComponent { Element = ElementType.None };
        corroded.Allies[0].Tokens.Add(TokenType.Corrosion, 10);
        var corrodedCollector = Resolve(corroded, new ConstRandomSource(0.99), corroded.Enemies[0], corroded.Allies[0], "extranger_weak");

        var baseDamage = DamageDealt(plainCollector);
        Assert.Equal(5, baseDamage);
        Assert.Equal(10, DamageDealt(corrodedCollector));
    }

    [Fact]
    public void Extranger_DamagelessSkill_StillRollsAccuracy()
    {
        var battle = CreateBattle(["extranger"]);

        Resolve(battle, new ConstRandomSource(0.99), battle.Enemies[0], battle.Allies[0], "extranger_weak_special");
        Assert.Equal(0, battle.Allies[0].Tokens.GetStacks(TokenType.Corrosion));

        Resolve(battle, new ConstRandomSource(0.0), battle.Enemies[0], battle.Allies[0], "extranger_weak_special");
        Assert.Equal(5, battle.Allies[0].Tokens.GetStacks(TokenType.Corrosion));
    }

    [Fact]
    public void TrapChest_Passive_MakesEveryHitCritical_WhileAlive_AndStrongSpecialScalesWithBleeding()
    {
        var battle = CreateBattle(["trap_chest", "obsticken"], extraSkills: [HeroHit("test_hit_3", 3)]);
        var collector = Resolve(battle, new ConstRandomSource(0.99), battle.Allies[0], battle.Enemies[1], "test_hit_3");
        Assert.Contains(collector.Events, evt => evt.EventType == BattleEventType.DamageApplied && evt.IsCrit);

        var clean = CreateBattle(["trap_chest"]);
        var cleanDamage = DamageDealt(Resolve(clean, new ConstRandomSource(0.0), clean.Enemies[0], clean.Allies[0], "trap_chest_strong_special"));
        var bleeding = CreateBattle(["trap_chest"]);
        bleeding.Allies[0].Tokens.Add(TokenType.Bleeding, 3);
        var bleedingDamage = DamageDealt(Resolve(bleeding, new ConstRandomSource(0.0), bleeding.Enemies[0], bleeding.Allies[0], "trap_chest_strong_special"));
        Assert.True(bleedingDamage >= cleanDamage * 2, $"{bleedingDamage} vs {cleanDamage}");
        Assert.Equal(3, bleeding.Allies[0].Tokens.GetStacks(TokenType.Bleeding));
    }

    [Fact]
    public void Fairy_WeakSpecial_GivesVariantBuffToSelf_AndEndOfTurnPassiveAddsPermaStrength()
    {
        var battle = CreateBattle(["fairy_plant"]);
        var fairy = battle.Enemies[0];

        var collector = Resolve(battle, new ConstRandomSource(0.0), fairy, fairy, "fairy_plant_weak_special");

        Assert.Equal(4, TokenStacksApplied(collector, fairy, "Regeneration"));
        Assert.Equal(1, fairy.Tokens.GetStacks(TokenType.PermaStrength));
    }

    [Fact]
    public void Beacon_Passive_GainsPermaStrengthPerSkillHitReceived()
    {
        var battle = CreateBattle(["beacon"], extraSkills: [HeroHit("test_hit_3", 3)]);
        var beacon = battle.Enemies[0];

        Resolve(battle, new ConstRandomSource(0.99), battle.Allies[0], beacon, "test_hit_3");
        Resolve(battle, new ConstRandomSource(0.99), battle.Allies[0], beacon, "test_hit_3");

        Assert.Equal(2, beacon.Tokens.GetStacks(TokenType.PermaStrength));
    }

    [Fact]
    public void Beacon_WeakSpecial_ControlsEveryoneOnTheField_IncludingItself()
    {
        var battle = CreateBattle(["beacon", "obsticken"], allyCount: 2);

        var collector = Resolve(battle, new ConstRandomSource(0.0), battle.Enemies[0], battle.Allies[0], "beacon_weak_special");

        var controlled = collector.Events
            .Where(evt => evt.EventType == BattleEventType.TokenApplied && ControlTokens.Contains(evt.TokenType))
            .Select(evt => evt.TargetId)
            .ToList();
        Assert.Equal(battle.GetAllCombatants().Select(c => c.Identity.Id).Order(), controlled.Order());
    }

    [Fact]
    public void Beacon_StrongSpecial_HealsTenOnHit()
    {
        var battle = CreateBattle(["beacon"]);
        var beacon = battle.Enemies[0];
        beacon.Health.CurrentHp = 20;

        Resolve(battle, new ConstRandomSource(0.0), beacon, battle.Allies[0], "beacon_strong_special");

        Assert.Equal(30, beacon.Health.CurrentHp);
    }

    [Fact]
    public void Suila_Passive_MultipliesAppliedStacksBy1_5RoundedUp_OnEveryLandedHit()
    {
        var battle = CreateBattle(["suila"]);
        var suila = battle.Enemies[0];

        var collector = Resolve(battle, new ConstRandomSource(0.0), suila, battle.Allies[0], "suila_weak_special");

        // 2 landed hits x 1 buff x ceil(1 * 1.5) = 4 stacks on herself (per-hit self effect passes the skill-wide gate).
        Assert.Equal(4, TokenStacksApplied(collector, suila, "Strength", "Defense", "Dexterity", "Stealth"));
    }

    [Fact]
    public void ForgedRobot_Passive_GainsTwoRegeneration_WhenHitByHeroWithBurn()
    {
        var battle = CreateBattle(["forged_robot"], extraSkills: [HeroHit("test_hit_3", 3)]);
        var robot = battle.Enemies[0];

        Resolve(battle, new ConstRandomSource(0.99), battle.Allies[0], robot, "test_hit_3");
        Assert.Equal(0, robot.Tokens.GetStacks(TokenType.Regeneration));

        battle.Allies[0].Tokens.Add(TokenType.Burn, 1);
        Resolve(battle, new ConstRandomSource(0.99), battle.Allies[0], robot, "test_hit_3");
        Assert.Equal(2, robot.Tokens.GetStacks(TokenType.Regeneration));
    }

    private static BattleState CreateBattle(
        string[] enemyIds,
        int allyCount = 1,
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
            allyCount: allyCount,
            enemyCount: enemyIds.Length,
            passivesById: passives,
            enemyDefinitionsById: definitions);
        for (var i = 0; i < enemyIds.Length; i++)
        {
            Assert.True(EnemySpawnHelper.TryApplyEnemyArchetypeToCombatant(battle, battle.Enemies[i], enemyIds[i], []));
        }

        return battle;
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

    private static int TokenStacksApplied(CombatEventCollector collector, Combatant recipient, params string[] tokens) =>
        collector.Events
            .Where(evt => evt.EventType == BattleEventType.TokenApplied &&
                          evt.TargetId == recipient.Identity.Id &&
                          tokens.Contains(evt.TokenType))
            .Sum(evt => evt.TokenDelta);

    private static int DamageDealt(CombatEventCollector collector) =>
        collector.Events.Where(evt => evt.EventType == BattleEventType.DamageApplied).Sum(evt => evt.DamageAmount);

    private static SkillDefinition HeroHit(string id, int damage) =>
        new()
        {
            Id = id, Name = id, Element = ElementType.None, Type = "Active",
            BaseDamage = new DamageRange { Min = damage, Max = damage },
            BaseCritChance = 0, Accuracy = 1.0, CorruptionCost = 0,
        };

    private static SkillDefinition BleedSkill() =>
        new()
        {
            Id = "test_bleed", Name = "Bleed", Element = ElementType.None, Type = "Active",
            BaseDamage = new DamageRange { Min = 0, Max = 0 }, BaseCritChance = 0, Accuracy = 1.0, CorruptionCost = 0,
            EffectsOnHit = [new EffectSpec { Type = EffectType.ApplyDot, Dot = DotType.Bleed, Potency = 2, Duration = 2 }],
        };

    private sealed class ConstRandomSource(double value) : IRandomSource
    {
        public int Next(int minValue, int maxValue) => minValue;

        public double NextDouble() => value;
    }
}
