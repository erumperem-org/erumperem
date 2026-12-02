using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Services.DebugUtilities;

public class ChangePanelButtonController : UiButtonController<ChangePanelButtonModel>
{
    private const string BackButtonName = "BtnBack";

    [Header("Transition")]
    [Tooltip("Used only by the BtnBack object. If empty, the transition is resolved from the panel being hidden.")]
    [SerializeField] private PanelTransition panelTransition;

    [SerializeField] private bool useCloseTransition = true;

    [Tooltip("Optional scene object name used when the target panel is not assigned directly.")]
    [SerializeField] private string panelToOpenName;

    private bool isChangingPanel;
    private Button unityButton;

    private void Awake()
    {
        if (panelTransition == null)
            panelTransition = ResolvePanelTransition();

        unityButton = GetComponent<Button>();

        if (unityButton != null)
            unityButton.onClick.AddListener(HandleUnityButtonClick);
    }

    private void OnDestroy()
    {
        if (unityButton != null)
            unityButton.onClick.RemoveListener(HandleUnityButtonClick);
    }

    private void HandleUnityButtonClick()
    {
        if (isChangingPanel)
            return;

        ChangePanelAsync();
    }

    private PanelTransition ResolvePanelTransition()
    {
        if (!IsBackButton())
            return null;

        GameObject panelToHide = uiButtonModel.panelToHide;

        if (panelToHide == null)
            return null;

        Transform panelTransform = panelToHide.transform;
        bool buttonBelongsToPanel = transform == panelTransform ||
                                    transform.IsChildOf(panelTransform);

        if (!buttonBelongsToPanel)
            return null;

        return panelToHide.GetComponentInChildren<PanelTransition>(true) ??
               GetComponentInParent<PanelTransition>(true);
    }

    private GameObject ResolvePanelToOpen()
    {
        if (string.IsNullOrWhiteSpace(panelToOpenName))
            return null;

        var activeScene = gameObject.scene;
        if (!activeScene.IsValid())
            return null;

        foreach (GameObject sceneRoot in activeScene.GetRootGameObjects())
        {
            foreach (Transform candidate in sceneRoot.GetComponentsInChildren<Transform>(true))
            {
                if (candidate.name == panelToOpenName)
                    return candidate.gameObject;
            }
        }

        return null;
    }

    private bool IsBackButton()
    {
        return transform.name.Equals(BackButtonName, StringComparison.OrdinalIgnoreCase);
    }

    private bool ShouldUseCloseTransition()
    {
        return useCloseTransition && panelTransition != null;
    }

    protected override bool ShouldHandlePointerEnter(PointerEventData eventData)
    {
        return !isDisabled && !isChangingPanel;
    }

    protected override bool ShouldHandlePointerExit(PointerEventData eventData)
    {
        return !isDisabled && !isChangingPanel;
    }

    protected override bool ShouldHandlePointerDown(PointerEventData eventData)
    {
        return !isDisabled && !isChangingPanel;
    }

    protected override void OnPointerDownHandled(PointerEventData eventData)
    {
        if (unityButton != null || isChangingPanel)
            return;

        ChangePanelAsync();
    }



    private async void ChangePanelAsync()
    {
        isChangingPanel = true;

        try
        {
            UIManager uiManager = UIManager.Instance;

            if (uiManager == null)
            {
                Debug.LogWarning(
                    $"{nameof(ChangePanelButtonController)}: " +
                    $"{nameof(UIManager)}.{nameof(UIManager.Instance)} is null.",
                    this
                );
                return;
            }

            bool panelHandledByController = false;

            if (uiButtonModel.panelToHide != null)
            {
                // Route through ActivateObjectByInput when the panel is bound there, so Close/Continue/Back
                // use the same close animation and timing as the keyboard toggle (including Pause with timeScale 0).
                panelHandledByController = Erumperem.Input.ActivateObjectByInput.TryClosePanel(uiButtonModel.panelToHide);

                if (!panelHandledByController && ShouldUseCloseTransition())
                {
                    panelTransition ??= ResolvePanelTransition();

                    if (panelTransition != null)
                    {
                        await panelTransition.CloseAsync();
                    }
                    else
                    {
                        Debug.LogWarning(
                            $"{nameof(ChangePanelButtonController)} on '{name}' could not find a " +
                            $"{nameof(PanelTransition)} in its parent hierarchy. The panel will close without animation.",
                            this
                        );
                    }
                }

                if (!panelHandledByController)
                {
                    uiManager.ClosePanel(uiButtonModel.panelToHide);
                }
            }

            GameObject panelToOpen = uiButtonModel.panelToOpen != null
                ? uiButtonModel.panelToOpen
                : ResolvePanelToOpen();

            if (panelToOpen != null)
                uiManager.OpenPanel(panelToOpen);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
        }
        finally
        {
            isChangingPanel = false;
        }
    }
}