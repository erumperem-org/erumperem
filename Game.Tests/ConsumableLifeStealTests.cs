using Game.Core.Abstractions;
using Game.Core.Analytics;
using Game.Core.Data;
using Game.Core.Domain;
using Game.Core.Engine;
using Game.Core.Models;

namespace Game.Tests;

public sealed class ConsumableLifeStealTests
{
    [Theory]
    [InlineData(0.0)]
    [InlineData(0.5)]
    public void LifeSteal_HealsActorByFractionOfDamageDealt(double lifeStealFraction)
    {
        var skills = SampleCombatData.CreateSkills();
        var skill = skills.First(candidate => candidate.Id == "wulfric_innate_active1");
        var battle = BattleFactory.CreateSampleBattle(skills, allyCount: 1, enemyCount: 1, allySkillIds: [skill.Id]);
        var actor = battle.Allies[0];
        actor.Health.CurrentHp = 1;
        actor.LifeStealFraction = lifeStealFraction;
        actor.Stats = new StatsComponent { Speed = 5, Accuracy = 1.5, CritChance = 0 };

        var events = new CombatEventCollector();
        new BattleSimulator(new SeededRandomSource(7), events).ResolveChosenAction(
            battle,
            new ChosenAction { Actor = actor, Target = battle.Enemies[0], Skill = skill, ActionType = ActionType.Skill });

        var damageDealt = events.Events
            .Where(combatEvent => combatEvent.EventType == BattleEventType.HitResolved)
            .Sum(combatEvent => combatEvent.DamageAmount);
        Assert.True(damageDealt > 0);
        Assert.Equal(1 + (int)Math.Round(damageDealt * lifeStealFraction), actor.Health.CurrentHp);
    }
}
