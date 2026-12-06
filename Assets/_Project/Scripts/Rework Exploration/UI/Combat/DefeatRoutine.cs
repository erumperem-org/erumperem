using UnityEngine;
using Core.Economy.Currency;
using Core.Inventory;

/// <summary>
/// Rotina de derrota: ao ser habilitado, faz o grupo voltar aos pontos de descanso (vila) no próximo
/// load do Overworld e apaga o inventário perdível e o dinheiro, como o Give Up Exploration.
/// Coloque em um GameObject que é ativado quando o jogador perde (ex.: tela de derrota).
/// </summary>
public class DefeatRoutine : MonoBehaviour
{
    public InventoryManager InventoryManager;

    private void OnEnable()
    {
        RunDefeatRoutine();
    }

    /// <summary>Executa a rotina de reset. Também pode ser chamada manualmente.</summary>
    public void RunDefeatRoutine()
    {
        // Os pontos de descanso só existem no Overworld, por isso não dá para mover os personagens aqui.
        CharacterPersistenceService.ClearSavedPositions();
        ExcludeInventory();
        WalletSaveSystem.ClearSceneWallets();
    }

    private void ExcludeInventory()
    {
        if (InventoryManager == null)
        {
            Debug.LogError("[DefeatRoutine] Referência de InventoryManager não atribuída.", this);
            return;
        }

        InventoryManager.ClearInventory(InventoryType.Losable);
    }
}