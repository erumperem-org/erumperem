using System;
using System.Collections.Generic;
using System.Linq;
using Core.CharacterStats;
using Core.Exploration.Items;
using Game.Core.Models;
using UnityEngine;

namespace Erumperem.Combat
{
    /// <summary>
    /// Applies the consumables used in exploration (<see cref="PendingCombatItems"/>) to the party when a battle
    /// starts, and exposes them so the token strips can show one icon per item. They last the whole battle.
    /// </summary>
    public static class CombatConsumableItems
    {
        private const string ItemRegistryResourcePath = "RealItemRegistry";

        private static readonly List<ActiveItem> Active = new();

        public static IReadOnlyList<ActiveItem> ActiveItems => Active;

        public static void ApplyPendingItems(BattleState battleState)
        {
            Active.Clear();
            if (battleState == null)
            {
                return;
            }

            var pendingItemIds = PendingCombatItems.ConsumeAll();
            if (pendingItemIds.Count == 0)
            {
                return;
            }

            var registry = Resources.Load<NewItemRegistry>(ItemRegistryResourcePath);
            if (registry == null)
            {
                Debug.LogError($"[CombatConsumableItems] Resources/{ItemRegistryResourcePath} não encontrado.");
                return;
            }

            foreach (var itemGroup in pendingItemIds.GroupBy(itemId => itemId))
            {
                if (registry.Resolve(itemGroup.Key) is not StatusModifierItem item)
                {
                    Debug.LogWarning($"[CombatConsumableItems] Item '{itemGroup.Key}' não encontrado no registry.");
                    continue;
                }

                var stacks = itemGroup.Count();
                foreach (var ally in battleState.Allies)
                {
                    ApplyToCombatant(ally, item, stacks);
                }

                Active.Add(new ActiveItem(item, stacks));
            }
        }

        private static void ApplyToCombatant(Combatant combatant, StatusModifierItem item, int stacks)
        {
            var stats = combatant.Stats;
            combatant.Stats = new StatsComponent
            {
                Speed = stats.Speed,
                Accuracy = stats.Accuracy,
                CritChance = Math.Max(0d, stats.CritChance + item.GetCombatDelta(StatType.Critical) * stacks),
                DefenseChance = Math.Clamp(stats.DefenseChance + item.GetCombatDelta(StatType.Defense) * stacks, 0d, 1d),
            };
            combatant.LifeStealFraction += item.GetCombatDelta(StatType.LifeSteal) * stacks;
        }

        public sealed class ActiveItem
        {
            public ActiveItem(StatusModifierItem item, int stacks)
            {
                Icon = item.Sprite;
                Stacks = stacks;
                SlotName = $"ItemSlot_{item.StorageableId}";
                Description = $"{item.DisplayName}: {item.DescribeCombatEffects(stacks)}. Lasts until the end of the battle.";
            }

            public Sprite Icon { get; }
            public int Stacks { get; }
            public string SlotName { get; }
            public string Description { get; }
        }
    }
}
