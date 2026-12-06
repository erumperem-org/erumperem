using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using Erumperem.Combat;
using Erumperem.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Game.Core.Models;
using Game.Core.Progression;

namespace Erumperem.Progression
{
    /// <summary>
    /// Skill tree UI for Wulfric, Buck and Matsuda with shared skill-point budget and arrow navigation.
    /// </summary>
    public sealed class SkillTreeView : MonoBehaviour
    {
        [Serializable]
        public struct SkillTreeCharacterUiProfile
        {
            public string ProgressionCharacterId;
            public string SkillTreeTitle;
            public Sprite PortraitSprite;
            public Color PanelBackgroundColor;
            public GameObject SkillTreeRoot;
        }

        [Serializable]
        public struct DetailUiBindings
        {
            public TMP_Text Title;
            public TMP_Text Body;
            public Image Icon;

            public void Apply(SkillTreeNodeAsset nodeAsset, Sprite icon = null)
            {
                if (Title != null)
                {
                    Title.text = PlayerFacingText.FormatSkillTreeNodeTitle(nodeAsset);
                }

                if (Body != null)
                {
                    Body.text = PlayerFacingText.FormatSkillTreeNodeDescription(nodeAsset);
                }

                if (Icon != null)
                {
                    if (icon != null)
                    {
                        Icon.sprite = icon;
                        Icon.enabled = true;
                        Icon.gameObject.SetActive(true);
                    }
                    else
                    {
                        Icon.sprite = null;
                        Icon.enabled = false;
                    }
                }
            }

            public void Clear()
            {
                if (Title != null)
                {
                    Title.text = string.Empty;
                }

                if (Body != null)
                {
                    Body.text = string.Empty;
                }

                if (Icon != null)
                {
                    Icon.sprite = null;
                    Icon.enabled = false;
                }
            }
        }

        private static readonly Color DefaultWulfricBackground = new(0.17f, 0.21f, 0.23f, 0.996f);
        private static readonly Color DefaultBuckBackground = new(0.25f, 0.19f, 0.18f, 0.996f);
        private static readonly Color DefaultMatsudaBackground = new(0.22f, 0.17f, 0.26f, 0.996f);

        [Header("Data")]
        [SerializeField] private PlayerProgressionService _progressionService;
        [SerializeField] private SkillVisualCatalog _skillVisualCatalog;

        [Header("Navigation")]
        [SerializeField] private Button _arrowLeftButton;
        [SerializeField] private Button _arrowRightButton;
        [SerializeField] private float _arrowSlideDuration = 0.3f;

        [Header("Mode")]
        [Tooltip("Quando verdadeiro, o painel �s� permite visualiza��s�o (setas funcionam, n�s nǜo desbloqueiam).")]
        [SerializeField] private bool _viewOnly;

        [Header("Character profiles (order = arrow cycle)")]
        [SerializeField]
        private SkillTreeCharacterUiProfile[] _characterProfiles =
        {
            new()
            {
                ProgressionCharacterId = "wulfric",
                SkillTreeTitle = "Splintered Knight",
                PanelBackgroundColor = DefaultWulfricBackground,
                SkillTreeRoot = null
            },
            new()
            {
                ProgressionCharacterId = "buck",
                SkillTreeTitle = "The Gunslinger",
                PanelBackgroundColor = DefaultBuckBackground,
                SkillTreeRoot = null
            },
            new()
            {
                ProgressionCharacterId = "matsuda",
                SkillTreeTitle = "The Star",
                PanelBackgroundColor = DefaultMatsudaBackground,
                SkillTreeRoot = null
            },
        };

        [Header("Panel chrome")]
        [SerializeField] private TMP_Text _skillTreeTitleText;
        [SerializeField] private Image _portraitImage;
        [SerializeField] private Image _panelBackgroundImage;

        [Header("Shared skill budget")]
        [SerializeField] private TMP_Text _levelTextValue;

        [Header("Reset")]
        [SerializeField] private Button _resetSkillsButton;

