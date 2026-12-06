using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Erumperem.Input
{
    public class ActivateObjectByInput : MonoBehaviour
    {
        public enum PanelAnimationMode
        {
            Animator,
            DOTween,
            AnimatorAndDOTween
        }

        public enum DotweenAnimationStyle
        {
            None,
            Slide,
            Scale,
            Rotate,
            SlideAndScale,
            SlideAndRotate,
            ScaleAndRotate,
            SlideScaleAndRotate,
            Fade
        }

        public enum PanelSlideDirection
        {
            Left,
            Right,
            Up,
            Down
        }

        public enum PanelRotationDirection
        {
            Clockwise,
            CounterClockwise
        }

        [System.Serializable]
        public sealed class DotweenAnimationSettings
        {
            [Tooltip("Combinação de movimentos executados pelo DOTween.")]
            public DotweenAnimationStyle style = DotweenAnimationStyle.Slide;

            [Min(0f)]
            public float duration = 0.25f;

            [Tooltip("Atraso em segundos antes de iniciar esta animação. Use para encadear grupos.")]
            [Min(0f)]
            public float delay;

            public Ease ease = Ease.OutCubic;

            [Header("Slide")]
            [Tooltip("Direção do movimento durante esta transição. Na abertura, o painel vem do lado oposto e termina nesta direção; no fechamento, ele sai nesta direção.")]
            public PanelSlideDirection slideDirection = PanelSlideDirection.Right;

            [Min(0f)]
            public float slideDistance = 500f;

            [Header("Scale")]
            [Tooltip("Multiplicador da escala base usado no início da abertura e no fim do fechamento.")]
            public Vector3 scaleMultiplier = new(0.8f, 0.8f, 1f);

            [Header("Rotate")]
            [Tooltip("Graus de rotação usados no início da abertura e no fim do fechamento.")]
            public float rotationDegrees = 15f;

            public PanelRotationDirection rotationDirection = PanelRotationDirection.Clockwise;

            [Header("Alpha opcional")]
            [Tooltip("Quando habilitado, usa o CanvasGroup configurado para animar o alpha junto com os outros movimentos.")]
            public bool animateAlpha;

            [Range(0f, 1f)]
            public float hiddenAlpha;

            public DotweenAnimationSettings Clone()
            {
                return new DotweenAnimationSettings
                {
                    style = style,
                    duration = duration,
                    delay = delay,
                    ease = ease,
                    slideDirection = slideDirection,
                    slideDistance = slideDistance,
                    scaleMultiplier = scaleMultiplier,
                    rotationDegrees = rotationDegrees,
                    rotationDirection = rotationDirection,
                    animateAlpha = animateAlpha,
                    hiddenAlpha = hiddenAlpha
                };
            }
        }

        [System.Serializable]
        public sealed class DotweenAnimationGroup
        {
            [Tooltip("Nome apenas para organização no inspetor.")]
            public string name = "Grupo";

            [Tooltip("Desmarque para desativar este grupo sem remover a configuração.")]
            public bool enabled = true;

            [Tooltip("Objeto animado por este grupo. Se vazio, usa o alvo padrão do painel.")]
            public RectTransform target;

            [Tooltip("Quando habilitado, anima cada filho direto do alvo em sequência, em vez de animar o alvo inteiro.")]
            public bool staggerChildren;

            [Tooltip("Intervalo entre a animação de cada filho.")]
            [Min(0f)]
            public float staggerDelay = 0.05f;

            [Tooltip("Filhos diretos do alvo que não entram na sequência (ex.: um filho que tem um grupo próprio).")]
            public List<RectTransform> excludedChildren = new();

            [Tooltip("Quando habilitado, a saída reutiliza a entrada com a direção do slide invertida.")]
            public bool mirrorCloseFromOpen;

            public DotweenAnimationSettings openTween = new();

            public DotweenAnimationSettings closeTween = new();
        }

        [System.Serializable]
        public class PanelBinding
        {
            [Header("Input")]
            public Key activationKey = Key.E;

            [Tooltip("Desative para registrar o painel somente nas rotas estáticas, sem criar uma ação de teclado.")]
            public bool listenForInput = true;

            [Header("Panel")]
            public GameObject panelObject;

            [Tooltip("Quando habilitado, abrir este painel fecha todos os outros painéis vinculados. Painéis extras explícitos continuam sendo fechados quando desabilitado.")]
            public bool closeOtherPanelsOnOpen = true;

            [Tooltip("Animator principal do painel. Mantido para compatibilidade com as configurações existentes.")]
            public Animator animator;

            [Header("Animators adicionais")]
            [Tooltip("Animators adicionais, como um Animator de máscara. Todos recebem os mesmos triggers do Animator principal.")]
            public List<Animator> additionalAnimators = new();

            [Header("Animation mode")]
            [Tooltip("Animator mantém o comportamento original. DOTween usa as configurações abaixo. AnimatorAndDOTween executa os dois em paralelo.")]
            public PanelAnimationMode animationMode = PanelAnimationMode.Animator;

            [Header("Animator")]
            public string openTrigger = "Open";
            public string closeTrigger = "Close";

            [Header("DOTween target")]
            [Tooltip("RectTransform usado como alvo padrão. Se vazio, usa o RectTransform do próprio painel.")]
            public RectTransform tweenTarget;

            [Tooltip("CanvasGroup padrão usado pelas animações de alpha. Se vazio, tenta encontrar no painel.")]
            public CanvasGroup canvasGroup;

            [Tooltip("Quando desmarcado (padrão), a animação usa tempo não escalado e continua funcionando com o jogo pausado (Time.timeScale = 0).")]
            public bool useScaledTime;

            [Tooltip("Configuração aplicada ao abrir quando nenhum grupo estiver configurado.")]
            public DotweenAnimationSettings openTween = new();

            [Tooltip("Configuração aplicada ao fechar quando nenhum grupo estiver configurado.")]
            public DotweenAnimationSettings closeTween = new()
            {
                slideDirection = PanelSlideDirection.Left
            };

            [Header("DOTween groups")]
            [Tooltip("Quando houver pelo menos um grupo, ele substitui a configuração única acima. Use grupos para compor animações diferentes, como fundo com fade e conteúdo com slide/escala.")]
            public List<DotweenAnimationGroup> animationGroups = new();

            [Header("Extra")]
            [Tooltip("Painéis que serão fechados quando este abrir")]
            public List<GameObject> panelsToDisable = new();

            [System.NonSerialized]
            private RectTransform _resolvedTweenTarget;

            [System.NonSerialized]
            private bool _animationDefaultsCached;

            [System.NonSerialized]
            private Vector2 _baseAnchoredPosition;

            [System.NonSerialized]
            private Vector3 _baseLocalScale;

            [System.NonSerialized]
            private Vector3 _baseLocalEulerAngles;

            [System.NonSerialized]
            private float _baseAlpha = 1f;

            [System.NonSerialized]
            private AnimatedTargetState _legacyTargetState;

            [System.NonSerialized]
            private Dictionary<RectTransform, AnimatedTargetState> _targetStates = new();

            [System.NonSerialized]
            private List<Sequence> _activeTweens = new();

            [System.NonSerialized]
            private List<LayoutGroup> _suspendedLayoutGroups = new();

            [System.NonSerialized]
            private int _pendingLayoutRestoreCount;

            [System.NonSerialized]
            private int _animationVersion;

            [System.NonSerialized]
            private bool _isClosing;

            [System.NonSerialized]
            private bool _trackedPanelStateInitialized;

            [System.NonSerialized]
            private bool _trackedPanelActive;

            [System.NonSerialized]
            private bool _openedThroughController;

            public RectTransform ResolvedTweenTarget => _resolvedTweenTarget;
            public bool HasCachedAnimationDefaults => _animationDefaultsCached;
            public Vector2 BaseAnchoredPosition => _baseAnchoredPosition;
            public Vector3 BaseLocalScale => _baseLocalScale;
            public Vector3 BaseLocalEulerAngles => _baseLocalEulerAngles;
            public float BaseAlpha => _baseAlpha;
            public int AnimationVersion => _animationVersion;
            public bool IsClosing => _isClosing;
            public bool WasOpenedThroughController => _openedThroughController;
            public bool TrackedPanelActive => _trackedPanelActive;

            public bool HasAnimationGroups =>
                animationGroups != null && animationGroups.Count > 0;

            /// <summary>
            /// Initializes the active-state snapshot once without treating an initially active panel as controller-opened.
            /// </summary>
            public void InitializeTrackedState()
            {
                if (_trackedPanelStateInitialized)
                {
                    return;
                }

                _trackedPanelActive = panelObject != null && panelObject.activeSelf;
                _openedThroughController = false;
                _trackedPanelStateInitialized = true;
            }

            /// <summary>
            /// Marks the panel as opened through this controller.
            /// </summary>
            public void MarkOpenedThroughController()
            {
                InitializeTrackedState();
                _trackedPanelActive = true;
                _openedThroughController = true;
            }

            /// <summary>
            /// Marks the panel as closed through this controller, including while its close animation is running.
            /// </summary>
            public void MarkClosedThroughController()
            {
                InitializeTrackedState();
                _trackedPanelActive = false;
                _openedThroughController = false;
            }

            private bool RequestsAlphaAnimation()
            {
                if (IncludesAlpha(openTween) || IncludesAlpha(closeTween))
                {
                    return true;
                }

                if (animationGroups == null)
                {
                    return false;
                }

                foreach (DotweenAnimationGroup group in animationGroups)
                {
                    if (group != null && group.enabled
                        && (IncludesAlpha(group.openTween) || IncludesAlpha(group.closeTween)))
                    {
                        return true;
                    }
                }

                return false;
            }

            /// <summary>
            /// Captura a posição visível do painel para servir como estado final da abertura.
            /// </summary>
            public void CacheAnimationDefaults()
            {
                openTween ??= new DotweenAnimationSettings();
                closeTween ??= new DotweenAnimationSettings
                {
                    slideDirection = PanelSlideDirection.Left
                };
                animationGroups ??= new List<DotweenAnimationGroup>();

                if (panelObject == null)
                {
                    return;
                }

                if (UsesDotween(this) && RequestsAlphaAnimation())
                {
                    CanvasGroup rootCanvasGroup = panelObject.GetComponent<CanvasGroup>();
                    if (rootCanvasGroup == null)
                    {
                        rootCanvasGroup = panelObject.AddComponent<CanvasGroup>();
                    }

                    if (canvasGroup == null)
                    {
                        canvasGroup = rootCanvasGroup;
                    }
                }

                RectTransform resolvedTweenTarget = tweenTarget != null
                    ? tweenTarget
                    : panelObject.GetComponent<RectTransform>();

                if (_animationDefaultsCached && _resolvedTweenTarget == resolvedTweenTarget)
                {
                    return;
                }

                _resolvedTweenTarget = resolvedTweenTarget;

                if (_resolvedTweenTarget != null)
                {
                    _baseAnchoredPosition = _resolvedTweenTarget.anchoredPosition;
                    _baseLocalScale = _resolvedTweenTarget.localScale;
                    _baseLocalEulerAngles = _resolvedTweenTarget.localEulerAngles;
                }

                if (canvasGroup == null)
                {
                    canvasGroup = panelObject.GetComponent<CanvasGroup>();
                }

                if (canvasGroup != null)
                {
                    _baseAlpha = canvasGroup.alpha;
                }

                _legacyTargetState = CreateTargetState(_resolvedTweenTarget, canvasGroup);
                _animationDefaultsCached = true;
            }

            /// <summary>
            /// Cancela as animações atuais e cria um identificador para a nova transição.
            /// </summary>
            public int StartNewAnimation()
            {
                _animationVersion++;
                KillActiveTweens();
                _pendingLayoutRestoreCount = 0;
                RestoreSuspendedLayoutGroups();
                _isClosing = false;
                return _animationVersion;
            }

            public void MarkClosing()
            {
                _isClosing = true;
            }

            public void ClearClosing()
            {
                _isClosing = false;
            }

            /// <summary>
            /// Guarda a sequência DOTween ativa para que uma nova transição possa cancelá-la.
            /// </summary>
            public void AddActiveTween(Sequence tween)
            {
                if (tween == null)
                {
                    return;
                }

                _activeTweens ??= new List<Sequence>();
                _activeTweens.Add(tween);
            }

            public void KillActiveTweens()
            {
                if (_activeTweens == null)
                {
                    return;
                }

                for (int i = 0; i < _activeTweens.Count; i++)
                {
                    _activeTweens[i]?.Kill(false);
                }

                _activeTweens.Clear();
            }

            internal bool HasSuspendedLayoutGroups =>
                _suspendedLayoutGroups != null && _suspendedLayoutGroups.Count > 0;

            /// <summary>
            /// Desativa temporariamente o LayoutGroup que posiciona o alvo. Sem isso,
            /// o layout pode reescrever a posição durante o tween e os filhos terminam
            /// fora do lugar. O grupo é reativado e reconstruído ao final da animação.
            /// </summary>
            internal void SuspendLayoutGroupForTarget(RectTransform target)
            {
                if (target == null || target.parent == null)
                {
                    return;
                }

                LayoutGroup layoutGroup = target.parent.GetComponent<LayoutGroup>();
                if (layoutGroup == null || !layoutGroup.isActiveAndEnabled)
                {
                    return;
                }

                _suspendedLayoutGroups ??= new List<LayoutGroup>();
                if (!_suspendedLayoutGroups.Contains(layoutGroup))
                {
                    _suspendedLayoutGroups.Add(layoutGroup);
                }

                layoutGroup.enabled = false;
            }

            internal void BeginLayoutRestore(int sequenceCount)
            {
                _pendingLayoutRestoreCount = Mathf.Max(1, sequenceCount);
            }

            internal void CompleteLayoutRestoreStep()
            {
                if (_pendingLayoutRestoreCount > 0)
                {
                    _pendingLayoutRestoreCount--;
                }

                if (_pendingLayoutRestoreCount <= 0)
                {
                    RestoreSuspendedLayoutGroups();
                }
            }

            internal void RestoreSuspendedLayoutGroups()
            {
                if (_suspendedLayoutGroups == null || _suspendedLayoutGroups.Count == 0)
                {
                    return;
                }

                for (int i = 0; i < _suspendedLayoutGroups.Count; i++)
                {
                    LayoutGroup layoutGroup = _suspendedLayoutGroups[i];
                    if (layoutGroup != null)
                    {
                        layoutGroup.enabled = true;
                    }
                }

                _suspendedLayoutGroups.Clear();
                ForceLayoutRebuild(panelObject);
            }

            internal AnimatedTargetState GetLegacyTargetState()
            {
                if (_resolvedTweenTarget == null)
                {
                    return null;
                }

                if (_legacyTargetState == null || _legacyTargetState.target != _resolvedTweenTarget)
                {
                    _legacyTargetState = CreateTargetState(_resolvedTweenTarget, canvasGroup);
                }

                return _legacyTargetState;
            }

            /// <summary>
            /// Atualiza apenas a posição base de um alvo controlado por LayoutGroup.
            /// O layout recalcula essa posição a cada abertura; escala, rotação e alpha
            /// continuam vindo do cache para não capturar estados escondidos.
            /// </summary>
            internal void RefreshLayoutAnchoredPosition(RectTransform target)
            {
                if (target == null)
                {
                    return;
                }

                if (target == _resolvedTweenTarget)
                {
                    if (_legacyTargetState != null && _legacyTargetState.target == target)
                    {
                        _legacyTargetState.baseAnchoredPosition = target.anchoredPosition;
                    }

                    return;
                }

                if (_targetStates != null
                    && _targetStates.TryGetValue(target, out AnimatedTargetState state)
                    && state != null
                    && state.target == target)
                {
                    state.baseAnchoredPosition = target.anchoredPosition;
                }
            }

            internal AnimatedTargetState GetOrCacheTargetState(RectTransform target)
            {
                if (target == null)
                {
                    return null;
                }

                if (target == _resolvedTweenTarget)
                {
                    return GetLegacyTargetState();
                }

                _targetStates ??= new Dictionary<RectTransform, AnimatedTargetState>();

                if (_targetStates.TryGetValue(target, out AnimatedTargetState state)
                    && state != null
                    && state.target == target)
                {
                    return state;
                }

                PruneDestroyedTargetStates();
                state = CreateTargetState(target, null);
                _targetStates[target] = state;
                return state;
            }

            // Filhos recriados em runtime (ex.: slots do inventário) deixam entradas órfãs no cache.
            private void PruneDestroyedTargetStates()
            {
                if (_targetStates.Count < 64)
                {
                    return;
                }

                var destroyedTargets = new List<RectTransform>();
                foreach (RectTransform cachedTarget in _targetStates.Keys)
                {
                    if (cachedTarget == null)
                    {
                        destroyedTargets.Add(cachedTarget);
                    }
                }

                foreach (RectTransform destroyedTarget in destroyedTargets)
                {
                    _targetStates.Remove(destroyedTarget);
                }
            }

            private AnimatedTargetState CreateTargetState(
                RectTransform target,
                CanvasGroup preferredCanvasGroup)
            {
                if (target == null)
                {
                    return null;
                }

                CanvasGroup resolvedCanvasGroup = preferredCanvasGroup != null
                    ? preferredCanvasGroup
                    : target.GetComponent<CanvasGroup>();

                if (resolvedCanvasGroup == null
                    && target == _resolvedTweenTarget
                    && canvasGroup != null)
                {
                    resolvedCanvasGroup = canvasGroup;
                }

                return new AnimatedTargetState
                {
                    target = target,
                    canvasGroup = resolvedCanvasGroup,
                    baseAnchoredPosition = target.anchoredPosition,
                    baseLocalScale = target.localScale,
                    baseLocalEulerAngles = target.localEulerAngles,
                    baseAlpha = resolvedCanvasGroup != null ? resolvedCanvasGroup.alpha : 1f
                };
            }
        }

        internal sealed class AnimatedTargetState
        {
            public RectTransform target;
            public CanvasGroup canvasGroup;
            public Vector2 baseAnchoredPosition;
            public Vector3 baseLocalScale;
            public Vector3 baseLocalEulerAngles;
            public float baseAlpha = 1f;

            public CanvasGroup EnsureCanvasGroup()
            {
                if (canvasGroup == null && target != null)
                {
                    canvasGroup = target.GetComponent<CanvasGroup>();

                    if (canvasGroup == null)
                    {
                        canvasGroup = target.gameObject.AddComponent<CanvasGroup>();
                        canvasGroup.alpha = 1f;
                    }
                }

                return canvasGroup;
            }
        }

        private readonly struct PlannedTween
        {
            public readonly AnimatedTargetState State;
            public readonly DotweenAnimationSettings Settings;
            public readonly float Delay;

            public PlannedTween(
                AnimatedTargetState state,
                DotweenAnimationSettings settings,
                float delay)
            {
                State = state;
                Settings = settings;
                Delay = delay;
            }
        }

        [Header("Panels")]
        [SerializeField]
        private List<PanelBinding> _panelBindings = new();

        [Header("Animator")]
        [Tooltip("Tempo usado para esperar a animação de fechamento do Animator antes de desativar o painel.")]
        [SerializeField]
        private float _closeAnimationDuration = 0.25f;

        private const float AutomaticPanelOpenDuration = 0.45f;
        private const float AutomaticPanelCloseDuration = 0.3f;
        private const float AutomaticPanelSlideDistance = 400f;

        private static readonly HashSet<string> AutomaticallyAnimatedPanelNames = new()
        {
            "ScavengerPanel",
            "NpcPanel",
            "MarketPanel",
            "SafePanel",
            "NewInventoryPanel",
            "ItemUsePanel",
            "CharactersPanel",
            // CharacterSelectionPanel fica de fora: o próprio CharacterSelectionCanvas anima o painel.
            "SkillTreeNonInteractPanel",
            "SkillTreeNonInteractPanel Variant"
        };

        private readonly List<InputAction> _inputActions = new();
        private static readonly List<ActivateObjectByInput> Instances = new();

        /// <summary>
        /// Attempts to close a registered panel using its configured animation route.
        /// </summary>
        public static bool TryClosePanel(GameObject panel)
        {
            if (panel == null)
            {
                return false;
            }

            for (int i = Instances.Count - 1; i >= 0; i--)
            {
                var instance = Instances[i];
                if (instance == null)
                {
                    Instances.RemoveAt(i);
                    continue;
                }

                if (instance.TryClosePanelInternal(panel))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Attempts to open a registered panel using its configured animation route.
        /// </summary>
        public static bool TryOpenPanel(GameObject panel)
        {
            if (panel == null)
            {
                return false;
            }

            for (int i = Instances.Count - 1; i >= 0; i--)
            {
                var instance = Instances[i];
                if (instance == null)
                {
                    Instances.RemoveAt(i);
                    continue;
                }

                if (instance.TryOpenPanelInternal(panel))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool TryGetPanelTransitionDuration(GameObject panel, bool opening, out float duration)
        {
            duration = 0f;
            if (panel == null)
            {
                return false;
            }

            for (int i = Instances.Count - 1; i >= 0; i--)
            {
                var instance = Instances[i];
                if (instance == null)
                {
                    Instances.RemoveAt(i);
                    continue;
                }

                if (instance.TryGetPanelTransitionDurationInternal(panel, opening, out duration))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool IsPanelClosing(GameObject panel)
        {
            if (panel == null)
            {
                return false;
            }

            for (int i = Instances.Count - 1; i >= 0; i--)
            {
                var instance = Instances[i];
                if (instance == null)
                {
                    Instances.RemoveAt(i);
                    continue;
                }

                if (instance.TryGetPanelClosingInternal(panel, out bool isClosing))
                {
                    return isClosing;
                }
            }

            return false;
        }

        private bool _automaticPanelsConfigured;

        private void ConfigureAutomaticallyAnimatedPanels()
        {
            if (_panelBindings == null || _panelBindings.Count == 0)
            {
                return;
            }

            var scene = gameObject.scene;
            if (!scene.IsValid() || !scene.isLoaded || _automaticPanelsConfigured)
            {
                return;
            }

            _automaticPanelsConfigured = true;
            RegisterConfiguredPanels(scene);

            if (scene.name != "Overworld" && scene.name != "CombatScene")
            {
                return;
            }

            var discoveredPanels = new HashSet<GameObject>();
            foreach (GameObject sceneRoot in scene.GetRootGameObjects())
            {
                foreach (Transform candidate in sceneRoot.GetComponentsInChildren<Transform>(true))
                {
                    if (AutomaticallyAnimatedPanelNames.Contains(candidate.name))
                    {
                        discoveredPanels.Add(candidate.gameObject);
                    }
                }
            }

            int addedCount = 0;
            foreach (GameObject panel in discoveredPanels)
            {
                if (panel.TryGetComponent(out PanelAnimationConfig _))
                {
                    // Painéis com PanelAnimationConfig já foram registrados acima.
                    continue;
                }

                // Um painel só pode ter um binding entre todas as instâncias da cena (ex.: Canvas e SaveCanvas).
                // Com dois, um fecha deslizando a raiz e o outro reabre sem restaurá-la, deixando o painel fora da tela.
                PanelBinding existingBinding = FindBindingInAnyInstance(panel);
                if (existingBinding != null)
                {
                    ConfigureExistingAutomaticPanel(existingBinding);
                    continue;
                }

                PanelBinding binding = CreateAutomaticPanelBinding(panel);
                _panelBindings.Add(binding);
                AutomaticBindings.Add(binding);
                addedCount++;
            }

            foreach (GameObject panel in discoveredPanels)
            {
                AttachActivationWatcher(panel);
            }

            MirrorPanelAnimation(scene, SkillTreeSourcePanelName, SkillTreeMirroredPanelName);

            if (addedCount > 0)
            {
                Debug.Log($"{nameof(ActivateObjectByInput)} registered {addedCount} additional animated panel(s) in scene '{scene.name}'.", this);
            }
        }

        // Bindings criados em runtime (lista de nomes ou PanelAnimationConfig). Bindings serializados
        // no Inspector não entram aqui e têm prioridade sobre um PanelAnimationConfig.
        private static readonly HashSet<PanelBinding> AutomaticBindings = new();

        /// <summary>
        /// Registra todo painel da cena que tenha um <see cref="PanelAnimationConfig"/>, inclusive inativos.
        /// </summary>
        private void RegisterConfiguredPanels(UnityEngine.SceneManagement.Scene scene)
        {
            foreach (GameObject sceneRoot in scene.GetRootGameObjects())
            {
                foreach (PanelAnimationConfig config in sceneRoot.GetComponentsInChildren<PanelAnimationConfig>(true))
                {
                    GameObject panel = config.gameObject;
                    PanelBinding binding = FindBindingInAnyInstance(panel);

                    if (binding != null && !AutomaticBindings.Contains(binding))
                    {
                        Debug.LogWarning(
                            $"'{panel.name}' tem {nameof(PanelAnimationConfig)}, mas também está configurado em um {nameof(ActivateObjectByInput)}. A configuração do {nameof(ActivateObjectByInput)} tem prioridade.",
                            config);
                        continue;
                    }

                    if (binding == null)
                    {
                        binding = new PanelBinding
                        {
                            activationKey = Key.None,
                            listenForInput = false,
                            panelObject = panel
                        };
                        _panelBindings.Add(binding);
                        AutomaticBindings.Add(binding);
                    }

                    ApplyConfig(binding, config);
                    AttachActivationWatcher(panel);
                }
            }
        }

        private static PanelBinding FindBindingInAnyInstance(GameObject panel)
        {
            foreach (ActivateObjectByInput instance in Instances)
            {
                PanelBinding binding = instance != null ? instance.FindBinding(panel) : null;
                if (binding != null)
                {
                    return binding;
                }
            }

            return null;
        }

        private static void ApplyConfig(PanelBinding binding, PanelAnimationConfig config)
        {
            binding.closeOtherPanelsOnOpen = config.closeOtherPanelsOnOpen;
            binding.panelsToDisable = config.panelsToDisable ?? new List<GameObject>();
            binding.animationMode = PanelAnimationMode.DOTween;
            binding.animator = null;
            binding.additionalAnimators = new List<Animator>();
            binding.tweenTarget = config.tweenTarget;
            binding.canvasGroup = config.canvasGroup;
            binding.useScaledTime = config.useScaledTime;

            // Mesmas instâncias do componente: ajustes no Inspector durante o Play valem na próxima abertura.
            config.openTween ??= new DotweenAnimationSettings();
            config.closeTween ??= new DotweenAnimationSettings();
            config.animationGroups ??= new List<DotweenAnimationGroup>();
            binding.openTween = config.openTween;
            binding.closeTween = config.closeTween;
            binding.animationGroups = config.animationGroups;
        }

        // SkillTreePanel (opened by the Scavenger) is the same prefab as SkillTreeNonInteractPanel (opened with T),
        // so it reuses the T panel's Inspector animation with targets remapped onto its own hierarchy.
        private const string SkillTreeSourcePanelName = "SkillTreeNonInteractPanel";
        private const string SkillTreeMirroredPanelName = "SkillTreePanel";

        private void MirrorPanelAnimation(UnityEngine.SceneManagement.Scene scene, string sourceName, string targetName)
        {
            PanelBinding source = null;
            foreach (PanelBinding binding in _panelBindings)
            {
                if (binding != null && binding.panelObject != null && binding.panelObject.name == sourceName)
                {
                    source = binding;
                    break;
                }
            }

            if (source == null)
            {
                return;
            }

            GameObject targetPanel = null;
            foreach (GameObject sceneRoot in scene.GetRootGameObjects())
            {
                foreach (Transform candidate in sceneRoot.GetComponentsInChildren<Transform>(true))
                {
                    if (candidate.name == targetName)
                    {
                        targetPanel = candidate.gameObject;
                        break;
                    }
                }

                if (targetPanel != null)
                {
                    break;
                }
            }

            if (targetPanel == null)
            {
                return;
            }

            Transform sourceRoot = source.panelObject.transform;
            Transform targetRoot = targetPanel.transform;

            PanelBinding mirrored = FindBinding(targetPanel);
            if (mirrored == null)
            {
                mirrored = new PanelBinding
                {
                    activationKey = Key.None,
                    listenForInput = false,
                    panelObject = targetPanel
                };
                _panelBindings.Add(mirrored);
            }

            mirrored.closeOtherPanelsOnOpen = source.closeOtherPanelsOnOpen;
            mirrored.animationMode = source.animationMode;
            mirrored.animator = RemapComponent(source.animator, sourceRoot, targetRoot);
            mirrored.additionalAnimators = new List<Animator>();
            if (source.additionalAnimators != null)
            {
                foreach (Animator additionalAnimator in source.additionalAnimators)
                {
                    mirrored.additionalAnimators.Add(RemapComponent(additionalAnimator, sourceRoot, targetRoot));
                }
            }

            mirrored.openTrigger = source.openTrigger;
            mirrored.closeTrigger = source.closeTrigger;
            mirrored.tweenTarget = RemapComponent(source.tweenTarget, sourceRoot, targetRoot);
            mirrored.canvasGroup = RemapComponent(source.canvasGroup, sourceRoot, targetRoot);
            mirrored.useScaledTime = source.useScaledTime;
            mirrored.openTween = source.openTween?.Clone() ?? new DotweenAnimationSettings();
            mirrored.closeTween = source.closeTween?.Clone() ?? new DotweenAnimationSettings();
            mirrored.animationGroups = new List<DotweenAnimationGroup>();
            if (source.animationGroups != null)
            {
                foreach (DotweenAnimationGroup group in source.animationGroups)
                {
                    if (group == null)
                    {
                        continue;
                    }

                    mirrored.animationGroups.Add(new DotweenAnimationGroup
                    {
                        name = group.name,
                        enabled = group.enabled,
                        target = RemapComponent(group.target, sourceRoot, targetRoot),
                        staggerChildren = group.staggerChildren,
                        staggerDelay = group.staggerDelay,
                        excludedChildren = RemapComponents(group.excludedChildren, sourceRoot, targetRoot),
                        mirrorCloseFromOpen = group.mirrorCloseFromOpen,
                        openTween = group.openTween?.Clone() ?? new DotweenAnimationSettings(),
                        closeTween = group.closeTween?.Clone() ?? new DotweenAnimationSettings()
                    });
                }
            }

            mirrored.panelsToDisable = new List<GameObject>();
            if (source.panelsToDisable != null)
            {
                foreach (GameObject panelToDisable in source.panelsToDisable)
                {
                    if (panelToDisable != targetPanel)
                    {
                        mirrored.panelsToDisable.Add(panelToDisable);
                    }
                }
            }

            AttachActivationWatcher(targetPanel);
        }

        /// <summary>
        /// Finds the component at the same hierarchy position (sibling indices) under another instance of the same prefab.
        /// Components outside the source hierarchy are returned unchanged.
        /// </summary>
        private static T RemapComponent<T>(T component, Transform sourceRoot, Transform targetRoot)
            where T : Component
        {
            if (component == null)
            {
                return null;
            }

            var siblingPath = new List<int>();
            Transform current = component.transform;
            while (current != null && current != sourceRoot)
            {
                siblingPath.Add(current.GetSiblingIndex());
                current = current.parent;
            }

            if (current == null)
            {
                return component;
            }

            Transform mapped = targetRoot;
            for (int i = siblingPath.Count - 1; i >= 0; i--)
            {
                int index = siblingPath[i];
                if (index >= mapped.childCount)
                {
                    return null;
                }

                mapped = mapped.GetChild(index);
            }

            return mapped.GetComponent<T>();
        }

        private static List<RectTransform> RemapComponents(
            List<RectTransform> components,
            Transform sourceRoot,
            Transform targetRoot)
        {
            var remapped = new List<RectTransform>();
            if (components == null)
            {
                return remapped;
            }

            foreach (RectTransform component in components)
            {
                remapped.Add(RemapComponent(component, sourceRoot, targetRoot));
            }

            return remapped;
        }

        private static void AttachActivationWatcher(GameObject panel)
        {
            if (!panel.TryGetComponent(out PanelActivationWatcher watcher))
            {
                watcher = panel.AddComponent<PanelActivationWatcher>();
            }

            watcher.Arm();
        }

        private static bool _isOpeningThroughController;

        /// <summary>
        /// Plays the open animation for a registered panel activated directly with SetActive(true).
        /// </summary>
        internal static void NotifyPanelEnabledExternally(GameObject panel)
        {
            if (_isOpeningThroughController || panel == null)
            {
                return;
            }

            TryOpenPanel(panel);
        }

        /// <summary>
        /// Resets tracking for a registered panel deactivated directly with SetActive(false).
        /// </summary>
        internal static void NotifyPanelDisabledExternally(GameObject panel)
        {
            if (panel == null)
            {
                return;
            }

            foreach (ActivateObjectByInput instance in Instances)
            {
                PanelBinding binding = instance != null ? instance.FindBinding(panel) : null;
                if (binding != null)
                {
                    if (!binding.IsClosing)
                    {
                        binding.MarkClosedThroughController();
                    }

                    return;
                }
            }
        }

        private PanelBinding FindBinding(GameObject panel)
        {
            foreach (PanelBinding binding in _panelBindings)
            {
                if (binding != null && binding.panelObject == panel)
                {
                    return binding;
                }
            }

            return null;
        }

        private static void ConfigureExistingAutomaticPanel(PanelBinding binding)
        {
            if (binding == null || binding.panelObject == null)
            {
                return;
            }

            if (binding.panelObject.name == "CharactersPanel"
                && binding.animationMode == PanelAnimationMode.Animator
                && !HasAnimator(binding))
            {
                ConfigureRootAnimation(binding, DotweenAnimationStyle.Fade);
            }
        }

        private static bool HasAnimator(PanelBinding binding)
        {
            if (binding.animator != null)
            {
                return true;
            }

            if (binding.additionalAnimators != null)
            {
                foreach (Animator additionalAnimator in binding.additionalAnimators)
                {
                    if (additionalAnimator != null)
                    {
                        return true;
                    }
                }
            }

            return binding.panelObject.GetComponentInChildren<Animator>(true) != null;
        }

        private static PanelBinding CreateAutomaticPanelBinding(GameObject panel)
        {
            DotweenAnimationStyle animationStyle = GetAutomaticAnimationStyle(panel.name);
            bool isNestedOverlay = panel.name == "ItemUsePanel";

            return new PanelBinding
            {
                activationKey = Key.None,
                listenForInput = false,
                panelObject = panel,
                closeOtherPanelsOnOpen = !isNestedOverlay,
                animationMode = PanelAnimationMode.DOTween,
                tweenTarget = panel.GetComponent<RectTransform>(),
                canvasGroup = panel.GetComponent<CanvasGroup>(),
                useScaledTime = false,
                openTween = CreateAutomaticTweenSettings(panel.name, animationStyle, true),
                closeTween = CreateAutomaticTweenSettings(panel.name, animationStyle, false),
                animationGroups = new List<DotweenAnimationGroup>(),
                panelsToDisable = new List<GameObject>()
            };
        }

        private static DotweenAnimationStyle GetAutomaticAnimationStyle(string panelName)
        {
            if (panelName == "SafePanel" || panelName == "NewInventoryPanel")
            {
                return DotweenAnimationStyle.Scale;
            }

            if (panelName == "ItemUsePanel" || panelName == "CharactersPanel")
            {
                return DotweenAnimationStyle.Fade;
            }

            return DotweenAnimationStyle.SlideAndScale;
        }

        private static void ConfigureRootAnimation(
            PanelBinding binding,
            DotweenAnimationStyle animationStyle)
        {
            binding.animationMode = PanelAnimationMode.DOTween;
            binding.tweenTarget = binding.panelObject.GetComponent<RectTransform>();
            binding.canvasGroup = binding.panelObject.GetComponent<CanvasGroup>();
            binding.useScaledTime = false;
            binding.animationGroups = new List<DotweenAnimationGroup>();
            binding.openTween = CreateAutomaticTweenSettings(binding.panelObject.name, animationStyle, true);
            binding.closeTween = CreateAutomaticTweenSettings(binding.panelObject.name, animationStyle, false);
        }

        private static DotweenAnimationSettings CreateAutomaticTweenSettings(
            string panelName,
            DotweenAnimationStyle animationStyle,
            bool opening)
        {
            float scale = panelName == "SafePanel" || panelName == "NewInventoryPanel" ? 0.78f : 0.88f;
            return new DotweenAnimationSettings
            {
                style = animationStyle,
                duration = opening ? AutomaticPanelOpenDuration : AutomaticPanelCloseDuration,
                ease = opening ? Ease.OutCubic : Ease.InCubic,
                slideDirection = opening ? PanelSlideDirection.Right : PanelSlideDirection.Left,
                slideDistance = AutomaticPanelSlideDistance,
                scaleMultiplier = new Vector3(scale, scale, 1f),
                animateAlpha = true,
                hiddenAlpha = 0f
            };
        }

        protected virtual void Awake()
        {
            InitializeBindings();
        }

        // Scene objects run Awake while their scene is still loading (scene.isLoaded == false),
        // so automatic panel discovery has to wait until Start.
        protected virtual void Start()
        {
            ConfigureAutomaticallyAnimatedPanels();
            InitializeBindings();
        }

        private void InitializeBindings()
        {
            foreach (var binding in _panelBindings)
            {
                if (binding == null)
                {
                    continue;
                }

                binding.InitializeTrackedState();
                binding.CacheAnimationDefaults();
            }
        }

        protected virtual void OnEnable()
        {
            if (!Instances.Contains(this))
            {
                Instances.Add(this);
            }
            foreach (var binding in _panelBindings)
            {
                if (binding == null)
                {
                    continue;
                }

                binding.InitializeTrackedState();
                if (!binding.listenForInput)
                {
                    continue;
                }

                var action = BuildInputAction(binding.activationKey);

                action.performed += _ =>
                {
                    HandlePanelActivation(binding);
                };

                action.Enable();
                _inputActions.Add(action);
            }
        }

        protected virtual void OnDisable()
        {
            foreach (var action in _inputActions)
            {
                action.Disable();
                action.Dispose();
            }

            _inputActions.Clear();

            foreach (var binding in _panelBindings)
            {
                binding?.StartNewAnimation();
            }

            Instances.Remove(this);
        }

        private void OnDestroy()
        {
            Instances.Remove(this);
        }

        private void HandlePanelActivation(PanelBinding targetBinding)
        {
            if (targetBinding == null || targetBinding.panelObject == null)
            {
                Debug.LogWarning("Painel não configurado.", this);
                return;
            }

            bool isAlreadyActive = targetBinding.panelObject.activeSelf;
            ClosePanelsBeforeOpening(targetBinding);

            if (isAlreadyActive)
            {
                ClosePanel(targetBinding);
            }
            else
            {
                OpenPanel(targetBinding);
            }
        }

        private void ClosePanelsBeforeOpening(PanelBinding targetBinding)
        {
            if (targetBinding == null)
            {
                return;
            }

            if (targetBinding.closeOtherPanelsOnOpen)
            {
                foreach (var binding in _panelBindings)
                {
                    if (binding == null || binding.panelObject == null
                        || binding.panelObject == targetBinding.panelObject)
                    {
                        continue;
                    }

                    ClosePanel(binding);
                }

                CloseAutomaticPanelsOfOtherInstances(targetBinding.panelObject);
            }

            if (targetBinding.panelsToDisable == null)
            {
                return;
            }

            foreach (var extraPanel in targetBinding.panelsToDisable)
            {
                if (extraPanel == null || extraPanel == targetBinding.panelObject)
                {
                    continue;
                }

                ClosePanelObject(extraPanel);
            }
        }

        /// <summary>
        /// Painéis animados automaticamente pertencem a uma única instância, mas continuam
        /// exclusivos entre si mesmo quando o painel aberto pertence a outra.
        /// </summary>
        private void CloseAutomaticPanelsOfOtherInstances(GameObject openingPanel)
        {
            foreach (ActivateObjectByInput instance in Instances)
            {
                if (instance == null || instance == this || instance.gameObject.scene != gameObject.scene)
                {
                    continue;
                }

                foreach (PanelBinding binding in instance._panelBindings)
                {
                    if (binding == null || binding.panelObject == null || binding.panelObject == openingPanel)
                    {
                        continue;
                    }

                    string panelName = binding.panelObject.name;
                    if (AutomaticallyAnimatedPanelNames.Contains(panelName) || panelName == SkillTreeMirroredPanelName)
                    {
                        instance.ClosePanel(binding);
                    }
                }
            }
        }

        private bool TryClosePanelInternal(GameObject panel)
        {
            foreach (var binding in _panelBindings)
            {
                if (binding == null || binding.panelObject != panel)
                {
                    continue;
                }

                binding.InitializeTrackedState();
                if (!panel.activeSelf)
                {
                    if (binding.IsClosing)
                    {
                        return true;
                    }

                    if (!binding.WasOpenedThroughController || !binding.TrackedPanelActive)
                    {
                        return true;
                    }

                    // A managed panel may have been deactivated directly before this route ran.
                    panel.SetActive(true);
                }

                if (binding.IsClosing)
                {
                    return true;
                }

                ClosePanel(binding);
                return true;
            }

            return false;
        }

        private bool TryOpenPanelInternal(GameObject panel)
        {
            foreach (var binding in _panelBindings)
            {
                if (binding == null || binding.panelObject != panel)
                {
                    continue;
                }

                binding.InitializeTrackedState();
                if (panel.activeSelf && binding.WasOpenedThroughController && !binding.IsClosing)
                {
                    return true;
                }

                ClosePanelsBeforeOpening(binding);
                OpenPanel(binding);
                return true;
            }

            return false;
        }

        private bool TryGetPanelTransitionDurationInternal(GameObject panel, bool opening, out float duration)
        {
            foreach (var binding in _panelBindings)
            {
                if (binding == null || binding.panelObject != panel)
                {
                    continue;
                }

                duration = GetTransitionDuration(binding, opening);
                return true;
            }

            duration = 0f;
            return false;
        }

        private bool TryGetPanelClosingInternal(GameObject panel, out bool isClosing)
        {
            foreach (var binding in _panelBindings)
            {
                if (binding == null || binding.panelObject != panel)
                {
                    continue;
                }

                isClosing = binding.IsClosing;
                return true;
            }

            isClosing = false;
            return false;
        }

        private float GetTransitionDuration(PanelBinding binding, bool opening)
        {
            float duration = 0f;

            if (UsesDotween(binding))
            {
                duration = Mathf.Max(duration, GetDotweenTransitionDuration(binding, opening));
            }

            if (UsesAnimator(binding))
            {
                duration = Mathf.Max(duration, Mathf.Max(0f, _closeAnimationDuration));
            }

            return duration;
        }

        private static void ClosePanelObject(GameObject panel)
        {
            if (panel == null || !panel.activeSelf)
            {
                return;
            }

            if (TryClosePanel(panel))
            {
                return;
            }

            panel.SetActive(false);
        }

        private void OpenPanel(PanelBinding binding)
        {
            if (binding == null || binding.panelObject == null)
            {
                return;
            }

            binding.CacheAnimationDefaults();
            binding.StartNewAnimation();
            _isOpeningThroughController = true;
            try
            {
                binding.panelObject.SetActive(true);
            }
            finally
            {
                _isOpeningThroughController = false;
            }

            binding.MarkOpenedThroughController();
            ForceLayoutRebuild(binding.panelObject);

            if (UsesDotween(binding))
            {
                PlayDotweenAnimation(binding, true);
            }

            if (UsesAnimator(binding))
            {
                TriggerOpenAnimators(binding);
            }
        }

        private async void ClosePanel(PanelBinding binding)
        {
            if (binding == null || binding.panelObject == null || !binding.panelObject.activeSelf || binding.IsClosing)
            {
                return;
            }

            binding.CacheAnimationDefaults();
            int animationVersion = binding.StartNewAnimation();
            binding.MarkClosedThroughController();
            binding.MarkClosing();
            float waitDuration = 0f;

            try
            {
                if (UsesDotween(binding))
                {
                    float tweenDuration = PlayDotweenAnimation(binding, false);
                    if (tweenDuration > 0f)
                    {
                        waitDuration = Mathf.Max(waitDuration, tweenDuration);
                    }
                }

                if (UsesAnimator(binding) && TriggerCloseAnimators(binding))
                {
                    waitDuration = Mathf.Max(waitDuration, _closeAnimationDuration);
                }

                if (waitDuration > 0f)
                {
                    // Tempo real: painéis (ex.: Pause) precisam fechar mesmo com Time.timeScale = 0.
                    float closeDeadline = Time.realtimeSinceStartup + waitDuration;
                    while (Time.realtimeSinceStartup < closeDeadline)
                    {
                        await Awaitable.NextFrameAsync();
                    }
                }

                if (binding.AnimationVersion != animationVersion || binding.panelObject == null)
                {
                    return;
                }

                binding.panelObject.SetActive(false);
            }
            finally
            {
                if (binding.AnimationVersion == animationVersion)
                {
                    binding.ClearClosing();
                }
            }
        }

        private static void ForceLayoutRebuild(GameObject rootObject)
        {
            if (rootObject == null)
            {
                return;
            }

            // Rebuild dos grupos internos, de baixo para cima, e depois da raiz.
            // LayoutRebuilder na raiz nem sempre recalcula grupos aninhados antes
            // de capturarmos as posições usadas pela animação.
            LayoutGroup[] layoutGroups = rootObject.GetComponentsInChildren<LayoutGroup>(true);
            for (int i = layoutGroups.Length - 1; i >= 0; i--)
            {
                LayoutGroup layoutGroup = layoutGroups[i];
                if (layoutGroup != null
                    && layoutGroup.isActiveAndEnabled
                    && layoutGroup.transform is RectTransform layoutRect)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(layoutRect);
                }
            }

            if (rootObject.transform is RectTransform rootRect)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(rootRect);
            }
        }

        private float PlayDotweenAnimation(PanelBinding binding, bool opening)
        {
            if (binding == null || binding.ResolvedTweenTarget == null)
            {
                return 0f;
            }

            binding.CacheAnimationDefaults();

            // Recalcula o layout antes de capturar/restaurar posições. Sem isso,
            // filhos controlados por LayoutGroup podem ser animados a partir da
            // posição serializada do prefab, que difere da posição calculada em runtime.
            ForceLayoutRebuild(binding.panelObject);

            var plannedTweens = new List<PlannedTween>();

            if (binding.HasAnimationGroups)
            {
                foreach (var group in binding.animationGroups)
                {
                    if (group == null || !group.enabled)
                    {
                        continue;
                    }

                    DotweenAnimationSettings settings = opening
                        ? group.openTween
                        : ResolveCloseSettings(group);

                    if (settings == null || !HasAnyMovement(settings))
                    {
                        continue;
                    }

                    CollectPlannedTweens(binding, group, settings, plannedTweens);
                }
            }
            else
            {
                DotweenAnimationSettings settings = opening
                    ? binding.openTween
                    : binding.closeTween;

                if (settings == null)
                {
                    return 0f;
                }

                if (!HasAnyMovement(settings))
                {
                    if (opening)
                    {
                        ApplyRestingState(binding.GetLegacyTargetState());
                    }

                    return 0f;
                }

                RefreshLayoutAnchoredPositionIfNeeded(binding, binding.ResolvedTweenTarget);

                AnimatedTargetState state = binding.GetLegacyTargetState();
                if (state != null)
                {
                    plannedTweens.Add(new PlannedTween(
                        state,
                        settings,
                        Mathf.Max(0f, settings.delay)));
                }
            }

            if (plannedTweens.Count == 0)
            {
                return 0f;
            }

            // Estado base já foi capturado para todos os alvos. Suspende o layout
            // antes de mover os filhos, para ele não reescrever a posição no meio
            // do tween e deixar os botões fora do lugar.
            foreach (var planned in plannedTweens)
            {
                if (planned.State != null
                    && planned.Settings.duration > 0f
                    && IncludesSlide(planned.Settings.style))
                {
                    binding.SuspendLayoutGroupForTarget(planned.State.target);
                }
            }

            // Agora podemos posicionar os objetos no estado inicial da abertura.
            foreach (var planned in plannedTweens)
            {
                if (planned.Settings.duration <= 0f)
                {
                    ApplyFinalState(planned.State, planned.Settings, opening);
                }
                else if (opening)
                {
                    ApplyOpeningState(planned.State, planned.Settings);
                }
            }

            var sequences = new Dictionary<bool, Sequence>();
            bool started = false;
            float maxDuration = 0f;

            foreach (var planned in plannedTweens)
            {
                if (planned.State == null || planned.State.target == null)
                {
                    continue;
                }

                float duration = Mathf.Max(0f, planned.Settings.duration);
                if (duration <= 0f)
                {
                    continue;
                }

                bool useUnscaledTime = !binding.useScaledTime;
                if (!sequences.TryGetValue(useUnscaledTime, out Sequence sequence))
                {
                    sequence = DOTween.Sequence();
                    sequence.SetUpdate(useUnscaledTime);
                    sequences.Add(useUnscaledTime, sequence);
                }

                float delay = Mathf.Max(0f, planned.Delay);
                AddTweens(sequence, planned.State, planned.Settings, opening, duration, delay);
                maxDuration = Mathf.Max(maxDuration, delay + duration);
                started = true;
            }

            if (!started)
            {
                foreach (var sequence in sequences.Values)
                {
                    sequence.Kill(false);
                }

                binding.RestoreSuspendedLayoutGroups();
                return 0f;
            }

            if (binding.HasSuspendedLayoutGroups)
            {
                binding.BeginLayoutRestore(sequences.Count);
            }

            foreach (var sequence in sequences.Values)
            {
                if (binding.HasSuspendedLayoutGroups)
                {
                    // Reativa o layout e reconstrói no fim da última sequência.
                    sequence.OnComplete(() => binding.CompleteLayoutRestoreStep());
                }
                else if (opening)
                {
                    // Garante que os alvos terminem exatamente nas posições do layout
                    // (útil para filhos controlados por LayoutGroup).
                    sequence.OnComplete(() => ForceLayoutRebuild(binding.panelObject));
                }

                binding.AddActiveTween(sequence);
            }

            return maxDuration;
        }

        private static void CollectPlannedTweens(
            PanelBinding binding,
            DotweenAnimationGroup group,
            DotweenAnimationSettings settings,
            List<PlannedTween> plannedTweens)
        {
            RectTransform groupTarget = group.target != null
                ? group.target
                : binding.ResolvedTweenTarget;

            if (groupTarget == null)
            {
                return;
            }

            if (group.staggerChildren)
            {
                int childIndex = 0;
                for (int i = 0; i < groupTarget.childCount; i++)
                {
                    if (!IsStaggeredChild(group, groupTarget.GetChild(i), out RectTransform child))
                    {
                        continue;
                    }

                    RefreshLayoutAnchoredPositionIfNeeded(binding, child);

                    AnimatedTargetState childState = binding.GetOrCacheTargetState(child);
                    if (childState == null)
                    {
                        continue;
                    }

                    float delay = Mathf.Max(0f, settings.delay)
                        + Mathf.Max(0f, group.staggerDelay) * childIndex;

                    plannedTweens.Add(new PlannedTween(childState, settings, delay));
                    childIndex++;
                }

                if (childIndex > 0)
                {
                    return;
                }
            }

            RefreshLayoutAnchoredPositionIfNeeded(binding, groupTarget);

            AnimatedTargetState state = binding.GetOrCacheTargetState(groupTarget);
            if (state != null)
            {
                plannedTweens.Add(new PlannedTween(
                    state,
                    settings,
                    Mathf.Max(0f, settings.delay)));
            }
        }

        private static void RefreshLayoutAnchoredPositionIfNeeded(
            PanelBinding binding,
            RectTransform target)
        {
            if (binding == null || target == null || target.parent == null)
            {
                return;
            }

            // Só o LayoutGroup do pai controla a posição do filho. Se estiver
            // ativo, a posição atual já é a posição calculada/atual do layout.
            LayoutGroup parentLayoutGroup = target.parent.GetComponent<LayoutGroup>();
            if (parentLayoutGroup == null || !parentLayoutGroup.isActiveAndEnabled)
            {
                return;
            }

            binding.RefreshLayoutAnchoredPosition(target);
        }

        private static void AddTweens(
            Sequence sequence,
            AnimatedTargetState state,
            DotweenAnimationSettings settings,
            bool opening,
            float duration,
            float delay)
        {
            RectTransform target = state.target;

            if (IncludesSlide(settings.style))
            {
                Vector2 destination = opening
                    ? state.baseAnchoredPosition
                    : state.baseAnchoredPosition + GetSlideDisplacement(settings);

                sequence.Insert(
                    delay,
                    target.DOAnchorPos(destination, duration).SetEase(settings.ease));
            }

            if (IncludesScale(settings.style))
            {
                Vector3 destination = opening
                    ? state.baseLocalScale
                    : Vector3.Scale(state.baseLocalScale, settings.scaleMultiplier);

                sequence.Insert(
                    delay,
                    target.DOScale(destination, duration).SetEase(settings.ease));
            }

            if (IncludesRotation(settings.style))
            {
                Vector3 destination = opening
                    ? state.baseLocalEulerAngles
                    : state.baseLocalEulerAngles + GetRotationOffset(settings);

                sequence.Insert(
                    delay,
                    target.DOLocalRotate(destination, duration).SetEase(settings.ease));
            }

            if (IncludesAlpha(settings))
            {
                CanvasGroup resolvedCanvasGroup = state.EnsureCanvasGroup();
                if (resolvedCanvasGroup != null)
                {
                    float destination = opening ? state.baseAlpha : settings.hiddenAlpha;
                    sequence.Insert(
                        delay,
                        resolvedCanvasGroup.DOFade(destination, duration).SetEase(settings.ease));
                }
            }
        }

        private static void ApplyOpeningState(
            AnimatedTargetState state,
            DotweenAnimationSettings settings)
        {
            RectTransform target = state?.target;
            if (target == null)
            {
                return;
            }

            if (IncludesSlide(settings.style))
            {
                target.anchoredPosition = state.baseAnchoredPosition - GetSlideDisplacement(settings);
            }

            if (IncludesScale(settings.style))
            {
                target.localScale = Vector3.Scale(state.baseLocalScale, settings.scaleMultiplier);
            }

            if (IncludesRotation(settings.style))
            {
                target.localEulerAngles = state.baseLocalEulerAngles + GetRotationOffset(settings);
            }

            if (IncludesAlpha(settings))
            {
                CanvasGroup resolvedCanvasGroup = state.EnsureCanvasGroup();
                if (resolvedCanvasGroup != null)
                {
                    resolvedCanvasGroup.alpha = settings.hiddenAlpha;
                }
            }
        }

        private static void ApplyFinalState(
            AnimatedTargetState state,
            DotweenAnimationSettings settings,
            bool opening)
        {
            RectTransform target = state?.target;
            if (target != null)
            {
                if (IncludesSlide(settings.style))
                {
                    target.anchoredPosition = opening
                        ? state.baseAnchoredPosition
                        : state.baseAnchoredPosition + GetSlideDisplacement(settings);
                }

                if (IncludesScale(settings.style))
                {
                    target.localScale = opening
                        ? state.baseLocalScale
                        : Vector3.Scale(state.baseLocalScale, settings.scaleMultiplier);
                }

                if (IncludesRotation(settings.style))
                {
                    target.localEulerAngles = opening
                        ? state.baseLocalEulerAngles
                        : state.baseLocalEulerAngles + GetRotationOffset(settings);
                }
            }

            if (IncludesAlpha(settings))
            {
                CanvasGroup resolvedCanvasGroup = state?.EnsureCanvasGroup();
                if (resolvedCanvasGroup != null)
                {
                    resolvedCanvasGroup.alpha = opening ? state.baseAlpha : settings.hiddenAlpha;
                }
            }
        }

        private static void ApplyRestingState(AnimatedTargetState state)
        {
            RectTransform target = state?.target;
            if (target == null)
            {
                return;
            }

            target.anchoredPosition = state.baseAnchoredPosition;
            target.localScale = state.baseLocalScale;
            target.localEulerAngles = state.baseLocalEulerAngles;

            if (state.canvasGroup != null)
            {
                state.canvasGroup.alpha = state.baseAlpha;
            }
        }

        private static Vector2 GetSlideDisplacement(DotweenAnimationSettings settings)
        {
            return settings.slideDirection switch
            {
                PanelSlideDirection.Left => Vector2.left * settings.slideDistance,
                PanelSlideDirection.Right => Vector2.right * settings.slideDistance,
                PanelSlideDirection.Up => Vector2.up * settings.slideDistance,
                PanelSlideDirection.Down => Vector2.down * settings.slideDistance,
                _ => Vector2.zero
            };
        }

        private static Vector3 GetRotationOffset(DotweenAnimationSettings settings)
        {
            float degrees = Mathf.Abs(settings.rotationDegrees);
            if (settings.rotationDirection == PanelRotationDirection.Clockwise)
            {
                degrees *= -1f;
            }

            return new Vector3(0f, 0f, degrees);
        }

        private static PanelSlideDirection GetOppositeSlideDirection(PanelSlideDirection direction)
        {
            return direction switch
            {
                PanelSlideDirection.Left => PanelSlideDirection.Right,
                PanelSlideDirection.Right => PanelSlideDirection.Left,
                PanelSlideDirection.Up => PanelSlideDirection.Down,
                PanelSlideDirection.Down => PanelSlideDirection.Up,
                _ => direction
            };
        }

        private static DotweenAnimationSettings ResolveCloseSettings(DotweenAnimationGroup group)
        {
            if (group == null)
            {
                return null;
            }

            if (!group.mirrorCloseFromOpen)
            {
                return group.closeTween;
            }

            if (group.openTween == null)
            {
                return group.closeTween;
            }

            DotweenAnimationSettings mirror = group.openTween.Clone();
            mirror.slideDirection = GetOppositeSlideDirection(mirror.slideDirection);
            return mirror;
        }

        private static float GetDotweenTransitionDuration(PanelBinding binding, bool opening)
        {
            if (binding == null)
            {
                return 0f;
            }

            if (binding.HasAnimationGroups)
            {
                float maxDuration = 0f;

                foreach (var group in binding.animationGroups)
                {
                    if (group == null || !group.enabled)
                    {
                        continue;
                    }

                    DotweenAnimationSettings settings = opening
                        ? group.openTween
                        : ResolveCloseSettings(group);

                    if (settings == null || !HasAnyMovement(settings))
                    {
                        continue;
                    }

                    int targetCount = GetGroupTargetCount(binding, group);
                    float staggerOffset = group.staggerChildren
                        ? Mathf.Max(0f, group.staggerDelay) * Mathf.Max(0, targetCount - 1)
                        : 0f;

                    float groupDuration = Mathf.Max(0f, settings.delay)
                        + Mathf.Max(0f, settings.duration)
                        + staggerOffset;

                    maxDuration = Mathf.Max(maxDuration, groupDuration);
                }

                return maxDuration;
            }

            DotweenAnimationSettings legacySettings = opening
                ? binding.openTween
                : binding.closeTween;

            if (legacySettings == null || !HasAnyMovement(legacySettings))
            {
                return 0f;
            }

            return Mathf.Max(0f, legacySettings.delay)
                + Mathf.Max(0f, legacySettings.duration);
        }

        private static int GetGroupTargetCount(
            PanelBinding binding,
            DotweenAnimationGroup group)
        {
            RectTransform target = group.target != null
                ? group.target
                : binding.ResolvedTweenTarget;

            if (target == null)
            {
                return 0;
            }

            if (!group.staggerChildren)
            {
                return 1;
            }

            int count = 0;
            for (int i = 0; i < target.childCount; i++)
            {
                if (IsStaggeredChild(group, target.GetChild(i), out _))
                {
                    count++;
                }
            }

            return count > 0 ? count : 1;
        }

        private static bool IsStaggeredChild(
            DotweenAnimationGroup group,
            Transform child,
            out RectTransform rectChild)
        {
            rectChild = child as RectTransform;
            if (rectChild == null)
            {
                return false;
            }

            return group.excludedChildren == null || !group.excludedChildren.Contains(rectChild);
        }

        private static bool IncludesSlide(DotweenAnimationStyle style)
        {
            return style == DotweenAnimationStyle.Slide
                || style == DotweenAnimationStyle.SlideAndScale
                || style == DotweenAnimationStyle.SlideAndRotate
                || style == DotweenAnimationStyle.SlideScaleAndRotate;
        }

        private static bool IncludesScale(DotweenAnimationStyle style)
        {
            return style == DotweenAnimationStyle.Scale
                || style == DotweenAnimationStyle.SlideAndScale
                || style == DotweenAnimationStyle.ScaleAndRotate
                || style == DotweenAnimationStyle.SlideScaleAndRotate;
        }

        private static bool IncludesRotation(DotweenAnimationStyle style)
        {
            return style == DotweenAnimationStyle.Rotate
                || style == DotweenAnimationStyle.SlideAndRotate
                || style == DotweenAnimationStyle.ScaleAndRotate
                || style == DotweenAnimationStyle.SlideScaleAndRotate;
        }

        private static bool IncludesAlpha(DotweenAnimationSettings settings)
        {
            return settings != null
                && (settings.animateAlpha || settings.style == DotweenAnimationStyle.Fade);
        }

        private static bool HasAnyMovement(DotweenAnimationSettings settings)
        {
            return settings != null
                && (IncludesSlide(settings.style)
                    || IncludesScale(settings.style)
                    || IncludesRotation(settings.style)
                    || IncludesAlpha(settings));
        }

        private static bool UsesAnimator(PanelBinding binding)
        {
            return binding.animationMode == PanelAnimationMode.Animator
                || binding.animationMode == PanelAnimationMode.AnimatorAndDOTween;
        }

        private static bool TriggerOpenAnimators(PanelBinding binding)
        {
            bool hasAnimator = false;

            foreach (var animator in GetAnimators(binding))
            {
                if (!HasTrigger(animator, binding.openTrigger))
                {
                    continue;
                }

                if (HasTrigger(animator, binding.closeTrigger))
                {
                    animator.ResetTrigger(binding.closeTrigger);
                }

                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                animator.SetTrigger(binding.openTrigger);
                hasAnimator = true;
            }

            return hasAnimator;
        }

        private static bool TriggerCloseAnimators(PanelBinding binding)
        {
            bool hasAnimator = false;

            foreach (var animator in GetAnimators(binding))
            {
                if (!HasTrigger(animator, binding.closeTrigger))
                {
                    continue;
                }

                if (HasTrigger(animator, binding.openTrigger))
                {
                    animator.ResetTrigger(binding.openTrigger);
                }

                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                animator.SetTrigger(binding.closeTrigger);
                hasAnimator = true;
            }

            return hasAnimator;
        }

        private static IEnumerable<Animator> GetAnimators(PanelBinding binding)
        {
            var seen = new HashSet<Animator>();

            if (binding.animator != null && seen.Add(binding.animator))
            {
                yield return binding.animator;
            }

            if (binding.additionalAnimators != null)
            {
                foreach (var animator in binding.additionalAnimators)
                {
                    if (animator != null && seen.Add(animator))
                    {
                        yield return animator;
                    }
                }
            }

            if (binding.panelObject == null)
            {
                yield break;
            }

            foreach (var animator in binding.panelObject.GetComponentsInChildren<Animator>(true))
            {
                if (animator != null && seen.Add(animator))
                {
                    yield return animator;
                }
            }
        }

        private static bool HasTrigger(Animator animator, string triggerName)
        {
            if (animator == null || string.IsNullOrEmpty(triggerName))
            {
                return false;
            }

            foreach (var parameter in animator.parameters)
            {
                if (parameter.type == AnimatorControllerParameterType.Trigger
                    && parameter.name == triggerName)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool UsesDotween(PanelBinding binding)
        {
            return binding.animationMode == PanelAnimationMode.DOTween
                || binding.animationMode == PanelAnimationMode.AnimatorAndDOTween;
        }

        private static InputAction BuildInputAction(Key activationKey)
        {
            var keyboardBindingPath =
                $"<Keyboard>/{activationKey.ToString().ToLowerInvariant()}";

            var inputAction = new InputAction(
                name: $"Panel_{activationKey}",
                type: InputActionType.Button);

            inputAction.AddBinding(keyboardBindingPath);

            return inputAction;
        }
    }

    [AddComponentMenu("Input/Panel Input Controller")]
    public sealed class PanelInputController : ActivateObjectByInput
    {
    }
}
