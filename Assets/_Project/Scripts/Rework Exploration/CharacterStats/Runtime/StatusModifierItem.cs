using System.Collections.Generic;
using System.Globalization;
using Services.DebugUtilities;
using UnityEngine;
using Core.Exploration.Items;

namespace Core.CharacterStats
{
    /// <summary>
    /// Consumable that affects the active party (InGame + Companion):
    ///  - Health entries act immediately on the health bars (negative ones hurt,
    ///    but never bring a character below 1 HP).
    ///  - Every other entry (Defense, Critical, LifeSteal) is stored in
    ///    <see cref="PendingCombatItems"/> and lasts for the whole next battle.
    ///
    /// Authoring: each entry holds a stat, Absolute/Relative and an intensity
    /// symbol (+, ++, --, ...). The numbers come from the shared
    /// <see cref="IntensityLibrary"/> — assign the SAME library asset to every item.
    ///
    /// Create via: Assets → Create → Character Stats → Status Modifier Item
    /// </summary>
    [CreateAssetMenu(menuName = "Character Stats/Status Modifier Item", fileName = "StatusItem_")]
    public sealed class StatusModifierItem : ItemDefinition
    {
        private const float MinimumHealthAfterUse = 1f;

        [Tooltip("Shared asset mapping intensity symbols to numbers. Use the same one in every item.")]
        [SerializeField] private IntensityLibrary _intensityLibrary;

        [Tooltip("One entry per affected stat. Individual-status items configure exactly one; thematic items configure two or more.")]
        [SerializeField] private List<StatModifierEntry> _modifiers = new();

        public IReadOnlyList<StatModifierEntry> Modifiers => _modifiers;

        public override void ExecuteItemEffect() => TryUse(out _);

        public override bool TryUse(out string message)
        {
            message = "This item cannot be used right now.";

            if (_intensityLibrary == null)
            {
                Log(LogLevel.Error, $"'{StorageableId}' has no IntensityLibrary assigned.");
                return false;
            }

            bool changesHealth = _modifiers.Exists(entry => entry.StatType == StatType.Health);
            var controller = changesHealth ? FindFirstObjectByType<PlayableCharacterController>() : null;

            if (changesHealth && (controller == null || controller.IsLoadingState))
            {
                Log(LogLevel.Error, $"'{StorageableId}': no PlayableCharacterController ready — item not used.");
                return false;
            }

            string combatEffects = DescribeCombatEffects(1);
            bool changesCombat = combatEffects.Length > 0;

            if (changesCombat && !PendingCombatItems.TryAdd(StorageableId))
            {
                Log(LogLevel.Error, $"'{StorageableId}' could not be stored for the next battle — item not used.");
                return false;
            }

            var lines = new List<string>();

            if (changesHealth)
            {
                foreach (var entry in _modifiers)
                {
                    if (entry.StatType != StatType.Health) continue;

                    var modifier = entry.Resolve(_intensityLibrary);
                    ApplyHealth(controller.InGameCharacter, modifier);
                    ApplyHealth(controller.CompanionCharacter, modifier);
                    lines.Add(DescribeHealth(modifier));
                }

                controller.Save(); // the item is already gone from the saved inventory
                ExplorationLoadContext.Instance?.SaveState();
            }

            if (changesCombat)
                lines.Add($"Next battle: {combatEffects}.");

            message = string.Join("\n", lines);
            return true;
        }

        /// <summary>
        /// Total change of one stat in battle, as a fraction (0.05 = +5 percentage points).
        /// Relative entries are percentage points, see REWORK_SKILLS_PLAN.md (item intensity).
        /// </summary>
        public double GetCombatDelta(StatType stat)
        {
            double total = 0d;

            foreach (var entry in _modifiers)
            {
                if (entry.StatType != stat) continue;

                var modifier = entry.Resolve(_intensityLibrary);
                total += modifier.Type == StatModifierType.Relative ? modifier.Value / 100d : modifier.Value;
            }

            return total;
        }

        /// <summary>"-5% Defense, +10% Critical"; empty when the item does nothing in battle.</summary>
        public string DescribeCombatEffects(int stacks)
        {
            var parts = new List<string>();
            AddPart(StatType.Defense, "Defense");
            AddPart(StatType.Critical, "Critical Chance");
            AddPart(StatType.LifeSteal, "Life Steal");
            return string.Join(", ", parts);

            void AddPart(StatType stat, string label)
            {
                double percent = GetCombatDelta(stat) * stacks * 100d;
                if (System.Math.Abs(percent) < 0.01d) return;
                parts.Add(percent.ToString("+0.#;-0.#", CultureInfo.InvariantCulture) + "% " + label);
            }
        }

        private static void ApplyHealth(PlayableCharacters character, in ResolvedStatModifier modifier)
        {
            var bar = character != null ? character.HealthBar : null;
            if (bar == null || bar.Model == null) return;

            float current = bar.Model.Current;
            float amount = modifier.Type == StatModifierType.Relative
                ? bar.Model.Max * modifier.Value / 100f
                : modifier.Value;

            if (amount >= 0f)
                bar.ApplyHeal(amount);
            else
                bar.ApplyDamage(Mathf.Min(-amount, Mathf.Max(0f, current - MinimumHealthAfterUse)));
        }

        private static string DescribeHealth(in ResolvedStatModifier modifier)
        {
            string amount = Mathf.Abs(modifier.Value).ToString("0.#", CultureInfo.InvariantCulture);
            if (modifier.Type == StatModifierType.Relative) amount += "% of max";

            return modifier.Value >= 0f
                ? $"Restored {amount} health to the active party."
                : $"The active party lost {amount} health.";
        }

        private void Log(LogLevel level, string msg) =>
            LoggerService.PrintLogMessage(level, $"[StatusModifierItem:{name}] {msg}", LogCategory.Inventory);
    }
}
