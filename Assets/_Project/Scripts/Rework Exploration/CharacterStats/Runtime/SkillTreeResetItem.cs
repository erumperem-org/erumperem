using UnityEngine;
using Core.Exploration.Items;
using Erumperem.Characters;
using Erumperem.Progression;
using Services.DebugUtilities;

namespace Core.CharacterStats
{
    /// <summary>
    /// Skill tree reset item: immediately removes the unlocked skills of one
    /// character (or of all of them, with the General scope). The shared skill
    /// level is kept, so every point can be spent again.
    ///
    /// Create via: Assets → Create → Character Stats → Skill Tree Reset Item
    /// </summary>
    [CreateAssetMenu(menuName = "Character Stats/Skill Tree Reset Item", fileName = "SkillTreeReset_")]
    public sealed class SkillTreeResetItem : ItemDefinition
    {
        [SerializeField] private SkillTreeResetScope _scope = SkillTreeResetScope.General;
        public SkillTreeResetScope Scope => _scope;
        [Tooltip("Only used when Scope is CharacterSpecific.")]
        public AllyCharacterStatDefinition TargetCharacter;

        public override void ExecuteItemEffect() => TryUse(out _);

        public override bool TryUse(out string message)
        {
            message = "This item cannot be used right now.";

            var progression = PlayerProgressionService.Instance;
            if (progression == null)
            {
                LogError("PlayerProgressionService não encontrado na cena.");
                return false;
            }

            if (Scope == SkillTreeResetScope.General)
            {
                progression.ResetAllCharacters();
                message = "The skill trees of all characters were reset. Their skill points are available again.";
                return true;
            }

            // A árvore é indexada pelo id de progressão ("matsuda"), que difere do CharacterId ("Maria").
            if (TargetCharacter == null || string.IsNullOrWhiteSpace(TargetCharacter.ProgressionCharacterId))
            {
                LogError("TargetCharacter sem ProgressionCharacterId para Scope CharacterSpecific.");
                return false;
            }

            progression.ResetCharacter(TargetCharacter.ProgressionCharacterId);
            message = $"The skill tree of {TargetCharacter.DisplayName} was reset. Its skill points are available again.";
            return true;
        }

        private void LogError(string text) =>
            LoggerService.PrintLogMessage(LogLevel.Error, $"[SkillTreeResetItem:{name}] {text}", LogCategory.Interaction);
    }
}
