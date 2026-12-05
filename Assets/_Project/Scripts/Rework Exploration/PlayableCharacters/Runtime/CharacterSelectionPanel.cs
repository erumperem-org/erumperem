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
        AllyCharacterStatDefinition selectedCharacterData = selectedCharacter.info;

        characterName.text = selectedCharacterData.DisplayName;
        characterRole.text = selectedCharacter.CurrentState.ToString();

        bool isCompanion = selectedCharacter.CurrentState == CharacterState.Companion;

        // Se for Companion, o botão de "main" faz swap em vez de promote,
        // então continua habilitado (nunca desabilita aqui).
        promoteToInGameButton.interactable = true;
        promoteToCompanionButton.interactable = !isCompanion;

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
        controller.ExecuteOperation(new PromoteToCompanionOperation(selectedCharacter.CharacterId));
        ClosePanel();
    }
}