using System;
using System.IO;
using System.Threading.Tasks;
using Core.CharacterStats;
using Core.Economy.Currency;
using Core.SceneAllocation;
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
            await ResetInMemoryStateAsync();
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

            PauseTimeController.ForceResume();
            SceneTransitionHandler.LoadScene(ExplorationSceneNames.LegacyOverworld);
        }
        finally
        {
            _resetInProgress = false;
        }
    }

    private static async Task ResetInMemoryStateAsync()
    {
        CombatEntrySnapshotCache.Clear();

        var inventorySaveSystem = PlayerInventorySaveSystem.Instance;
        if (inventorySaveSystem != null)
        {
            await inventorySaveSystem.DeletesSaveAsync();
        }

        var progression = PlayerProgressionService.Instance;
        if (progression != null)
        {
            progression.ResetAllCharacters();
        }

        // Stats de personagem e alocação de objetos do slot ativo (ficheiros por slot, fora de persistentDataPath raiz).
        CharacterStatsRepository.DeleteFile();
        foreach (var allocation in UnityEngine.Object.FindObjectsByType<SceneObjectAllocationSaveSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            allocation.ResetAndDeleteSave();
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
