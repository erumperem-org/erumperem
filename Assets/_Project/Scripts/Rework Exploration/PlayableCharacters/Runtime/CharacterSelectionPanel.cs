using Erumperem.Characters;
using Erumperem.Input;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CharacterSelectionPanel : MonoBehaviour
{
    [Header("Referências de UI")]
    public TMP_Text characterName;
    public TMP_Text characterRole;
    public Button promoteToInGameButton;
    public Button promoteToCompanionButton;

    [Header("Controlador central")]
    [SerializeField] private PlayableCharacterController controller;

    private PlayableCharacters selectedCharacter;

    public void Open(PlayableCharacters character)
    {
        // O personagem com quem o jogador está interagindo é a fonte da verdade; o argumento
        // serializado no evento pode estar nulo ou apontando para o NPC errado.
        PlayableCharacters interacted = ResolveInteractedCharacter();
        if (interacted != null && character != interacted)
        {
            if (character != null)
            {
                Debug.LogWarning($"{nameof(CharacterSelectionPanel)}: Open recebeu '{character.name}', mas o NPC em interação é '{interacted.name}'. Usando o NPC em interação.");
            }

            character = interacted;
        }

        selectedCharacter = character != null ? character : ResolveDefaultCharacter();
        if (selectedCharacter == null)
        {
            Debug.LogWarning($"{nameof(CharacterSelectionPanel)}: nenhum personagem informado e nenhum Main disponível — painel não aberto.");
            return;
        }

        // O slide de entrada/saída é configurado no CharacterSelectionCanvas do mesmo objeto.
        if (TryGetComponent(out CharacterSelectionCanvas canvas))
        {
            canvas.Show();
        }
        else if (!ActivateObjectByInput.TryOpenPanel(gameObject))
        {
            gameObject.SetActive(true);
        }

        // OnEnable não roda se o painel já estava ativo (ex.: reaberto durante a animação de
        // fechar); sem isto, botões e textos ficariam com o personagem anterior.
        RefreshUI();
    }

    void OnEnable()
    {
        // Sem personagem definido (ex.: ativado via SetActive), usa o Main como padrão.
        selectedCharacter ??= ResolveDefaultCharacter();
        if (selectedCharacter == null)
        {
            Debug.LogWarning($"{nameof(CharacterSelectionPanel)} foi ativado sem selectedCharacter e sem Main disponível.");
            return;
        }

        RefreshUI();
    }

    private static PlayableCharacters ResolveInteractedCharacter()
    {
        // Fonte mais confiável: o NPC cujo OnInteractionStarted acabou de disparar este Open.
        var lastInteracted = InteractionSystem.Concrete.PlayableNpcInteractable.LastInteracted;
        if (lastInteracted != null && lastInteracted.TryGetComponent(out PlayableCharacters npcCharacter))
        {
            return npcCharacter;
        }

        foreach (var sensor in FindObjectsByType<InteractionSystem.InteractionSensor>(FindObjectsSortMode.None))
        {
            if (sensor.isActiveAndEnabled && sensor.CurrentTarget is Component target && target != null)
            {
                var character = target.GetComponentInParent<PlayableCharacters>();
                if (character != null)
                {
                    return character;
                }
            }
        }

        return null;
    }

    private PlayableCharacters ResolveDefaultCharacter()
    {
        if (controller == null)
        {
            controller = FindFirstObjectByType<PlayableCharacterController>();
        }

        return controller != null ? controller.InGameCharacter : null;
    }

    private void RefreshUI()
    {
        if (selectedCharacter == null) return;
        if (controller == null) controller = FindFirstObjectByType<PlayableCharacterController>();

        AllyCharacterStatDefinition selectedCharacterData = selectedCharacter.info;

        characterName.text = selectedCharacterData.DisplayName;
        characterRole.text = selectedCharacter.CurrentState.ToString();

        bool isCompanion = selectedCharacter.CurrentState == CharacterState.Companion;
        bool isInGame = selectedCharacter.CurrentState == CharacterState.InGame;

        // Companion: o botão de "main" faz swap. Já é Main/Companion: o botão do papel atual fica desabilitado.
        promoteToInGameButton.interactable = !isInGame;
        promoteToCompanionButton.interactable = !isCompanion && !isInGame;

        promoteToInGameButton.onClick.RemoveAllListeners();
        promoteToCompanionButton.onClick.RemoveAllListeners();

        promoteToInGameButton.onClick.AddListener(HandlePromoteToInGame);
        promoteToCompanionButton.onClick.AddListener(HandlePromoteToCompanion);
    }

    private void ClosePanel()
    {
        if (TryGetComponent(out CharacterSelectionCanvas canvas))
        {
            canvas.Close();
        }
        else if (!ActivateObjectByInput.TryClosePanel(gameObject))
        {
            gameObject.SetActive(false);
        }
    }

    private void HandlePromoteToInGame()
    {
        if (selectedCharacter == null || controller == null) return;
        if (selectedCharacter.CurrentState == CharacterState.InGame)
        {
            ClosePanel();
            return;
        }

        if (selectedCharacter.CurrentState == CharacterState.Companion)
        {
            controller.ExecuteOperation(new SwapInGameAndCompanionOperation());
        }
        else
        {
            controller.ExecuteOperation(new PromoteToInGameOperation(selectedCharacter.CharacterId));
        }

        ClosePanel();
    }

    private void HandlePromoteToCompanion()
    {
        if (selectedCharacter == null || controller == null) return;
        // Já é Companion (nada a fazer) ou é o Main (promover o Main a Companion quebra a troca/câmera).
        if (selectedCharacter.CurrentState != CharacterState.Resting)
        {
            ClosePanel();
            return;
        }

        controller.ExecuteOperation(new PromoteToCompanionOperation(selectedCharacter.CharacterId));
        ClosePanel();
    }
}