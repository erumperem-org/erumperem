using System;
using System.IO;
using System.Threading.Tasks;
using Core.Economy.Currency;
using Erumperem.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ponto único de Reset Save (F5 e botão Reset em Settings): apaga todo o save, limpa o estado em memória
/// dos singletons e, fora do menu principal, recarrega o Overworld do zero (sem Intro Cutscene).
/// </summary>
public static class GameSaveResetService
{
    public const string MainMenuSceneName = "_MainMenu";
    public const string OverworldSceneName = "Overworld";

    private static bool _resetInProgress;

    public static async void ResetSave() => await ResetSaveAsync();

    public static async Task ResetSaveAsync()
    {
        if (_resetInProgress)
        {
            return;
        }

        _resetInProgress = true;
        try
        {
            ResetInMemoryState();
            await ClearPersistedFilesAsync();

            var loadContext = ExplorationLoadContext.Instance;
            if (loadContext != null)
            {
                await loadContext.ClearSaveAsync();
            }

            var activeSceneName = SceneManager.GetActiveScene().name;
            if (string.Equals(activeSceneName, MainMenuSceneName, StringComparison.Ordinal))
            {
                return;
            }

            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneTransitionHandler.LoadScene(OverworldSceneName);
        }
        finally
        {
            _resetInProgress = false;
        }
    }

    private static void ResetInMemoryState()
    {
        CombatEntrySnapshotCache.Clear();

        var inventorySaveSystem = PlayerInventorySaveSystem.Instance;
        if (inventorySaveSystem != null)
        {
            _ = inventorySaveSystem.DeletesSaveAsync();
        }

        var progression = PlayerProgressionService.Instance;
        if (progression != null)
        {
            progression.ResetAllCharacters();
        }

        foreach (var wallet in UnityEngine.Object.FindObjectsByType<WalletSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            wallet.RestoreState(null);
        }
    }

    private static async Task ClearPersistedFilesAsync()
    {
        await GameLocalSaveClearUtility.ClearAllKnownLocalSaveFilesAsync();

        var savesDirectory = Path.Combine(Application.persistentDataPath, "Saves");
        try
        {
            if (Directory.Exists(savesDirectory))
            {
                await Task.Run(() =>
                {
                    foreach (var file in Directory.GetFiles(savesDirectory, "*", SearchOption.AllDirectories))
                    {
                        File.Delete(file);
                    }

                    foreach (var directory in Directory.GetDirectories(savesDirectory, "*", SearchOption.AllDirectories))
                    {
                        if (Directory.Exists(directory))
                        {
                            Directory.Delete(directory, true);
                        }
                    }
                });
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[SAVE] Falha ao limpar '{savesDirectory}': {exception.Message}");
        }
    }
}
