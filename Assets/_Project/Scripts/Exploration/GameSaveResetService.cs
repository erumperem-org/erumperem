using System;
using System.IO;
using Core.CharacterStats;
using Core.Economy.Currency;
using Core.SceneAllocation;
using Erumperem.Progression;
using UnityEngine;

/// <summary>
/// Ponto único para apagar o progresso: New Game (<see cref="WipeProgress"/>) e Reset Save (F5 e botão Reset em
/// Settings), que além disso volta ao menu principal.
/// </summary>
public static class GameSaveResetService
{
    public const string MainMenuSceneName = "_MainMenu";

    /// <summary>Apaga todo o progresso e volta ao menu principal (de qualquer cena, inclusive o próprio menu).</summary>
    public static void ResetSave()
    {
        WipeProgress();
        PauseTimeController.ForceResume();
        SceneTransitionHandler.LoadScene(MainMenuSceneName);
    }

    /// <summary>
    /// Apaga os ficheiros de save e o estado em memória dos singletons, sem trocar de cena. É síncrono para que a
    /// próxima cena nunca leia um save meio apagado. O slot atual continua selecionado.
    /// </summary>
    public static void WipeProgress()
    {
        // Memória primeiro: alguns resets regravam o ficheiro, que é apagado logo a seguir.
        RunStep(ResetInMemoryState);
        RunStep(GameLocalSaveClearUtility.ClearAllKnownLocalSaveFiles);
        RunStep(() => ClearDirectory(Path.Combine(Application.persistentDataPath, "Saves")));
        RunStep(() => ClearDirectory(Path.Combine(Application.persistentDataPath, "ShopState")));
        RunStep(ClearCurrentSlot);
    }

    private static void ResetInMemoryState()
    {
        CombatEntrySnapshotCache.Clear();
        CombatExplorationBridge.ResetSessionState();

        // Estes dois limpam a memória antes do primeiro await; o ficheiro já é apagado por WipeProgress.
        if (PlayerInventorySaveSystem.Instance != null)
        {
            _ = PlayerInventorySaveSystem.Instance.DeletesSaveAsync();
        }

        if (ExplorationLoadContext.Instance != null)
        {
            _ = ExplorationLoadContext.Instance.ClearSaveAsync();
        }

        var progression = PlayerProgressionService.Instance;
        if (progression != null)
        {
            // ResetAllCharacters mantém o nível de propósito (item de reset da árvore); aqui ele também recomeça.
            progression.ResetAllCharacters();
            progression.TrySetSharedSkillLevel(progression.InitialSharedSkillLevel);
        }

        // Stats de personagem e alocação de objetos do slot ativo.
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

    /// <summary>Esvazia a pasta do slot (bosses, personagens, inventário, barras, tochas) sem desselecionar o slot.</summary>
    private static void ClearCurrentSlot()
    {
        var slot = SaveSlotAccess.Data;
        if (slot == null || !slot.HasSlotSelected)
        {
            Debug.LogWarning("[SAVE] Nenhum slot selecionado — pasta do slot não foi limpa.");
            return;
        }

        ClearDirectory(slot.SlotDirectory);
        Directory.CreateDirectory(slot.SlotDirectory);

        // Re-seleciona o mesmo slot para quem guarda estado em memória (ex.: loja rotativa) reler o slot vazio.
        slot.SetSlot(slot.SlotIndex, slot.SlotDirectory);
    }

    private static void ClearDirectory(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        // Um ficheiro em uso não pode impedir a limpeza dos restantes.
        foreach (var file in Directory.GetFiles(directory, "*", SearchOption.AllDirectories))
        {
            RunStep(() => File.Delete(file));
        }
    }

    private static void RunStep(Action step)
    {
        try
        {
            step();
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[SAVE] Falha ao limpar o save: {exception}");
        }
    }
}
