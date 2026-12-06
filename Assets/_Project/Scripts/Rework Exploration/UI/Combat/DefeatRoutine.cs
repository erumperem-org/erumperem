using UnityEngine;
using Core.Inventory;

/// <summary>
/// Rotina de derrota: ao ser habilitado, devolve o grupo aos pontos de descanso (vila),
/// salva o estado e apaga o inventário perdível.
/// Coloque em um GameObject que é ativado quando o jogador perde (ex.: tela de derrota).
/// </summary>
public class DefeatRoutine : MonoBehaviour
{
    public PlayableCharacterController CharacterController;
    public InventoryManager InventoryManager;

    private void OnEnable()
    {
        RunDefeatRoutine();
    }

    /// <summary>Executa a rotina de reset. Também pode ser chamada manualmente.</summary>
    public void RunDefeatRoutine()
    {
        ReturnPartyToVillage();
        ExcludeInventory();
    }

    private void ReturnPartyToVillage()
    {
        if (CharacterController == null)
        {
            Debug.LogError("[DefeatRoutine] Referência de CharacterController não atribuída.", this);
            return;
        }

        var mainCharacter = CharacterController.InGameCharacter;
        if (mainCharacter == null || mainCharacter.RestingPoint == null)
        {
            Debug.LogError("[DefeatRoutine] Referência de MainCharacter ou RestingPoint não atribuída.", this);
            return;
        }

        var companionCharacter = CharacterController.CompanionCharacter;
        if (companionCharacter == null || companionCharacter.RestingPoint == null)
        {
            Debug.LogError("[DefeatRoutine] Referência de CompanionCharacter ou RestingPoint não atribuída.", this);
            return;
        }

        mainCharacter.transform.position = mainCharacter.RestingPoint.position;
        companionCharacter.transform.position = companionCharacter.RestingPoint.position;

        CharacterController.SaveAsync();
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