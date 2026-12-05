using System;
using System.Collections.Generic;
using Erumperem.Input;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Congela o jogo enquanto painéis de pausa estiverem abertos, no overworld e no combate:
/// Time.timeScale = 0 e AudioListener.pause = true. As animações dos painéis usam tempo não escalado.
/// O tempo volta assim que o último painel começa a fechar, sem esperar a animação de saída.
/// A música usa BGM com ignoreListenerPause, então continua.
/// Os painéis são localizados pelo nome, sem alterar cenas ou prefabs.
/// Não toca em timeScale quando não congelou o jogo, para não atropelar outros
/// congelamentos (SafePanel, transições).
/// </summary>
public sealed class PauseTimeController : MonoBehaviour
{
    private const float PanelScanIntervalSeconds = 0.5f;
    // Cenas sem painéis de pausa não devem varrer todos os Transforms para sempre.
    private const int MaxPanelScansPerScene = 10;
    // Almanac should freeze gameplay when open (SaveCanvas root must NOT be listed or it freezes the whole game).
    private static readonly string[] PausePanelNames = { "PausePanel", "SettingsPanel", "TutorialPanel", "AlmanacPanel" };

    private static PauseTimeController _instance;

    private readonly Transform[] _pausePanels = new Transform[PausePanelNames.Length];
    private readonly Dictionary<Animator, AnimatorUpdateMode> _originalAnimatorUpdateModes = new();
    private bool _frozen;
    private bool _shouldFreeze;
    private float _previousTimeScale = 1f;
    private float _nextPanelScanTime;
    private int _panelScansLeft = MaxPanelScansPerScene;

    /// <summary>True enquanto um painel de pausa congela o jogo. Ações de jogo devem ignorar input nesse estado.</summary>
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
        bool shouldFreeze = IsAnyPausePanelOpen();

        if (shouldFreeze != _shouldFreeze)
        {
            _shouldFreeze = shouldFreeze;
            if (shouldFreeze)
            {
                BeginFreeze();
            }
            else
            {
                BeginUnfreeze();
            }
        }

        // UI effect animators inside pause panels (sliders, buttons, etc.) must keep
        // running while Time.timeScale == 0, including panels opened from Pause.
        if (_shouldFreeze)
        {
            SetPausePanelAnimatorsUnscaled();
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // A cena nova comeca viva: os paineis antigos foram destruidos junto com a cena anterior.
        RestorePausePanelAnimators();
        Array.Clear(_pausePanels, 0, _pausePanels.Length);
        _nextPanelScanTime = 0f;
        _panelScansLeft = MaxPanelScansPerScene;
        _shouldFreeze = false;

        if (_frozen)
        {
            _frozen = false;
            AudioListener.pause = false;
            Time.timeScale = 1f;
        }
    }

    private static bool ShouldFreezeInCurrentScene()
    {
        var sceneName = SceneManager.GetActiveScene().name;
        if (string.IsNullOrEmpty(sceneName))
        {
            return true;
        }

        // No gameplay to pause in menus; freezing here breaks UI animations (sliders/buttons).
        if (sceneName.IndexOf("MainMenu", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return false;
        }

        return true;
    }

    private void BeginFreeze()
    {
        // Freeze gameplay immediately; UI panels animate with unscaled time.
        if (!_frozen)
        {
            _previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        }

        _frozen = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
    }

    /// <summary>Descongela o jogo (reset de save/troca de cena forçada): limpa o estado de pausa e restaura timeScale e áudio.</summary>
    public static void ForceResume()
    {
        if (_instance != null)
        {
            _instance._shouldFreeze = false;
            _instance.BeginUnfreeze();
            _instance._previousTimeScale = 1f;
            Time.timeScale = 1f;
        }
        else
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
    }

    private void BeginUnfreeze()
    {
        // Gameplay volta assim que o último painel começa a fechar; a animação
        // de saída continua em tempo não escalado.
        RestorePausePanelAnimators();
        float restoreTimeScale = _previousTimeScale > 0f ? _previousTimeScale : 1f;
        Time.timeScale = restoreTimeScale;
        AudioListener.pause = false;
        _frozen = false;
    }

    private void SetPausePanelAnimatorsUnscaled()
    {
        foreach (Transform panel in _pausePanels)
        {
            if (panel == null)
            {
                continue;
            }

            foreach (Animator animator in panel.GetComponentsInChildren<Animator>(true))
            {
                if (animator == null)
                {
                    continue;
                }

                if (!_originalAnimatorUpdateModes.ContainsKey(animator))
                {
                    _originalAnimatorUpdateModes.Add(animator, animator.updateMode);
                }

                if (animator.updateMode != AnimatorUpdateMode.UnscaledTime)
                {
                    animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                }
            }
        }
    }

    private void RestorePausePanelAnimators()
    {
        foreach (var entry in _originalAnimatorUpdateModes)
        {
            if (entry.Key != null && entry.Key.updateMode != entry.Value)
            {
                entry.Key.updateMode = entry.Value;
            }
        }

        _originalAnimatorUpdateModes.Clear();
    }

    private bool IsAnyPausePanelOpen()
    {
        if (!ShouldFreezeInCurrentScene())
        {
            return false;
        }

        if (_panelScansLeft > 0 && Time.unscaledTime >= _nextPanelScanTime && HasMissingPanelReference())
        {
            _panelScansLeft--;
            _nextPanelScanTime = Time.unscaledTime + PanelScanIntervalSeconds;
            RefreshPausePanels();
        }

        for (int i = 0; i < _pausePanels.Length; i++)
        {
            Transform panel = _pausePanels[i];
            if (panel == null)
            {
                continue;
            }

            // A panel that is closing should not keep the game frozen: exit anim uses unscaled time.
            if (ActivateObjectByInput.IsPanelClosing(panel.gameObject))
            {
                continue;
            }

            if (panel.gameObject.activeSelf)
            {
                return true;
            }
        }

        // Also freeze when the Almanac UI is open (may be toggled outside ActivateObjectByInput bindings).
        if (IsNamedActivePanelOpen("AlmanacPanel"))
        {
            return true;
        }

        return false;
    }

    private static bool IsNamedActivePanelOpen(string panelName)
    {
        Transform[] transforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Transform candidate in transforms)
        {
            if (candidate == null || !candidate.gameObject.scene.IsValid())
            {
                continue;
            }

            if (!candidate.gameObject.activeSelf)
            {
                continue;
            }

            if (!candidate.gameObject.name.StartsWith(panelName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (ActivateObjectByInput.IsPanelClosing(candidate.gameObject))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private bool HasMissingPanelReference()
    {
        for (int i = 0; i < _pausePanels.Length; i++)
        {
            if (_pausePanels[i] == null)
            {
                return true;
            }
        }

        return false;
    }

    private void RefreshPausePanels()
    {
        Transform[] transforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (Transform candidate in transforms)
        {
            if (candidate == null || !candidate.gameObject.scene.IsValid())
            {
                continue;
            }

            int panelIndex = GetPausePanelIndex(candidate.gameObject.name);
            if (panelIndex >= 0 && _pausePanels[panelIndex] == null)
            {
                _pausePanels[panelIndex] = candidate;
            }
        }
    }

    private static int GetPausePanelIndex(string panelName)
    {
        for (int i = 0; i < PausePanelNames.Length; i++)
        {
            if (panelName.StartsWith(PausePanelNames[i], StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }
}
