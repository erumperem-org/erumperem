using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Congela o jogo enquanto o PausePanel estiver aberto, no overworld e no combate:
/// Time.timeScale = 0 (animações, chasers, esperas do combate) e AudioListener.pause
/// (SFX em andamento). A música usa BGM com ignoreListenerPause, então continua.
/// O painel é localizado pelo nome, sem alterar cenas ou prefabs.
/// Não toca em timeScale quando não congelou o jogo, para não atropelar outros
/// congelamentos (SafePanel, transições).
/// </summary>
public sealed class PauseTimeController : MonoBehaviour
{
    private const float PanelScanIntervalSeconds = 0.5f;
    // Cenas sem PausePanel não devem varrer todos os Transforms para sempre.
    private const int MaxPanelScansPerScene = 10;

    private static PauseTimeController _instance;

    private Transform _pausePanel;
    private bool _frozen;
    private float _previousTimeScale = 1f;
    private float _nextPanelScanTime;
    private int _panelScansLeft = MaxPanelScansPerScene;

    /// <summary>True enquanto o PausePanel congela o jogo. Ações de jogo devem ignorar input nesse estado.</summary>
    public static bool IsPaused => _instance != null && _instance._frozen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null)
        {
            return;
        }

        var pauseControllerObject = new GameObject(nameof(PauseTimeController));
        DontDestroyOnLoad(pauseControllerObject);
        _instance = pauseControllerObject.AddComponent<PauseTimeController>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    private void Update()
    {
        bool shouldFreeze = IsPausePanelOpen();

        if (shouldFreeze && !_frozen)
        {
            Freeze();
        }
        else if (!shouldFreeze && _frozen)
        {
            Unfreeze();
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // A cena nova começa viva: o painel antigo foi destruído junto com a cena anterior.
        _pausePanel = null;
        _nextPanelScanTime = 0f;
        _panelScansLeft = MaxPanelScansPerScene;

        if (_frozen)
        {
            _frozen = false;
            AudioListener.pause = false;
            Time.timeScale = 1f;
        }
    }

    private void Freeze()
    {
        _previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        _frozen = true;
    }

    private void Unfreeze()
    {
        if (Time.timeScale <= 0f)
        {
            Time.timeScale = _previousTimeScale;
        }

        AudioListener.pause = false;
        _frozen = false;
    }

    private bool IsPausePanelOpen()
    {
        if (_pausePanel == null && _panelScansLeft > 0 && Time.unscaledTime >= _nextPanelScanTime)
        {
            _panelScansLeft--;
            _nextPanelScanTime = Time.unscaledTime + PanelScanIntervalSeconds;
            _pausePanel = FindPausePanel();
        }

        return _pausePanel != null && _pausePanel.gameObject.activeInHierarchy;
    }

    private static Transform FindPausePanel()
    {
        Transform[] transforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (Transform candidate in transforms)
        {
            if (candidate != null
                && candidate.gameObject.scene.IsValid()
                && candidate.gameObject.name.StartsWith("PausePanel", StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        return null;
    }
}
