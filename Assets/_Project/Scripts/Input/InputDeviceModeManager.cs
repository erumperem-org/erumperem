
using System;
using System.Collections.Generic;
using System.Reflection;
using Erumperem.Combat;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public enum InputControlMode
{
    Mouse,
    Keyboard
}

[DefaultExecutionOrder(-32000)]
[DisallowMultipleComponent]
public sealed class InputDeviceModeManager : MonoBehaviour
{
    private static readonly FieldInfo InputManagerHasPointerField = typeof(InputManager).GetField("_hasPointerScreenPosition", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo CombatLeftClickField = typeof(CombatPrototypeController).GetField("_leftClickPressedThisFrame", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo CombatRightClickField = typeof(CombatPrototypeController).GetField("_rightClickPressedThisFrame", BindingFlags.Instance | BindingFlags.NonPublic);

    private static InputDeviceModeManager _instance;

    [SerializeField, Min(0f)] private float mouseMovementThreshold = 1.5f;

    private readonly Dictionary<BaseInputModule, bool> _inputModulePreviousStates = new();
    private InputControlMode _currentMode = InputControlMode.Mouse;
    private bool _mouseBlockingApplied;
    private ScrollRect _pendingScrollRect;
    private float _pendingScrollY;
    private float _pendingScrollNormalizedPosition;
    private float _pendingScrollContentY;
    private int _pendingScrollFrame = -1;

    public static InputDeviceModeManager Instance => _instance;
    public static InputControlMode CurrentMode => _instance != null ? _instance._currentMode : InputControlMode.Mouse;
    public static bool IsKeyboardMode => CurrentMode == InputControlMode.Keyboard;
    public static bool IsMouseMode => CurrentMode == InputControlMode.Mouse;

    public event Action<InputControlMode> ModeChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnsureInstanceExists()
    {
        if (FindFirstObjectByType<InputDeviceModeManager>(FindObjectsInactive.Include) != null)
        {
            return;
        }

        var managerObject = new GameObject(nameof(InputDeviceModeManager));
        managerObject.AddComponent<InputDeviceModeManager>();
    }

    public static void UseKeyboardMode()
    {
        _instance?.SetMode(InputControlMode.Keyboard);
    }

    public static void UseMouseMode()
    {
        _instance?.SetMode(InputControlMode.Mouse);
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnDisable()
    {
        ClearPendingScroll();
        ReleaseMouseBlocking();
    }

    private void OnDestroy()
    {
        ReleaseMouseBlocking();

        if (_instance == this)
        {
            _instance = null;
        }
    }

    private void Update()
    {
        DetectLastUsedDevice();
        PreparePageScrollFallback();

        if (!IsExclusiveInputContextActive())
        {
            ReleaseMouseBlocking();
            return;
        }

        if (_currentMode == InputControlMode.Keyboard)
        {
            if (KeyboardNavigablePanel.Current != null)
            {
                InvalidateCombatPointer();
                ClearCombatMouseClickFlags();
                ReleaseMouseBlocking();
            }
            else
            {
                ApplyMouseBlocking();
            }

            return;
        }

        ReleaseMouseBlocking();
    }

    private void LateUpdate()
    {
        if (_pendingScrollFrame != Time.frameCount)
        {
            ClearPendingScroll();
            return;
        }

        ScrollRect scroll = _pendingScrollRect;
        float wheelY = _pendingScrollY;
        float previousNormalized = _pendingScrollNormalizedPosition;
        float previousContentY = _pendingScrollContentY;
        ClearPendingScroll();

        if (!IsEligiblePageScroll(scroll, KeyboardNavigablePanel.Current))
        {
            return;
        }

        if (Mathf.Abs(scroll.verticalNormalizedPosition - previousNormalized) > 0.0001f || Mathf.Abs(scroll.content.anchoredPosition.y - previousContentY) > 0.01f)
        {
            return;
        }

        Canvas.ForceUpdateCanvases();

        RectTransform viewport = scroll.viewport != null ? scroll.viewport : scroll.transform as RectTransform;

        if (viewport == null)
        {
            return;
        }

        float scrollableHeight = scroll.content.rect.height - viewport.rect.height;

        if (scrollableHeight <= 1f)
        {
            return;
        }

        float wheelSteps = Mathf.Clamp(Mathf.Abs(wheelY) / 120f, 0.15f, 4f);
        float normalizedStep = Mathf.Clamp(scroll.scrollSensitivity / scrollableHeight, 0.1f, 0.5f) * wheelSteps;
        float nextPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + Mathf.Sign(wheelY) * normalizedStep);

        if (Mathf.Abs(nextPosition - scroll.verticalNormalizedPosition) > 0.00001f)
        {
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = nextPosition;
        }
    }

    private void DetectLastUsedDevice()
    {
        if (Mouse.current != null && Mouse.current.scroll.ReadValue().sqrMagnitude > 0f)
        {
            SetMode(InputControlMode.Mouse);
            return;
        }

        if (WasKeyboardUsedThisFrame())
        {
            SetMode(InputControlMode.Keyboard);
            return;
        }

        if (WasMouseUsedThisFrame())
        {
            SetMode(InputControlMode.Mouse);
        }
    }

    private bool WasKeyboardUsedThisFrame()
    {
        var keyboard = Keyboard.current;

        if (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
        {
            return true;
        }

        var gamepad = Gamepad.current;

        if (gamepad == null)
        {
            return false;
        }

        if (gamepad.buttonSouth.wasPressedThisFrame || gamepad.buttonEast.wasPressedThisFrame || gamepad.buttonWest.wasPressedThisFrame || gamepad.buttonNorth.wasPressedThisFrame)
        {
            return true;
        }

        if (gamepad.dpad.up.wasPressedThisFrame || gamepad.dpad.down.wasPressedThisFrame || gamepad.dpad.left.wasPressedThisFrame || gamepad.dpad.right.wasPressedThisFrame)
        {
            return true;
        }

        return gamepad.leftStick.ReadValue().sqrMagnitude >= 0.25f;
    }

    private bool WasMouseUsedThisFrame()
    {
        var mouse = Mouse.current;

        if (mouse == null)
        {
            return false;
        }

        if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame)
        {
            return true;
        }

        if (mouse.scroll.ReadValue().sqrMagnitude > 0f)
        {
            return true;
        }

        var delta = mouse.delta.ReadValue();
        return delta.sqrMagnitude >= mouseMovementThreshold * mouseMovementThreshold;
    }

    private void SetMode(InputControlMode mode)
    {
        if (_currentMode == mode)
        {
            return;
        }

        _currentMode = mode;

        if (_currentMode == InputControlMode.Keyboard && KeyboardNavigablePanel.Current == null && IsExclusiveInputContextActive())
        {
            ApplyMouseBlocking();
        }
        else
        {
            ReleaseMouseBlocking();
        }

        ModeChanged?.Invoke(_currentMode);
    }

    private void PreparePageScrollFallback()
    {
        if (Mouse.current == null)
        {
            return;
        }

        float wheelY = Mouse.current.scroll.ReadValue().y;

        if (Mathf.Abs(wheelY) <= 0.001f)
        {
            return;
        }

        ScrollRect scroll = FindPageScrollUnderMouse(Mouse.current.position.ReadValue());

        if (scroll == null)
        {
            return;
        }

        _pendingScrollRect = scroll;
        _pendingScrollY = wheelY;
        _pendingScrollNormalizedPosition = scroll.verticalNormalizedPosition;
        _pendingScrollContentY = scroll.content.anchoredPosition.y;
        _pendingScrollFrame = Time.frameCount;
    }

    private static ScrollRect FindPageScrollUnderMouse(Vector2 mousePosition)
    {
        KeyboardNavigablePanel activePanel = KeyboardNavigablePanel.Current;

        if (EventSystem.current != null)
        {
            PointerEventData pointer = new PointerEventData(EventSystem.current);
            pointer.position = mousePosition;
            List<RaycastResult> hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);

            foreach (RaycastResult hit in hits)
            {
                if (hit.gameObject == null)
                {
                    continue;
                }

                Transform current = hit.gameObject.transform;

                while (current != null)
                {
                    ScrollRect candidate = current.GetComponent<ScrollRect>();

                    if (IsEligiblePageScroll(candidate, activePanel) && IsMouseInsideViewport(candidate, mousePosition))
                    {
                        return candidate;
                    }

                    current = current.parent;
                }
            }
        }

        ScrollRect best = null;
        int bestDepth = -1;
        ScrollRect[] scrolls = FindObjectsByType<ScrollRect>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        foreach (ScrollRect candidate in scrolls)
        {
            if (!IsEligiblePageScroll(candidate, activePanel) || !IsMouseInsideViewport(candidate, mousePosition))
            {
                continue;
            }

            int depth = 0;
            Transform current = candidate.transform;

            while (current != null)
            {
                depth++;
                current = current.parent;
            }

            if (depth > bestDepth)
            {
                best = candidate;
                bestDepth = depth;
            }
        }

        return best;
    }

    private static bool IsEligiblePageScroll(ScrollRect scroll, KeyboardNavigablePanel activePanel)
    {
        if (scroll == null || !scroll.isActiveAndEnabled || !scroll.vertical || scroll.content == null || !scroll.gameObject.activeInHierarchy)
        {
            return false;
        }

        if (activePanel != null)
        {
            Transform navigationRoot = activePanel.NavigationRoot;

            if (navigationRoot == null || scroll.transform != navigationRoot && !scroll.transform.IsChildOf(navigationRoot))
            {
                return false;
            }
        }

        Transform current = scroll.transform;

        while (current != null)
        {
            if (string.Equals(current.name, "Dropdown List", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            CanvasGroup[] groups = current.GetComponents<CanvasGroup>();

            foreach (CanvasGroup group in groups)
            {
                if (group != null && group.alpha <= 0.001f)
                {
                    return false;
                }
            }

            current = current.parent;
        }

        return true;
    }

    private static bool IsMouseInsideViewport(ScrollRect scroll, Vector2 mousePosition)
    {
        RectTransform viewport = scroll.viewport != null ? scroll.viewport : scroll.transform as RectTransform;

        if (viewport == null)
        {
            return false;
        }

        Canvas canvas = scroll.GetComponentInParent<Canvas>();
        Camera eventCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        return RectTransformUtility.RectangleContainsScreenPoint(viewport, mousePosition, eventCamera);
    }

    private void ClearPendingScroll()
    {
        _pendingScrollRect = null;
        _pendingScrollY = 0f;
        _pendingScrollNormalizedPosition = 0f;
        _pendingScrollContentY = 0f;
        _pendingScrollFrame = -1;
    }

    private bool IsExclusiveInputContextActive()
    {
        if (KeyboardNavigablePanel.Current != null)
        {
            return true;
        }

        return FindFirstObjectByType<CombatInputController>() != null && FindFirstObjectByType<CombatPrototypeController>() != null;
    }

    private void ApplyMouseBlocking()
    {
        InvalidateCombatPointer();
        ClearCombatMouseClickFlags();
        DisableEventSystemInputModules();
        _mouseBlockingApplied = true;
    }

    private void ReleaseMouseBlocking()
    {
        if (!_mouseBlockingApplied && _inputModulePreviousStates.Count == 0)
        {
            return;
        }

        foreach (var entry in _inputModulePreviousStates)
        {
            if (entry.Key != null)
            {
                entry.Key.enabled = entry.Value;
            }
        }

        _inputModulePreviousStates.Clear();
        _mouseBlockingApplied = false;
    }

    private void InvalidateCombatPointer()
    {
        var inputManager = InputManager.Instance;

        if (inputManager == null || InputManagerHasPointerField == null)
        {
            return;
        }

        InputManagerHasPointerField.SetValue(inputManager, false);
    }

    private void ClearCombatMouseClickFlags()
    {
        var combatControllers = FindObjectsByType<CombatPrototypeController>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        for (var controllerIndex = 0; controllerIndex < combatControllers.Length; controllerIndex++)
        {
            var combatController = combatControllers[controllerIndex];

            if (combatController == null)
            {
                continue;
            }

            CombatLeftClickField?.SetValue(combatController, false);
            CombatRightClickField?.SetValue(combatController, false);
        }
    }

    private void DisableEventSystemInputModules()
    {
        var inputModules = FindObjectsByType<BaseInputModule>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        for (var moduleIndex = 0; moduleIndex < inputModules.Length; moduleIndex++)
        {
            var inputModule = inputModules[moduleIndex];

            if (inputModule == null)
            {
                continue;
            }

            if (!_inputModulePreviousStates.ContainsKey(inputModule))
            {
                _inputModulePreviousStates[inputModule] = inputModule.enabled;
            }

            if (inputModule.enabled)
            {
                inputModule.enabled = false;
            }
        }
    }
}
