using Game.Core.Domain;

namespace Game.Core.Models;

public sealed class IdentityComponent
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required Faction Faction { get; init; }
    public IReadOnlyList<string> Tags { get; init; } = [];
}

public sealed class HealthComponent
{
    public required int CurrentHp { get; set; }
    public required int MaxHp { get; init; }
    public bool IsDead { get; set; }
    public bool IsDeathblowPending { get; set; }
}

public sealed class PositionComponent
{
    public required Side Side { get; init; }
    public required int FrontRank { get; set; }
    public required int Size { get; init; }

    public IReadOnlyList<int> OccupiedRanks =>
        Enumerable.Range(FrontRank, Size).ToArray();
}

public sealed class StatsComponent
{
    public required int Speed { get; init; }
    public required double Accuracy { get; init; }
    public required double CritChance { get; init; }

    /// <summary>Incoming damage reduction as a fraction (0.25 = 25%).</summary>
    public double DefenseChance { get; init; }
}

public sealed class ResistanceComponent
{
    public required double BurnRes { get; init; }
    public required double BlightRes { get; init; }

    /// <summary>Resistance to Bleed application. Own stat (previously borrowed BlightRes).</summary>
    public double BleedRes { get; init; }
    public required double MoveRes { get; init; }
    public required double StunRes { get; init; }
    public required double DeathblowRes { get; init; }
}

public sealed class TokenEntry
{
    public required TokenType Type { get; init; }
    public int Stacks { get; set; }

    /// <summary>Stacks attributed to the combatant that applied them (id to stacks). Untracked stacks have no entry.</summary>
    public Dictionary<string, int> StacksByApplier { get; } = [];
}

public sealed class TokenComponent
{
    public List<TokenEntry> Entries { get; } = [];

    public int GetStacks(TokenType tokenType)
    {
        return Entries.FirstOrDefault(tokenEntry => tokenEntry.Type == tokenType)?.Stacks ?? 0;
    }

    public void Add(TokenType tokenType, int stacks, string? applierId = null)
    {
        var entry = Entries.FirstOrDefault(tokenEntry => tokenEntry.Type == tokenType);
        if (entry is null)
        {
            entry = new TokenEntry { Type = tokenType, Stacks = stacks };
            Entries.Add(entry);
        }
        else
        {
            entry.Stacks += stacks;
        }

        if (applierId is not null && stacks > 0)
        {
            entry.StacksByApplier[applierId] = entry.StacksByApplier.GetValueOrDefault(applierId) + stacks;
        }
    }

    /// <summary>Live stacks of <paramref name="tokenType"/> attributed to <paramref name="applierId"/> (never above the live stack count).</summary>
    public int GetStacksAppliedBy(TokenType tokenType, string applierId)
    {
        var entry = Entries.FirstOrDefault(tokenEntry => tokenEntry.Type == tokenType);
        if (entry is null || !entry.StacksByApplier.TryGetValue(applierId, out var applied))
        {
            return 0;
        }

        return Math.Min(applied, entry.Stacks);
    }

    public bool ConsumeOne(TokenType tokenType)
    {
        var entry = Entries.FirstOrDefault(tokenEntry => tokenEntry.Type == tokenType);
        if (entry is null || entry.Stacks <= 0)
        {
            return false;
        }

        entry.Stacks--;
        if (entry.Stacks <= 0)
        {
            Entries.Remove(entry);
        }

        return true;
    }

    /// <summary>Removes all stacks of <paramref name="tokenType"/> and returns how many were removed.</summary>
    public int ConsumeAllStacks(TokenType tokenType)
    {
        var entry = Entries.FirstOrDefault(tokenEntry => tokenEntry.Type == tokenType);
        if (entry is null || entry.Stacks <= 0)
        {
            return 0;
        }

        var removedStacks = entry.Stacks;
        Entries.Remove(entry);
        return removedStacks;
    }

    public void ClearDebuffTokens()
    {
        Entries.RemoveAll(tokenEntry => CombatStatusRules.IsDebuffToken(tokenEntry.Type));
    }
}

public sealed class DotInstance
{
    public required DotType Type { get; init; }
    public required int Potency { get; init; }
    public required int RemainingTurns { get; set; }
    public required string AppliedById { get; init; }
}

public sealed class DotComponent
{
    public List<DotInstance> ActiveDots { get; } = [];

    /// <summary>Sum of remaining turns for all instances of this DOT type (display / UI).</summary>
    public int SumRemainingTurns(DotType dotType)
    {
        var sum = 0;
        foreach (var dot in ActiveDots)
        {
            if (dot.Type == dotType)
            {
                sum += dot.RemainingTurns;
            }
        }

        return sum;
    }
}

public sealed class SkillLoadoutComponent
{
    public List<string> Skills { get; } = [];
}

public sealed class ProgressionComponent
{
    public required int Level { get; set; }
    public required int SpentPoints { get; set; }
    public Dictionary<string, bool> UnlockedNodes { get; } = [];
}

public sealed class AIComponent
{
    public required string DecisionPolicyId { get; init; }

    /// <summary>Actions per turn (bosses: 2-3). Extra actions are granted as BonusAction tokens at turn start.</summary>
    public int ActionsPerTurn { get; init; } = 1;
}

public sealed class ElementAffinityComponent
{
    public required ElementType Element { get; init; }
}

public sealed class Combatant
{
    public required IdentityComponent Identity { get; set; }
    public required HealthComponent Health { get; set; }
    public required PositionComponent Position { get; set; }
    public required StatsComponent Stats { get; set; }
    public required ResistanceComponent Resistances { get; set; }
    public required TokenComponent Tokens { get; set; }
    public required DotComponent Dots { get; set; }
    public required SkillLoadoutComponent SkillLoadout { get; set; }
    public required ProgressionComponent Progression { get; set; }
    public PassiveRuntimeState PassiveRuntime { get; set; } = new();
    public AIComponent? AI { get; set; }
    public required ElementAffinityComponent ElementAffinity { get; set; }

    /// <summary>
    /// Overworld Main maps to Leader, Companion to Companion. Enemies and summons stay None.
    /// </summary>
    public CombatantPartyRole PartyRole { get; set; } = CombatantPartyRole.None;

    /// <summary>Fraction of the damage dealt by this combatant's skills that heals it (0.1 = 10%). Set by consumable items.</summary>
    public double LifeStealFraction { get; set; }
}
