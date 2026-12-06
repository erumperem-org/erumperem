using System;
using System.Collections.Generic;
using System.IO;
using Services.DebugUtilities;
using UnityEngine;
using Core.Exploration.Items;
using SceneAllocation;

namespace Core.Inventory
{
    /// <summary>
    /// Persists/restores an InventorySystem to/from its own JSON file
    /// (one file per inventory — the losable and permanent inventories
    /// are independent). The file lives inside the currently selected
    /// save slot's directory (SaveSlotAccess.Data.SlotDirectory), the same
    /// way SceneObjectAllocationSaveSystem resolves its path.
    /// Loads when the scene starts and saves on every change, so the items
    /// survive scene changes (Overworld ↔ Combat). I/O is synchronous on
    /// purpose: the file is tiny and the next scene must never read a
    /// half-written save.
    /// </summary>
    public sealed class InventorySaveSystem : MonoBehaviour
    {
        private const string DefaultFileName = "inventory_default.json";
        private const string LosableFileName = "inventory_losable.json";
        private const string PermanentFileName = "inventory_permanent.json";

        [SerializeField] private InventorySystem _inventory;
        [SerializeField] private NewItemRegistry _NewItemRegistry;
        [SerializeField] private string _fileName = DefaultFileName;

        private bool _loaded;

        private void Start()
        {
            if (!_loaded) Load();
            if (_inventory != null) _inventory.OnInventoryChanged += HandleInventoryChanged;
        }

        private void OnDestroy()
        {
            if (_inventory != null) _inventory.OnInventoryChanged -= HandleInventoryChanged;
        }

        private void HandleInventoryChanged(InventorySlotChangedEventArgs args)
        {
            if (args.ChangeType != InventoryChangeType.Restored) SaveAsync();
        }

        // ── Path resolution (slot-based) ─────────────────────────────

        /// <summary>
        /// Absolute path to this inventory's save file inside the selected
        /// slot directory, or null if no save slot is currently selected.
        /// </summary>
        public string GetSavePath()
        {
            var slotData = SaveSlotAccess.Data;

            if (slotData == null || !slotData.HasSlotSelected)
            {
                Log(LogLevel.Error,
                    "No save slot selected (SaveSlotAccess.Data is null or HasSlotSelected is false) — cannot resolve a save path.");
                return null;
            }

            return Path.Combine(slotData.SlotDirectory, ResolveFileName());
        }

        public bool SaveFileExists()
        {
            string path = GetSavePath();
            return path != null && File.Exists(path);
        }

        // ── Public API ───────────────────────────────────────────────

        /// <summary>Name kept because scene UnityEvents call it; the write itself is synchronous.</summary>
        public void SaveAsync()
        {
            // Before the load the inventory is empty: saving it would erase the player's items.
            if (!Validate() || !_loaded)
            {
                return;
            }

            var destinationPath = GetSavePath();
            if (destinationPath == null)
            {
                return; // error already logged by GetSavePath
            }

            var data = new InventorySaveData { Size = _inventory.Size };

            for (int slotIndex = 0; slotIndex < _inventory.Slots.Count; slotIndex++)
            {
                var slot = _inventory.Slots[slotIndex];
                if (slot.IsEmpty)
                {
                    continue;
                }

                data.Slots.Add(new InventorySaveData.SlotEntry
                {
                    StorageableId = slot.Item.StorageableId,
                    Quantity = slot.Quantity
                });
            }

            string json = JsonUtility.ToJson(data, prettyPrint: true);

            try
            {
                WriteTextAtomically(destinationPath, json);
                Log(LogLevel.Debug, $"Inventory saved to '{destinationPath}'.");
            }
            catch (Exception exception)
            {
                Log(LogLevel.Error, $"Failed to save inventory: {exception.Message}");
            }
        }

        public void Load()
        {
            if (!Validate())
            {
                return;
            }

            var sourcePath = GetSavePath();
            if (sourcePath == null)
            {
                return; // error already logged by GetSavePath
            }

            _loaded = true;

            if (!File.Exists(sourcePath))
            {
                Log(LogLevel.Debug, "No inventory save found — keeping current state.");
                return;
            }

            try
            {
                string json = File.ReadAllText(sourcePath);
                var data = JsonUtility.FromJson<InventorySaveData>(json);

                if (data.Size != _inventory.Size)
                {
                    Log(LogLevel.Warning,
                        $"Saved size ({data.Size}) differs from current ({_inventory.Size}) — loading anyway.");
                }

                var entries = new List<(IIITem item, int quantity)>();
                foreach (var entry in data.Slots)
                {
                    var item = _NewItemRegistry.Resolve(entry.StorageableId);
                    if (item == null)
                    {
                        Log(LogLevel.Warning, $"StorageableId '{entry.StorageableId}' not resolved — skipped.");
                        continue;
                    }

                    entries.Add((item, entry.Quantity));
                }

                _inventory.RestoreState(entries);

                Log(LogLevel.Debug, $"Inventory loaded: {data.Slots.Count} entrie(s).");
            }
            catch (Exception exception)
            {
                Log(LogLevel.Error, $"Failed to load inventory: {exception.Message}");
            }
        }

        /// <summary>
        /// Deletes this inventory's save file. Entry point for the README
        /// directive: always delete the save before resizing in testing.
        /// </summary>
        public void DeleteSave()
        {
            var savePath = GetSavePath();
            if (savePath == null)
            {
                return; // error already logged by GetSavePath
            }

            if (!File.Exists(savePath))
            {
                Log(LogLevel.Debug, "No save to delete.");
                return;
            }

            try
            {
                File.Delete(savePath);
                Log(LogLevel.Debug, $"Save '{savePath}' deleted.");
            }
            catch (Exception exception)
            {
                Log(LogLevel.Error, $"Failed to delete save: {exception.Message}");
            }
        }

        // ── File name ────────────────────────────────────────────────

        private string ResolveFileName()
        {
            if (!string.Equals(_fileName, DefaultFileName, StringComparison.OrdinalIgnoreCase))
            {
                return _fileName;
            }

            var objectName = gameObject.name;
            if (objectName.IndexOf("Losable", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return LosableFileName;
            }

            if (objectName.IndexOf("Permanent", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return PermanentFileName;
            }

            return _fileName;
        }

        // ── File I/O ─────────────────────────────────────────────────

        private static void WriteTextAtomically(string destinationPath, string content)
        {
            var directoryPath = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrWhiteSpace(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }

            var temporaryPath = destinationPath + ".tmp";
            File.WriteAllText(temporaryPath, content);

            if (File.Exists(destinationPath))
            {
                File.Delete(destinationPath);
            }

            File.Move(temporaryPath, destinationPath);
        }

        // ── Validation ───────────────────────────────────────────────

        private bool Validate()
        {
            if (_inventory == null)
            {
                Log(LogLevel.Error, "InventorySystem not assigned.");
                return false;
            }

            if (_NewItemRegistry == null)
            {
                Log(LogLevel.Error, "NewItemRegistry not assigned.");
                return false;
            }

            return true;
        }

        private void Log(LogLevel level, string message) =>
            LoggerService.PrintLogMessage(
                level,
                $"[InventorySaveSystem:{gameObject.name}] {message}",
                LogCategory.Inventory);
    }
}