using Erumperem.Input;
using UnityEngine;

public class SafePanelController : MonoBehaviour
{
    [SerializeField] private GameObject safePanel;

    private void Update()
    {
        if (safePanel != null && safePanel.activeSelf && Input.GetKeyDown(KeyCode.Escape))
        {
            CloseSafe();
        }
    }

    /// <summary>
    /// Opens the safe panel through its registered animation route, then pauses gameplay.
    /// </summary>
    public void OpenSafe()
    {
        if (safePanel != null && !ActivateObjectByInput.TryOpenPanel(safePanel))
        {
            safePanel.SetActive(true);
        }

        Time.timeScale = 0f;
    }

    /// <summary>
    /// Closes the safe panel through its registered animation route, then resumes gameplay.
    /// </summary>
    public void CloseSafe()
    {
        if (safePanel != null && !ActivateObjectByInput.TryClosePanel(safePanel))
        {
            safePanel.SetActive(false);
        }

        Time.timeScale = 1f;
    }
}