        [Header("Tints (applied to each button image)")]
        [SerializeField] private Color _lockedTint = new(0.55f, 0.55f, 0.6f, 1f);
        [SerializeField] private Color _availableTint = Color.white;
        [Tooltip("Cor de skill comprada quando o nó não pertence a tree1/2/3 (ex.: inatas).")]
        [SerializeField] private Color _unlockedTint = new(0.4f, 0.85f, 0.45f, 1f);

        [Header("Hover")]
        [Tooltip("Cor misturada ao tint do nó enquanto o mouse está em cima.")]
        [SerializeField] private Color _nodeHoverColor = new(1f, 0.9f, 0.35f, 1f);
        [Tooltip("Quanto da cor de hover é aplicada (0 = nada, 1 = cor pura).")]
        [Range(0f, 1f)]
        [SerializeField] private float _nodeHoverBlend = 0.3f;

        internal Color GetNodeHoverTint(Color baseTint)
        {
            Color hoverTint = Color.Lerp(baseTint, _nodeHoverColor, _nodeHoverBlend);
            hoverTint.a = baseTint.a;
            return hoverTint;
        }

        [Header("Purchased tint per tree (global — all characters)")]
        [Tooltip("Skill comprada na árvore da esquerda (nodeId contém _tree1_).")]
        [SerializeField] private Color _unlockedTintTree1 = new(0.4f, 0.85f, 0.45f, 1f);
        [Tooltip("Skill comprada na árvore do meio (nodeId contém _tree2_).")]
        [SerializeField] private Color _unlockedTintTree2 = new(0.4f, 0.85f, 0.45f, 1f);
        [Tooltip("Skill comprada na árvore da direita (nodeId contém _tree3_).")]
        [SerializeField] private Color _unlockedTintTree3 = new(0.4f, 0.85f, 0.45f, 1f);

        [Header("UI (optional)")]
        [SerializeField] private TMP_Text _pointsLabel;
        [SerializeField] private DetailUiBindings _detailPanel;

        [Header("Diagnostics")]
        [Tooltip("Logs why each node ends up Locked.")]
        [SerializeField] private bool _logVisualStateDecisions;

        private readonly List<SkillTreeNodePresenter> _presenters = new();
        private CharacterSkillTreesDefinition _characterTrees;
        private int _currentProfileIndex;
        private bool _subscribedToService;
        private Coroutine _arrowNavigationCoroutine;
        private RectTransform _arrowSlideFromRect;
        private RectTransform _arrowSlideToRect;
        private Vector2 _arrowSlideFromBasePos;
        private Vector2 _arrowSlideToBasePos;
        private bool _arrowSlideHasSnapshot;

        public string CurrentProgressionCharacterId =>
            _characterProfiles.Length > 0
                ? _characterProfiles[_currentProfileIndex].ProgressionCharacterId
                : string.Empty;

        public bool IsViewOnly => _viewOnly;

