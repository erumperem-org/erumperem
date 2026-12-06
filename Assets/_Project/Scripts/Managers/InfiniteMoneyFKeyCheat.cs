using Core.Economy.Currency;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Cheat F10 na exploração: enche a carteira com todas as moedas e salva.
/// Usa a mesma tecla do cheat de dano duplo, que só existe no combate.
/// </summary>
public static class InfiniteMoneyFKeyCheat
{
    private const int CheatBalance = 999999;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Subscribe()
    {
        if (InputManager.Instance == null)
        {
            Debug.LogWarning("[InfiniteMoneyFKeyCheat] InputManager ausente — cheat F10 indisponível.");
            return;
        }

        InputManager.Instance.OnCombatCheatDoubleAllyDamagePressed -= FillWallets;
        InputManager.Instance.OnCombatCheatDoubleAllyDamagePressed += FillWallets;
    }

    private static void FillWallets()
    {
        if (!ExplorationSceneNames.IsOverworldExplorationScene(SceneManager.GetActiveScene().name))
        {
            return;
        }

        foreach (var saveSystem in Object.FindObjectsByType<WalletSaveSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            saveSystem.FillAllCoins(CheatBalance);
        }

        Debug.Log($"Cheat F10 acionado: carteira com {CheatBalance} de cada moeda.");
    }
}
