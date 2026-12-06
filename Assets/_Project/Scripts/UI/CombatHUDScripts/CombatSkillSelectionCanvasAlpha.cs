using Game.Core.Domain;
using UnityEngine;

namespace Erumperem.Combat
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class CombatSkillSelectionCanvasAlpha : MonoBehaviour
    {
        [SerializeField] private CombatPrototypeController combatController;
        [SerializeField] private CombatPresentationHub presentationHub;
        [SerializeField] private bool controlInteractable = false;
        [SerializeField] private bool controlBlocksRaycasts = true;

        private CanvasGroup _canvasGroup;
        private bool _isActionExecuting;
        private bool _isCombatEnded;
        private float _lastAppliedAlpha = -1f;

        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            ResolveReferencesIfMissing();
        }

        private void OnEnable()
        {
            _isActionExecuting = false;
            _isCombatEnded = false;
            _lastAppliedAlpha = -1f;

            ResolveReferencesIfMissing();

            if (presentationHub != null)
            {
                presentationHub.ActionPresentationStarted += HandleActionPresentationStarted;
                presentationHub.ActionPresentationEnded += HandleActionPresentationEnded;
                presentationHub.CombatEnded += HandleCombatEnded;
            }

            EvaluateAndApplyAlpha(force: true);
        }

        private void OnDisable()
        {
            if (presentationHub != null)
            {
                presentationHub.ActionPresentationStarted -= HandleActionPresentationStarted;
                presentationHub.ActionPresentationEnded -= HandleActionPresentationEnded;
                presentationHub.CombatEnded -= HandleCombatEnded;
            }
        }

        private void LateUpdate()
        {
            EvaluateAndApplyAlpha(force: false);
        }

        private void ResolveReferencesIfMissing()
        {
            if (combatController == null)
            {
                combatController = FindFirstObjectByType<CombatPrototypeController>();
            }

            if (presentationHub == null)
            {
                presentationHub = FindFirstObjectByType<CombatPresentationHub>();
            }
        }

        private void HandleActionPresentationStarted()
        {
            _isActionExecuting = true;
            EvaluateAndApplyAlpha(force: true);
        }

        private void HandleActionPresentationEnded()
        {
            _isActionExecuting = false;
            EvaluateAndApplyAlpha(force: true);
        }

        private void HandleCombatEnded()
        {
            _isCombatEnded = true;
            _isActionExecuting = false;
            EvaluateAndApplyAlpha(force: true);
        }

        private bool ShouldShowAllySkillSelection()
        {
            if (_isCombatEnded || _isActionExecuting)
            {
                return false;
            }

            if (combatController == null || !combatController.IsBattleOngoing)
            {
                return false;
            }

            var pendingPlayerId = combatController.PendingPlayerCombatantId;
            if (string.IsNullOrEmpty(pendingPlayerId))
            {
                return false;
            }

            var activeCombatant = combatController.FindCombatantById(pendingPlayerId);
            if (activeCombatant == null || activeCombatant.Health.IsDead)
            {
                return false;
            }

            if (activeCombatant.Position.Side != Side.Allies)
            {
                return false;
            }

            return combatController.IsPlayerCommandingCombatant(activeCombatant);
        }

        private void EvaluateAndApplyAlpha(bool force)
        {
            if (_canvasGroup == null)
            {
                return;
            }

            var targetAlpha = ShouldShowAllySkillSelection() ? 1f : 0f;
            if (!force && Mathf.Approximately(targetAlpha, _lastAppliedAlpha))
            {
                return;
            }

            _lastAppliedAlpha = targetAlpha;
            _canvasGroup.alpha = targetAlpha;

            var isVisible = targetAlpha > 0.99f;

            if (controlInteractable)
            {
                _canvasGroup.interactable = isVisible;
            }

            if (controlBlocksRaycasts)
            {
                _canvasGroup.blocksRaycasts = isVisible;
            }
        }
    }
}