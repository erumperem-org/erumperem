using System;
using System.Collections.Generic;
using System.IO;
using Services.DebugUtilities;
using UnityEngine;

namespace Core.CharacterStats
{
    /// <summary>
    /// Items already used whose effects wait for the next battle. Stored in the
    /// active save slot, so they survive the scene change and quitting the game.
    /// Using the same item twice stores its id twice (effects stack).
    /// </summary>
    public static class PendingCombatItems
    {
        private const string FileName = "pending_combat_items.json";

        [Serializable]
        private sealed class FileData
        {
            public List<string> ItemIds = new();
        }

        /// <summary>Returns false (and stores nothing) if no slot is selected or the write fails.</summary>
        public static bool TryAdd(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || !TryGetFilePath(out string path)) return false;

            try
            {
                var data = Load(path);
                data.ItemIds.Add(itemId);
                File.WriteAllText(path, JsonUtility.ToJson(data, prettyPrint: true));
                return true;
            }
            catch (Exception exception)
            {
                Log($"Failed to store '{itemId}': {exception.Message}");
                return false;
            }
        }

        /// <summary>Returns every pending item id and clears the list: effects last for a single battle.</summary>
        public static IReadOnlyList<string> ConsumeAll()
        {
            if (!TryGetFilePath(out string path) || !File.Exists(path)) return Array.Empty<string>();

            try
            {
                var data = Load(path);
                File.Delete(path);
                return data.ItemIds;
            }
            catch (Exception exception)
            {
                Log($"Failed to consume pending items: {exception.Message}");
                return Array.Empty<string>();
            }
        }

        private static FileData Load(string path)
        {
            if (!File.Exists(path)) return new FileData();
            return JsonUtility.FromJson<FileData>(File.ReadAllText(path)) ?? new FileData();
        }

        private static bool TryGetFilePath(out string path)
        {
            var slotData = SaveSlotAccess.Data;
            bool hasSlot = slotData != null && slotData.HasSlotSelected;
            path = hasSlot ? Path.Combine(slotData.SlotDirectory, FileName) : null;
            return hasSlot;
        }

        private static void Log(string message) =>
            LoggerService.PrintLogMessage(LogLevel.Error, $"[PendingCombatItems] {message}", LogCategory.Inventory);
    }
}
