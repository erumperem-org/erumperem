using Game.Core.Abstractions;
using Game.Core.Analytics;
using Game.Core.Data;
using Game.Core.Domain;
using Game.Core.Engine;
using Game.Core.Models;

namespace Game.Tests;

public sealed class EnemyRosterTests
{
    private static readonly string[] GenericBuffTokens = ["Strength", "Defense", "Dexterity", "Stealth"];
    private static readonly string[] GenericDebuffTokens = ["Weaken", "Vulnerability", "Clumsy", "Exposition"];

    [Fact]
    public void CanonicalCatalog_Obsticken_And_Corvus_HaveFourRoleSkills()
    {
        var enemies = CombatDataLoader.LoadEnemies(CombatDataLoader.ResolveDefaultEnemiesPath())
            .ToDictionary(enemy => enemy.Id, StringComparer.Ordinal);
        var skills = CombatDataLoader.LoadSkills(CombatDataLoader.ResolveDefaultSkillsPath())
            .ToDictionary(skill => skill.Id, StringComparer.Ordinal);

        foreach (var enemyId in new[] { "obsticken", "corvus" })
        {
            Assert.Equal(
                [$"{enemyId}_weak", $"{enemyId}_strong", $"{enemyId}_weak_special", $"{enemyId}_strong_special"],
                enemies[enemyId].Skills);
            Assert.Equal(SkillRole.Weak, skills[$"{enemyId}_weak"].Role);
            Assert.Equal(SkillRole.Strong, skills[$"{enemyId}_strong"].Role);
            Assert.Equal(SkillRole.WeakSpecial, skills[$"{enemyId}_weak_special"].Role);
            Assert.Equal(SkillRole.StrongSpecial, skills[$"{enemyId}_strong_special"].Role);
        }

        Assert.Equal(37, enemies["obsticken"].BaseHealth.MaxHp);
        Assert.Equal(0.09, enemies["obsticken"].BaseStats.DefenseChance);
        Assert.Equal(33, enemies["corvus"].BaseHealth.MaxHp);
        Assert.Equal(0.07, enemies["corvus"].BaseStats.DefenseChance);
    }

    [Fact]
    public void Obsticken_WeakSpecial_TwoLandedHits_BuffsOneRandomAllyPerHit()
    {
        var battle = CreateEnemyBattle("obsticken_weak_special");
        var collector = new CombatEventCollector();
        var simulator = new BattleSimulator(new ZeroRandomSource(), collector);

        simulator.ResolveChosenAction(battle, new ChosenAction
        {
            Actor = battle.Enemies[0],
            Target = battle.Allies[0],
            Skill = battle.SkillsById["obsticken_weak_special"],
            ActionType = ActionType.Skill,
        });

        Assert.Equal(2, TokenStacksApplied(collector, GenericBuffTokens));
    }

    [Fact]
    public void Corvus_WeakSpecial_TwoLandedHits_DebuffsTargetPerHit()
    {
        var battle = CreateEnemyBattle("corvus_weak_special");
        var collector = new CombatEventCollector();
        var simulator = new BattleSimulator(new ZeroRandomSource(), collector);

        simulator.ResolveChosenAction(battle, new ChosenAction
        {
            Actor = battle.Enemies[0],
            Target = battle.Allies[0],
            Skill = battle.SkillsById["corvus_weak_special"],
            ActionType = ActionType.Skill,
        });

        Assert.Equal(2, TokenStacksApplied(collector, GenericDebuffTokens));
    }

    [Fact]
    public void EnemyAi_PicksRoleSkillsWithWeights40_20_20_20()
    {
        var battle = CreateEnemyBattle(
            "obsticken_weak", "obsticken_strong", "obsticken_weak_special", "obsticken_strong_special");
        var simulator = new BattleSimulator(new SeededRandomSource(1234), new CombatEventCollector());
        var expected = new Dictionary<SkillRole, double>
        {
            [SkillRole.Weak] = 0.40,
            [SkillRole.Strong] = 0.20,
            [SkillRole.WeakSpecial] = 0.20,
            [SkillRole.StrongSpecial] = 0.20,
        };
        const int draws = 4000;

        var counts = expected.Keys.ToDictionary(role => role, _ => 0);
        for (var i = 0; i < draws; i++)
        {
            var action = simulator.ChooseAiAction(battle, battle.Enemies[0]);
            counts[action!.Skill.Role]++;
        }

        foreach (var (role, share) in expected)
        {
            var observed = counts[role] / (double)draws;
            Assert.InRange(observed, share - 0.03, share + 0.03);
        }
    }

    [Fact]
    public void EnemyAi_RoleTaggedSelfTargetSkill_IsEligible()
    {
        var skills = CombatDataLoader.LoadSkills(CombatDataLoader.ResolveDefaultSkillsPath()).ToList();
        skills.Add(new SkillDefinition
        {
            Id = "test_self_special",
            Name = "Self",
            Element = ElementType.None,
            Type = "Active",
            BaseDamage = new DamageRange { Min = 0, Max = 0 },
            BaseCritChance = 0,
            Accuracy = 1.0,
            TargetKind = SkillTargetKind.Self,
            Role = SkillRole.StrongSpecial,
        });
        var battle = BattleFactory.CreateSampleBattle(
            skills,
            allyCount: 1,
            enemyCount: 2,
            enemySkillIds: ["obsticken_weak", "test_self_special"]);
        var simulator = new BattleSimulator(new SeededRandomSource(99), new CombatEventCollector());

        var picked = Enumerable.Range(0, 300)
            .Select(_ => simulator.ChooseAiAction(battle, battle.Enemies[0])!.Skill.Id)
            .ToList();

        Assert.Contains("test_self_special", picked);
    }

    private static BattleState CreateEnemyBattle(params string[] enemySkillIds)
    {
        var skills = CombatDataLoader.LoadSkills(CombatDataLoader.ResolveDefaultSkillsPath());
        return BattleFactory.CreateSampleBattle(
            skills,
            allyCount: 1,
            enemyCount: 2,
            enemySkillIds: enemySkillIds);
    }

    private static int TokenStacksApplied(CombatEventCollector collector, IEnumerable<string> tokenNames)
    {
        var wanted = tokenNames.ToHashSet(StringComparer.Ordinal);
        return collector.Events
            .Where(evt => evt.EventType == BattleEventType.TokenApplied && wanted.Contains(evt.TokenType))
            .Sum(evt => evt.TokenDelta);
    }

    private sealed class ZeroRandomSource : IRandomSource
    {
        public int Next(int minValue, int maxValue) => minValue;

        public double NextDouble() => 0.0;
    }
}
