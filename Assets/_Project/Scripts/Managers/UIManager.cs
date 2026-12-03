using UnityEngine;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public void OpenPanel(GameObject panel)
    {
        if (panel == null)
        {
            Debug.LogWarning("UIManager: OpenPanel called with a null panel reference.");
            return;
        }

        if (panel.activeSelf)
        {
            return;
        }

        if (Erumperem.Input.ActivateObjectByInput.TryOpenPanel(panel))
        {
            return;
        }

        panel.SetActive(true);
    }

    public void ClosePanel(GameObject panel)
    {
        if (panel == null)
        {
            Debug.LogWarning("UIManager: ClosePanel called with a null panel reference.");
            return;
        }

        if (!panel.activeSelf)
        {
            return;
        }

        // CharacterSelectionPanel anima a própria saída pelo CharacterSelectionCanvas.
        if (panel.TryGetComponent(out CharacterSelectionCanvas characterSelectionCanvas))
        {
            characterSelectionCanvas.Close();
            return;
        }

        // Prefer the panel controller so closing plays the same animation as input toggles.
        if (Erumperem.Input.ActivateObjectByInput.TryClosePanel(panel))
        {
            return;
        }

        panel.SetActive(false);
    }
}