        private void Awake()
        {
            TryAutoBindHierarchyReferences();
            EnsureSharedSkillLevelClickCheatBound();

            // Overworld panel is view-only by convention (name contains "NonInteract").
            if (!_viewOnly && gameObject.name.IndexOf("NonInteract", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _viewOnly = true;
            }

            ApplyViewOnlyMode();
        }

        private void ApplyViewOnlyMode()
        {
            if (!_viewOnly)
            {
                return;
            }

            // In view-only mode (overworld non-interact panel), hide/disable reset and prevent unlock clicks.
            if (_resetSkillsButton != null)
            {
                _resetSkillsButton.gameObject.SetActive(false);
                _resetSkillsButton.interactable = false;
            }
        }

        private void OnEnable()
        {
            EnsureProgressionServiceReady();
            EnsureSubscribed();
            BindNavigationButtons();
            ApplyCharacterSelection(_currentProfileIndex);
        }

        private void OnDisable()
        {
            if (_arrowNavigationCoroutine != null)
            {
                StopCoroutine(_arrowNavigationCoroutine);
                _arrowNavigationCoroutine = null;
            }

            RestoreArrowSlideSnapshot();
            Unsubscribe();
            UnbindNavigationButtons();
        }

        private void Start()
        {
            EnsureProgressionServiceReady();
            EnsureSubscribed();
            ApplyCharacterSelection(_currentProfileIndex);
        }

        public void SelectNextCharacter()
        {
            if (_characterProfiles.Length == 0)
            {
                return;
            }

            var nextIndex = (_currentProfileIndex + 1) % _characterProfiles.Length;
            PlayArrowNavigation(1, nextIndex);
        }

        public void SelectPreviousCharacter()
        {
            if (_characterProfiles.Length == 0)
            {
                return;
            }

            var previousIndex = (_currentProfileIndex - 1 + _characterProfiles.Length) % _characterProfiles.Length;
            PlayArrowNavigation(-1, previousIndex);
        }

        public void SelectCharacterByIndex(int profileIndex)
        {
            if (profileIndex < 0 || profileIndex >= _characterProfiles.Length)
            {
                return;
            }

            ApplyCharacterSelection(profileIndex);
        }

        public void ResetCurrentCharacterSkillTree()
        {
            var service = ResolveService();
            if (service == null || string.IsNullOrWhiteSpace(CurrentProgressionCharacterId))
            {
                return;
            }

            service.ResetCharacter(CurrentProgressionCharacterId);
        }

        private void ApplyCharacterSelection(int profileIndex)
        {
            if (_characterProfiles.Length == 0)
            {
                return;
            }

            _currentProfileIndex = profileIndex;
            var profile = _characterProfiles[_currentProfileIndex];

            for (var profileLoopIndex = 0; profileLoopIndex < _characterProfiles.Length; profileLoopIndex++)
            {
                var characterProfile = _characterProfiles[profileLoopIndex];
                if (characterProfile.SkillTreeRoot != null)
                {
                    characterProfile.SkillTreeRoot.SetActive(profileLoopIndex == _currentProfileIndex);
                }
            }

            if (_skillTreeTitleText != null)
            {
                _skillTreeTitleText.text = profile.SkillTreeTitle;
            }

            if (_portraitImage != null)
            {
                _portraitImage.sprite = profile.PortraitSprite;
                _portraitImage.enabled = profile.PortraitSprite != null;
            }

            if (_panelBackgroundImage != null)
            {
                _panelBackgroundImage.color = profile.PanelBackgroundColor;
            }

            _detailPanel.Clear();
            CollectPresenters();
            BindPresenters();
            CacheCharacterTreesOrWarn();
            RefreshAllPresenters();
        }

        private void BindNavigationButtons()
        {
            if (_arrowLeftButton != null)
            {
                _arrowLeftButton.onClick.RemoveListener(SelectPreviousCharacter);
                _arrowLeftButton.onClick.AddListener(SelectPreviousCharacter);
            }

            if (_arrowRightButton != null)
            {
                _arrowRightButton.onClick.RemoveListener(SelectNextCharacter);
                _arrowRightButton.onClick.AddListener(SelectNextCharacter);
            }

            if (_resetSkillsButton != null)
            {
                _resetSkillsButton.onClick.RemoveListener(ResetCurrentCharacterSkillTree);
                _resetSkillsButton.onClick.AddListener(ResetCurrentCharacterSkillTree);
            }
        }

        private void PlayArrowNavigation(int direction, int targetProfileIndex)
        {
            if (targetProfileIndex == _currentProfileIndex)
            {
                return;
            }

            if (!isActiveAndEnabled)
            {
                ApplyCharacterSelection(targetProfileIndex);
                return;
            }

            if (_arrowNavigationCoroutine != null)
            {
                StopCoroutine(_arrowNavigationCoroutine);
                _arrowNavigationCoroutine = null;
                RestoreArrowSlideSnapshot();
            }

            _arrowNavigationCoroutine = StartCoroutine(AnimateArrowNavigationRoutine(direction, targetProfileIndex));
        }

        private IEnumerator AnimateArrowNavigationRoutine(int direction, int targetProfileIndex)
        {
            var fromRoot = ResolveActiveCharacterRoot();
            var toRoot = ResolveCharacterRoot(targetProfileIndex);

            // Fallback: if roots are missing, just switch instantly.
            if (fromRoot == null || toRoot == null || fromRoot == toRoot)
            {
                ApplyCharacterSelection(targetProfileIndex);
                _arrowNavigationCoroutine = null;
                yield break;
            }

            var slideDistance = GetArrowSlideDistance(fromRoot);
            // direction: -1 = left arrow (content moves left), +1 = right arrow (content moves right)
            var exitOffset = new Vector2(direction * slideDistance, 0f);
            var enterStartOffset = new Vector2(-direction * slideDistance, 0f);

            var fromRect = fromRoot.transform as RectTransform;
            var toRect = toRoot.transform as RectTransform;
            if (fromRect == null || toRect == null)
            {
                ApplyCharacterSelection(targetProfileIndex);
                _arrowNavigationCoroutine = null;
                yield break;
            }

            var fromBase = fromRect.anchoredPosition;
            var toBase = toRect.anchoredPosition;
            _arrowSlideFromRect = fromRect;
            _arrowSlideToRect = toRect;
            _arrowSlideFromBasePos = fromBase;
            _arrowSlideToBasePos = toBase;
            _arrowSlideHasSnapshot = true;

            // Prepare incoming panel: activate it and place it just off-screen on the opposite side.
            // Both panels stay active and slide together so there is no empty gap / scene leak.
            fromRoot.SetActive(true);
            toRoot.SetActive(true);
            fromRect.DOKill();
            toRect.DOKill();
            fromRect.anchoredPosition = fromBase;
            toRect.anchoredPosition = toBase + enterStartOffset;

            var exitTween = fromRect.DOAnchorPos(fromBase + exitOffset, _arrowSlideDuration).SetEase(Ease.OutCubic).SetUpdate(true);
            var enterTween = toRect.DOAnchorPos(toBase, _arrowSlideDuration).SetEase(Ease.OutCubic).SetUpdate(true);

            yield return exitTween.WaitForCompletion();

            if (enterTween.IsActive() && enterTween.IsPlaying())
            {
                yield return enterTween.WaitForCompletion();
            }

            // Finalize state and positions.
            fromRect.DOKill();
            toRect.DOKill();
            fromRect.anchoredPosition = fromBase;
            toRect.anchoredPosition = toBase;
            _currentProfileIndex = targetProfileIndex;
            ApplyCharacterSelection(_currentProfileIndex);

            _arrowSlideHasSnapshot = false;
            _arrowSlideFromRect = null;
            _arrowSlideToRect = null;
            _arrowNavigationCoroutine = null;
        }

        private void RestoreArrowSlideSnapshot()
        {
            if (!_arrowSlideHasSnapshot)
            {
                return;
            }

            if (_arrowSlideFromRect != null)
            {
                _arrowSlideFromRect.DOKill();
                _arrowSlideFromRect.anchoredPosition = _arrowSlideFromBasePos;
            }

            if (_arrowSlideToRect != null)
            {
                _arrowSlideToRect.DOKill();
                _arrowSlideToRect.anchoredPosition = _arrowSlideToBasePos;
            }

            _arrowSlideHasSnapshot = false;
            _arrowSlideFromRect = null;
            _arrowSlideToRect = null;
        }

        private GameObject ResolveActiveCharacterRoot()
        {
            return ResolveCharacterRoot(_currentProfileIndex);
        }

        private GameObject ResolveCharacterRoot(int profileIndex)
        {
            if (profileIndex < 0 || profileIndex >= _characterProfiles.Length)
            {
                return null;
            }

            return _characterProfiles[profileIndex].SkillTreeRoot;
        }

        private float GetArrowSlideDistance(GameObject activeRoot)
        {
            var rect = activeRoot != null ? activeRoot.transform as RectTransform : transform as RectTransform;
            if (rect != null)
            {
                var canvas = rect.GetComponentInParent<Canvas>();
                if (canvas != null && canvas.rootCanvas != null)
                {
                    var canvasRect = canvas.rootCanvas.transform as RectTransform;
                    if (canvasRect != null && canvasRect.rect.width > 0f)
                    {
                        return canvasRect.rect.width;
                    }
                }

                if (rect.rect.width > 0f)
                {
                    return rect.rect.width;
                }
            }

            return Screen.width > 0 ? Screen.width : 1920f;
        }
        private void UnbindNavigationButtons()
        {
            if (_arrowLeftButton != null)
            {
                _arrowLeftButton.onClick.RemoveListener(SelectPreviousCharacter);
            }

            if (_arrowRightButton != null)
            {
                _arrowRightButton.onClick.RemoveListener(SelectNextCharacter);
            }

            if (_resetSkillsButton != null)
            {
                _resetSkillsButton.onClick.RemoveListener(ResetCurrentCharacterSkillTree);
            }
        }

        private void EnsureSharedSkillLevelClickCheatBound()
        {
            SharedSkillLevelClickCheat.EnsureBoundToLevelRoot(FindChildTransform("Level"));
        }

        private void TryAutoBindHierarchyReferences()
        {
            _skillTreeTitleText ??= FindChildComponent<TMP_Text>("SkillTreeTitle");
            _portraitImage ??= FindChildComponent<Image>("Portrait");
            _panelBackgroundImage ??= GetComponent<Image>();
            _levelTextValue ??= FindChildComponent<TMP_Text>("LevelTextValue");
            _arrowLeftButton ??= FindChildComponent<Button>("ArrowLeft");
            _arrowRightButton ??= FindChildComponent<Button>("ArrowRight");
            _resetSkillsButton ??= FindChildComponent<Button>("ResetSkills");

            if (_detailPanel.Title == null)
            {
                _detailPanel.Title = FindChildComponent<TMP_Text>("SkillTitle");
            }
            if (_detailPanel.Body == null)
            {
                _detailPanel.Body = FindChildComponent<TMP_Text>("SkillDescription");
            }
            if (_detailPanel.Icon == null)
            {
                _detailPanel.Icon = FindChildComponent<Image>("SkillIcon")
                                    ?? FindChildComponent<Image>("DetailSkillIcon");
            }

            if (_characterProfiles == null || _characterProfiles.Length < 2)
            {
                return;
            }

            var wulfricProfile = _characterProfiles[0];
            var buckProfile = _characterProfiles[1];

            wulfricProfile.SkillTreeRoot ??= FindChildTransform("SkillTree_Wulfric")?.gameObject
                ?? FindChildTransform("SkillTree")?.gameObject;
            buckProfile.SkillTreeRoot ??= FindChildTransform("SkillTree_Buck")?.gameObject;

            _characterProfiles[0] = wulfricProfile;
            _characterProfiles[1] = buckProfile;

            if (_characterProfiles.Length >= 3)
            {
                var matsudaProfile = _characterProfiles[2];
                matsudaProfile.SkillTreeRoot ??= FindChildTransform("SkillTree_Matsuda")?.gameObject;
                _characterProfiles[2] = matsudaProfile;
            }
        }

        private Transform FindChildTransform(string childName)
        {
            var transforms = GetComponentsInChildren<Transform>(true);
            foreach (var childTransform in transforms)
            {
                if (string.Equals(childTransform.name, childName, System.StringComparison.Ordinal))
                {
                    return childTransform;
                }
            }

            return null;
        }

        private T FindChildComponent<T>(string childName) where T : Component
        {
            var childTransform = FindChildTransform(childName);
            return childTransform != null ? childTransform.GetComponent<T>() : null;
        }

        private PlayerProgressionService EnsureProgressionServiceReady()
        {
            var service = _progressionService != null
                ? _progressionService
                : PlayerProgressionService.Instance;

            if (service == null)
            {
                service = UnityEngine.Object.FindFirstObjectByType<PlayerProgressionService>(FindObjectsInactive.Include);
            }

            if (service == null)
            {
                var serviceRoot = new GameObject(nameof(PlayerProgressionService));
                service = serviceRoot.AddComponent<PlayerProgressionService>();
            }

            service.EnsureSkillTreesCatalogLoaded();
            _progressionService = service;
            return service;
        }

        private void EnsureSubscribed()
        {
            if (_subscribedToService)
            {
                return;
            }

            var service = ResolveService();
            if (service == null)
            {
                return;
            }

            service.OnUnlockedNodesChanged += HandleUnlockedNodesChanged;
            _subscribedToService = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribedToService)
            {
                return;
            }

            var service = ResolveService();
            if (service != null)
            {
                service.OnUnlockedNodesChanged -= HandleUnlockedNodesChanged;
            }

            _subscribedToService = false;
        }

