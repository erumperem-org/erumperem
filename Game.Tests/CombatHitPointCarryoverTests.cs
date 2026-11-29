using Game.Core.Domain;

namespace Game.Tests;

public sealed class CombatHitPointCarryoverTests
{
    [Fact]
    public void StartHitPoints_KeepsPartialOverworldHealth()
    {
        Assert.Equal(12, CombatHitPointCarryover.ResolveStartHitPoints(12f, combatMaxHp: 30));
    }

    [Fact]
    public void StartHitPoints_ClampsToCombatMax()
    {
        Assert.Equal(30, CombatHitPointCarryover.ResolveStartHitPoints(50f, combatMaxHp: 30));
    }

    [Fact]
    public void StartHitPoints_NeverNegative()
    {
        Assert.Equal(0, CombatHitPointCarryover.ResolveStartHitPoints(-4f, combatMaxHp: 30));
    }

    [Fact]
    public void PostCombat_DownedHeroAfterVictoryReturnsWithOneHitPoint()
    {
        Assert.Equal(1, CombatHitPointCarryover.ResolvePostCombatHitPoints(0, overworldMaxHp: 30, alliesWon: true));
    }

    [Fact]
    public void PostCombat_DownedHeroAfterDefeatStaysAtZero()
    {
        Assert.Equal(0, CombatHitPointCarryover.ResolvePostCombatHitPoints(0, overworldMaxHp: 30, alliesWon: false));
    }

    [Fact]
    public void PostCombat_AliveHeroKeepsFinalHitPoints()
    {
        Assert.Equal(17, CombatHitPointCarryover.ResolvePostCombatHitPoints(17, overworldMaxHp: 30, alliesWon: true));
    }

    [Fact]
    public void PostCombat_ClampsToOverworldMax()
    {
        Assert.Equal(30, CombatHitPointCarryover.ResolvePostCombatHitPoints(45, overworldMaxHp: 30, alliesWon: true));
    }
}
