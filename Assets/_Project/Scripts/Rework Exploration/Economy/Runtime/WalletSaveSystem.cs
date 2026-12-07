using System;
using System.Collections.Generic;
using System.IO;
using Services.DebugUtilities;
using UnityEngine;

namespace Core.Economy.Currency
{
    /// <summary>
    /// Persists and restores a WalletSystem's state to/from its own JSON file,
    /// resolving StorageableId ↔ ICoin via CoinRegistry. Loads when the scene
    /// starts and saves on every balance change, so the wallet survives scene
    /// changes (Overworld ↔ Combat). I/O is synchronous on purpose: the file is
    /// tiny and the next scene must never read a half-written save.
    /// </summary>
    public sealed class WalletSaveSystem : MonoBehaviour
    {
        [SerializeField] private WalletSystem _wallet;
        [SerializeField] private CoinRegistry _coinRegistry;

        [Tooltip("Relative path inside the game's save directory.")]
        [SerializeField] private string _fileName = "wallet.json";

        private string FullPath => Path.Combine(Application.persistentDataPath, _fileName);

        private bool _loaded;

        private void Start()
        {
            if (!_loaded) Load();
            if (_wallet != null) _wallet.OnBalanceChanged += HandleBalanceChanged;
        }

        private void OnDestroy()
        {
            if (_wallet != null) _wallet.OnBalanceChanged -= HandleBalanceChanged;
        }

        private void HandleBalanceChanged(ICoin coin, int balance) => SaveAsync();

        /// <summary>Name kept because scene UnityEvents call it; the write itself is synchronous.</summary>
        public void SaveAsync()
        {
            if (!Validate()) return;

            // Before the load the wallet is empty: saving it would erase the player's coins.
            if (!_loaded) return;

            var data = new WalletSaveData();
            foreach (var (coin, amount) in _wallet.Balances)
            {
                data.Coins.Add(new WalletSaveData.CoinEntry
                {
                    StorageableId = coin.StorageableId,
                    Amount = amount
                });
            }

            string json = JsonUtility.ToJson(data, prettyPrint: true);

            try
            {
                File.WriteAllText(FullPath, json);
                Log(LogLevel.Debug, $"Wallet saved to '{FullPath}'.");
            }
            catch (Exception ex)
            {
                Log(LogLevel.Error, $"Failed to save wallet: {ex.Message}");
            }
        }

        public void Load()
        {
            if (!Validate()) return;
            _loaded = true;

            if (!File.Exists(FullPath))
            {
                Log(LogLevel.Debug, "No wallet save found — starting empty.");
                return;
            }

            try
            {
                string json = File.ReadAllText(FullPath);
                var data = JsonUtility.FromJson<WalletSaveData>(json);

                var resolved = new Dictionary<ICoin, int>();
                foreach (var entry in data.Coins)
                {
                    var coin = _coinRegistry.Resolve(entry.StorageableId);
                    if (coin == null)
                    {
                        Log(LogLevel.Warning, $"StorageableId '{entry.StorageableId}' not resolved in CoinRegistry — skipped.");
                        continue;
                    }
                    resolved[coin] = entry.Amount;
                }

                _wallet.RestoreState(resolved);
                Log(LogLevel.Debug, $"Wallet loaded: {resolved.Count} coin type(s).");
            }
            catch (Exception ex)
            {
                Log(LogLevel.Error, $"Failed to load wallet: {ex.Message}");
            }
        }

        /// <summary>Deletes this wallet's save file.</summary>
        public void DeleteSave()
        {
            if (!File.Exists(FullPath))
            {
                Log(LogLevel.Debug, "No save file to delete.");
                return;
            }

            try
            {
                File.Delete(FullPath);
                Log(LogLevel.Debug, $"Save '{FullPath}' deleted.");
            }
            catch (Exception ex)
            {
                Log(LogLevel.Error, $"Failed to delete save: {ex.Message}");
            }
        }

        /// <summary>Penalty for dying or giving up: empties every wallet in the loaded scene and its save file.</summary>
        public static void ClearSceneWallets()
        {
            foreach (var saveSystem in FindObjectsByType<WalletSaveSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                saveSystem.ClearWallet();
            }
        }

        private void ClearWallet()
        {
            if (!Validate()) return;

            _loaded = true; // the empty wallet is intentional: a pending load must not bring the coins back
            _wallet.RestoreState(null);
            SaveAsync();
        }

        /// <summary>Cheat: raises every registered coin to at least <paramref name="targetBalance"/> and saves.</summary>
        public void FillAllCoins(int targetBalance)
        {
            if (!Validate()) return;

            foreach (var asset in _coinRegistry.Coins)
            {
                // Deposit ignores amounts <= 0, so a richer wallet is left untouched.
                if (asset is ICoin coin)
                    _wallet.Deposit(coin, targetBalance - _wallet.GetBalance(coin));
            }

            SaveAsync();
        }

        private bool Validate()
        {
            if (_wallet == null) { Log(LogLevel.Error, "WalletSystem not assigned."); return false; }
            if (_coinRegistry == null) { Log(LogLevel.Error, "CoinRegistry not assigned."); return false; }
            return true;
        }

        private void Log(LogLevel level, string msg) =>
            LoggerService.PrintLogMessage(level, $"[WalletSaveSystem:{gameObject.name}] {msg}", LogCategory.Inventory);
    }
}