        private void CollectPresenters()
        {
            _presenters.Clear();
            var activeRoot = _characterProfiles.Length > 0
                ? _characterProfiles[_currentProfileIndex].SkillTreeRoot
                : null;

            if (activeRoot != null)
            {
                _presenters.AddRange(activeRoot.GetComponentsInChildren<SkillTreeNodePresenter>(true));
            }
            else
            {
                var found = FindObjectsByType<SkillTreeNodePresenter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                _presenters.AddRange(found);
            }

            if (_presenters.Count == 0)
            {
                Debug.LogWarning(
                    "SkillTreeView: nenhum SkillTreeNodePresenter no root activo. " +
                    "Confirma SkillTreeRoot e SkillTreeNodePresenter nos botões.",
                    this);
            }
        }

        private void BindPresenters()
        {
            foreach (var presenter in _presenters)
            {
                presenter.BindToOwner(this);
            }
        }

        private void CacheCharacterTreesOrWarn()
        {
            var service = ResolveService();
            var characterId = CurrentProgressionCharacterId;
            _characterTrees = service != null && !string.IsNullOrWhiteSpace(characterId)
                ? service.GetCharacterDefinition(characterId)
                : null;

            if (_characterTrees == null)
            {
                var catalogLoaded = service.IsSkillTreesCatalogLoaded;
                Debug.LogError(
                    catalogLoaded
                        ? $"SkillTreeView: personagem '{characterId}' não está em skill_trees.json."
                        : $"SkillTreeView: skill_trees.json não carregou " +
                          $"(verifica Assets/StreamingAssets/Data/skill_trees.json). Personagem pedido: '{characterId}'.",
                    this);
            }
        }

