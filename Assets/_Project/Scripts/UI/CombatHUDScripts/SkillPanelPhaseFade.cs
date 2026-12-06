using System.Collections;
using Erumperem.Combat;
using Game.Core.Models;
using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public sealed class SkillPanelPhaseFade : MonoBehaviour
{
    [SerializeField] private CombatSessionHub hub;
    [SerializeField] private float fadeDuration = 0.25f;

    private CanvasGroup canvasGroup;
    private Coroutine fadeRoutine;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
    }

    private void OnEnable()
    {
        if (hub == null) return;
        hub.OnPlayerCommandRequired += HandleCommandRequired;
        hub.OnActionPresentationStarted += HandleActionStarted;
        hub.OnCombatSessionClosed += HandleSessionClosed;
    }

    private void OnDisable()
    {
        if (hub == null) return;
        hub.OnPlayerCommandRequired -= HandleCommandRequired;
        hub.OnActionPresentationStarted -= HandleActionStarted;
        hub.OnCombatSessionClosed -= HandleSessionClosed;
    }

    private void HandleCommandRequired(Combatant _) => FadeTo(1f);

    private void HandleActionStarted() => FadeTo(0f);

    private void HandleSessionClosed() => FadeTo(0f);

    private void FadeTo(float targetAlpha)
    {
        if (fadeRoutine != null)
            StopCoroutine(fadeRoutine);

        if (fadeDuration <= 0f)
        {
            canvasGroup.alpha = targetAlpha;
            return;
        }

        fadeRoutine = StartCoroutine(FadeRoutine(targetAlpha));
    }

    private IEnumerator FadeRoutine(float targetAlpha)
    {
        float startAlpha = canvasGroup.alpha;
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, Mathf.Clamp01(elapsed / fadeDuration));
            yield return null;
        }

        canvasGroup.alpha = targetAlpha;
        fadeRoutine = null;
    }
}