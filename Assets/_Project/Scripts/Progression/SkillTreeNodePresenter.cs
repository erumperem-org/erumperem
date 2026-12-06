using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Erumperem.Progression
{
    public enum SkillTreeNodeVisualState
    {
        Locked,
        AvailableToUnlock,
        Unlocked,
    }

    /// <summary>
    /// Add manually to each existing skill button; assign the matching <see cref="SkillTreeNodeAsset"/>.
    /// Visual decisions (colors, etc.) live in <see cref="SkillTreeView"/>; this script only forwards them.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public sealed class SkillTreeNodePresenter : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        /// <summary>Hover mistura a cor de hover da SkillTreeView ao tint e dá um punch simples de escala.</summary>
        private static readonly Color FallbackHoverColor = new(1f, 0.9f, 0.35f, 1f);
        private const float FallbackHoverBlend = 0.3f;
        private const float HoverPunchScale = 0.08f;
        private const float HoverPunchDuration = 0.2f;

        [SerializeField] private SkillTreeNodeAsset _nodeAsset;

        [Header("Ícone (Opcional - resolvido automaticamente se não atribuído)")]
        [Tooltip("Sobrescreve diretamente o sprite de ícone exibido no painel de detalhes.")]
        [SerializeField] private Sprite _iconOverride;
        [Tooltip("Componente Image específico que contém o ícone da habilidade neste botão.")]
        [SerializeField] private Image _iconImage;

        private Button _button;
        private Image _resolvedTintTargetImage;
        private SkillTreeView _owner;
        private Color _appliedTint = Color.white;
        private Vector3 _baseScale = Vector3.one;
        private Tween _hoverPunch;
        private bool _isHovered;

        public SkillTreeNodeAsset NodeAsset => _nodeAsset;

        private void Awake()
        {
            _button = GetComponent<Button>();
            // Sem transição de cor do Button: o hover passa a ser o tint de ApplyHoverTint.
            _button.transition = Selectable.Transition.None;
            _baseScale = transform.localScale;
            ResolveTintTargetIfMissing();
        }

        private void OnDisable()
        {
            _hoverPunch?.Kill();
            _hoverPunch = null;
            transform.localScale = _baseScale;
            ApplyHoverTint(false);
        }

        private void PlayHoverPunch()
        {
            _hoverPunch?.Kill();
            transform.localScale = _baseScale;
            _hoverPunch = transform
                .DOPunchScale(_baseScale * HoverPunchScale, HoverPunchDuration, 6, 0.5f)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnKill(() => _hoverPunch = null);
        }

        private void ResolveTintTargetIfMissing()
        {
            if (_resolvedTintTargetImage != null || _button == null)
            {
                return;
            }

            _resolvedTintTargetImage = _button.targetGraphic as Image;
            if (_resolvedTintTargetImage == null)
            {
                _resolvedTintTargetImage = _button.image;
            }
        }

        internal void BindToOwner(SkillTreeView owner)
        {
            _owner = owner;
            if (_button == null)
            {
                _button = GetComponent<Button>();
            }

            ResolveTintTargetIfMissing();

            if (_button != null)
            {
                _button.onClick.RemoveListener(OnButtonClicked);
                _button.onClick.AddListener(OnButtonClicked);
            }
        }

        internal void ApplyVisualState(SkillTreeNodeVisualState state, Color tintColor)
        {
            if (_button != null)
            {
                var canUnlock = state == SkillTreeNodeVisualState.AvailableToUnlock;
                // Overworld SkillTreeNonInteractPanel disables Buttons in the scene;
                // re-enable the component so Available nodes can actually unlock.
                _button.enabled = true;
                // In view-only panels, nodes are display-only (no unlock clicks). Arrows remain separate.
                var viewOnly = _owner != null && _owner.IsViewOnly;
                _button.interactable = !viewOnly && canUnlock;
            }

            _appliedTint = tintColor;
            // Refreshes (ex.: after unlocking) must not drop the hover while the mouse is still over the node.
            ApplyHoverTint(_isHovered);
        }

        private void ApplyHoverTint(bool hovered)
        {
            _isHovered = hovered;
            if (_resolvedTintTargetImage == null)
            {
                return;
            }

            _resolvedTintTargetImage.color = hovered ? GetHoverTint() : _appliedTint;
        }

        private Color GetHoverTint()
        {
            if (_owner != null)
            {
                return _owner.GetNodeHoverTint(_appliedTint);
            }

            var fallback = Color.Lerp(_appliedTint, FallbackHoverColor, FallbackHoverBlend);
            fallback.a = _appliedTint.a;
            return fallback;
        }

        public void OnPointerExit(PointerEventData eventData) => ApplyHoverTint(false);

        private void OnButtonClicked()
        {
            if (_owner == null || _nodeAsset == null)
            {
                return;
            }

            _owner.NotifyNodePointerActivated(_nodeAsset);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            ApplyHoverTint(true);
            PlayHoverPunch();
            if (_owner == null || _nodeAsset == null)
            {
                return;
            }

            _owner.ShowDetails(_nodeAsset, GetNodeIcon());
        }

        /// <summary>
        /// Obtém o Sprite de ícone desta habilidade a partir de override, da imagem do botão,
        /// de um filho 'Icon' ou do próprio nó.
        /// </summary>
        public Sprite GetNodeIcon()
        {
            if (_iconOverride != null)
            {
                return _iconOverride;
            }

            if (_iconImage != null && _iconImage.sprite != null)
            {
                return _iconImage.sprite;
            }

            var childIconTransform = transform.Find("Icon");
            if (childIconTransform != null && childIconTransform.TryGetComponent<Image>(out var childImg) && childImg.sprite != null)
            {
                return childImg.sprite;
            }

            ResolveTintTargetIfMissing();
            if (_resolvedTintTargetImage != null && _resolvedTintTargetImage.sprite != null)
            {
                return _resolvedTintTargetImage.sprite;
            }

            if (_button != null && _button.image != null && _button.image.sprite != null)
            {
                return _button.image.sprite;
            }

            return _nodeAsset != null ? _nodeAsset.Icon : null;
        }
    }
}