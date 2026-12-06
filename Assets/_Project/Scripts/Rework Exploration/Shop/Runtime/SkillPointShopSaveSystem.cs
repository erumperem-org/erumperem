using System;
using System.IO;
using Services.DebugUtilities;
using UnityEngine;

namespace Core.Shop
{
    /// <summary>
    /// Exports a SkillLevelUpShopButton's tier index. The index is derived from
    /// PlayerProgressionService (which persists the level), so it is never loaded back.
    /// </summary>
    public sealed class SkillLevelUpShopSaveSystem : MonoBehaviour
    {
        [SerializeField] private SkillLevelUpShopButton _button;
        [SerializeField] private string _fileName = "skilllevelup_shop.json";

        private string FullPath => Path.Combine(Application.persistentDataPath, _fileName);

        public async void SaveAsync()
        {
            if (_button == null)
            {
                Log(LogLevel.Debug, "SkillLevelUpShopButton not assigned — save ignorado.");
                return;
            }

            var data = new SkillLevelUpShopSaveData { GlobalTierIndex = _button.GlobalTierIndex };
            string json = JsonUtility.ToJson(data, prettyPrint: true);

            try
            {
                await File.WriteAllTextAsync(FullPath, json);
                Log(LogLevel.Debug, $"Skill level-up shop state saved to '{FullPath}'.");
            }
            catch (Exception ex)
            {
                Log(LogLevel.Error, $"Failed to save: {ex.Message}");
            }
        }

        public void DeleteSave()
        {
            if (!File.Exists(FullPath)) return;
            try
            {
                File.Delete(FullPath);
                Log(LogLevel.Debug, "Skill level-up shop save deleted.");
            }
            catch (Exception ex)
            {
                Log(LogLevel.Error, $"Failed to delete save: {ex.Message}");
            }
        }

        private void Log(LogLevel level, string msg) =>
            LoggerService.PrintLogMessage(level, $"[SkillLevelUpShopSaveSystem:{gameObject.name}] {msg}", LogCategory.Inventory);
    }

    [Serializable]
    public struct SkillLevelUpShopSaveData
    {
        public int GlobalTierIndex;
    }
}