        private void HandleUnlockedNodesChanged(string characterIdWhoseSaveChanged)
        {
            var service = ResolveService();
            if (service != null &&
                !string.IsNullOrEmpty(characterIdWhoseSaveChanged) &&
                !service.IsSharedSkillBudgetCharacter(characterIdWhoseSaveChanged) &&
                !string.Equals(characterIdWhoseSaveChanged, CurrentProgressionCharacterId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            RefreshAllPresenters();
        }

        private PlayerProgressionService ResolveService() =>
            _progressionService != null ? _progressionService : PlayerProgressionService.Instance;

        public void NotifyNodePointerActivated(SkillTreeNodeAsset nodeAsset)
        {
            if (_viewOnly)
            {
                return;
            }

            var service = ResolveService();
            var characterId = CurrentProgressionCharacterId;
            if (service == null || _characterTrees == null || string.IsNullOrWhiteSpace(characterId))
            {
                return;
            }

            if (!service.TryUnlock(characterId, nodeAsset.NodeId, out var failureReason))
            {
                Debug.Log($"SkillTreeView: nó '{nodeAsset.NodeId}' bloqueado — {failureReason}", this);
            }
        }

        public void ShowDetails(SkillTreeNodeAsset nodeAsset, Sprite icon = null)
        {
            var resolvedIcon = icon;

            if (resolvedIcon == null && nodeAsset != null)
            {
                resolvedIcon = nodeAsset.Icon;
            }

            if (resolvedIcon == null && _skillVisualCatalog != null && nodeAsset != null && !string.IsNullOrWhiteSpace(nodeAsset.NodeId))
            {
                if (_skillVisualCatalog.TryGet(nodeAsset.NodeId, out var def) && def.icon != null)
                {
                    resolvedIcon = def.icon;
                }
            }

            _detailPanel.Apply(nodeAsset, resolvedIcon);
        }

        public void RefreshNow() => RefreshAllPresenters();

        private void RefreshAllPresenters()
        {
            var service = ResolveService();
            if (service == null || _characterTrees == null)
            {
                foreach (var presenter in _presenters)
                {
                    presenter.ApplyVisualState(SkillTreeNodeVisualState.Locked, _lockedTint);
                }

                return;
            }

            var characterId = CurrentProgressionCharacterId;
            var unlocked = service.GetUnlockedNodesForCharacter(characterId);
            var sharedSkillLevel = service.GetSharedSkillLevel();
            var characterPointsSpent = service.GetPointsSpent(characterId);
            var budgetLabel = $"{sharedSkillLevel} / {service.MaxSkillPoints}";

            if (_levelTextValue != null)
            {
                _levelTextValue.text = budgetLabel;
            }

            if (_pointsLabel != null)
            {
                _pointsLabel.text = budgetLabel;
            }

            foreach (var presenter in _presenters)
            {
                var asset = presenter.NodeAsset;
                if (asset == null)
                {
                    if (_logVisualStateDecisions)
                    {
                        Debug.LogWarning(
                            $"SkillTreeView: presenter em '{presenter.name}' sem SkillTreeNodeAsset atribuído.",
                            presenter);
                    }

                    presenter.ApplyVisualState(SkillTreeNodeVisualState.Locked, _lockedTint);
                    continue;
                }

                var state = ComputeVisualState(asset, service, unlocked, sharedSkillLevel, characterPointsSpent);
                presenter.ApplyVisualState(state, GetTintFor(state, asset));
            }
        }

        private Color GetUnlockedTintFor(SkillTreeNodeAsset asset)
        {
            var id = asset != null ? asset.NodeId : null;
            if (string.IsNullOrEmpty(id)) return _unlockedTint;
            if (id.Contains("_tree1_")) return _unlockedTintTree1;
            if (id.Contains("_tree2_")) return _unlockedTintTree2;
            if (id.Contains("_tree3_")) return _unlockedTintTree3;
            return _unlockedTint;
        }

        private Color GetTintFor(SkillTreeNodeVisualState state, SkillTreeNodeAsset asset) => state switch
        {
            SkillTreeNodeVisualState.Unlocked => GetUnlockedTintFor(asset),
            SkillTreeNodeVisualState.AvailableToUnlock => _availableTint,
            _ => _lockedTint,
        };

        private SkillTreeNodeVisualState ComputeVisualState(
            SkillTreeNodeAsset asset,
            PlayerProgressionService service,
            IReadOnlyDictionary<string, bool> unlocked,
            int sharedSkillLevel,
            int currentCharacterPointsSpent)
        {
            if (_characterTrees == null)
            {
                return SkillTreeNodeVisualState.Locked;
            }

            if (string.IsNullOrWhiteSpace(asset.NodeId))
            {
                if (_logVisualStateDecisions)
                {
                    Debug.LogWarning(
                        $"SkillTreeView: SO '{asset.name}' tem _nodeId vazio.",
                        asset);
                }

                return SkillTreeNodeVisualState.Locked;
            }

            if (!SkillTreeLookup.TryFindNode(_characterTrees, asset.NodeId, out var elementType, out var nodeDef))
            {
                if (_logVisualStateDecisions)
                {
                    Debug.LogWarning(
                        $"SkillTreeView: nodeId '{asset.NodeId}' não está na árvore de '{CurrentProgressionCharacterId}'.",
                        asset);
                }

                return SkillTreeNodeVisualState.Locked;
            }

            if (unlocked.TryGetValue(asset.NodeId, out var isOn) && isOn)
            {
                return SkillTreeNodeVisualState.Unlocked;
            }

            if (currentCharacterPointsSpent + nodeDef.Cost > sharedSkillLevel)
            {
                if (_logVisualStateDecisions)
                {
                    Debug.Log(
                        $"SkillTreeView: '{asset.NodeId}' inactivo — {CurrentProgressionCharacterId} sem pontos " +
                        $"(gasto {currentCharacterPointsSpent}, level partilhado {sharedSkillLevel}/{service.MaxSkillPoints}).",
                        asset);
                }

                return SkillTreeNodeVisualState.Locked;
            }

            var canUnlock = SkillTreeRules.CanUnlockNode(
                _characterTrees,
                elementType.ToString(),
                asset.NodeId,
                unlocked);

            if (!canUnlock && _logVisualStateDecisions)
            {
                Debug.Log(
                    $"SkillTreeView: '{asset.NodeId}' inactivo — requisitos da árvore não cumpridos " +
                    $"(elemento {elementType}, requires=[{string.Join(",", nodeDef.Requires)}]).",
                    asset);
            }

            return canUnlock
                ? SkillTreeNodeVisualState.AvailableToUnlock
                : SkillTreeNodeVisualState.Locked;
        }
    }
}