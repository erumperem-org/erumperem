using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DG.Tweening;
using Erumperem.Characters;
using Erumperem.Combat.Runtime;
using Erumperem.Progression;
using Erumperem.UI;
using Game.Core.Abstractions;
using Game.Core.Analytics;
using Game.Core.Almanac;
using Game.Core.Data;
using Game.Core.Diagnostics;
using Game.Core.Domain;
using Game.Core.Engine;
using Game.Core.Items;
using Game.Core.Models;
using Game.Core.Progression;
using Services.DebugUtilities;
using Unity.Cinemachine;
using UnityEngine;

namespace Erumperem.Combat
{
    /// <summary>
    /// Protótipo 2v4: unidades já colocadas na cena; liga <see cref="CombatCapsuleTag"/> ao estado do <see cref="BattleSimulator"/>.
    /// Clique no alvo para lançar a skill; teclas 1–7 só escolhem o slot (mesmo que o botão).
    /// Apresentação (UI, log, câmara) subscreve <see cref="CombatSessionHub"/>; este script não referencia esses serviços.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class CombatPrototypeController : MonoBehaviour
    {
        private const string CorruptionPulseTweenId = "CombatCorruptionPulse";

        /// <summary>Limite de espera pela câmara antes de mostrar o resultado (o painel nunca pode ficar preso nela).</summary>
        private const float MaxOutcomeCameraReturnSeconds = 5f;

        /// <summary>Limite de espera (fora da pausa) pela última ação/morte antes de mostrar o resultado.</summary>
        private const float MaxOutcomePresentationSeconds = 20f;

        [Header("Sessão (eventos)")]
        [Tooltip("Opcional: emite apresentação e hooks de turno. Use CombatSceneViewBinder na cena para ligar UI.")]
        [SerializeField] private CombatSessionHub _sessionHub;

        [Header("Unidades na cena")]
        [Tooltip("Ordem: índice 0 = ally_1, 1 = ally_2 (deve coincidir com BattleFactory).")]
        [SerializeField] private Transform[] allyVisualRoots = new Transform[2];
        [Tooltip("Ordem: índice 0..3 = enemy_1 .. enemy_4.")]
        [SerializeField] private Transform[] enemyVisualRoots = new Transform[4];

        [Header("Inimigos visuais (prefabs)")]
        [Tooltip("Se ativo e o catálogo tiver entradas válidas, instancia prefab por slot e injeta CombatCapsuleTag no root do instance.")]
        [SerializeField] private bool spawnEnemyModelsFromCatalog = false;

        [SerializeField] private EnemyVisualSpawnCatalog enemyVisualSpawnCatalog;

        [Tooltip("Visual/stats do Horse Boss para encounters especiais (overworld). Se vazio, procura HorseBoss no spawn catalog.")]
        [SerializeField] private EnemyVisualDefinition horseBossVisualDefinition;

        [Tooltip("Stats de combate dos aliados (Wulfric, Matsuda, etc.).")]
        [SerializeField] private AllyCharacterStatCatalog allyCharacterStatCatalog;

        [Tooltip("Stats de combate dos inimigos (BeaconOfHope, CorruptedMiner, etc.).")]
        [SerializeField] private EnemyCharacterStatCatalog enemyCharacterStatCatalog;

        [Tooltip("Legado: escala Y do root pela % de HP (cápsulas antigas). " +
                 "Se estás a usar CombatHealthBarsBinder + HealthBarHudView (UI diegética), deixa DESLIGADO. " +
                 "Por default vem desligado para não conflitar.")]
        [SerializeField] private bool syncHpAsVerticalScale = false;

        [Header("Debug")]
        [SerializeField] private bool logEventsToConsole = true;

        [Tooltip("Ignora o resultado da rolagem de iniciativa e faz a equipa dos aliados agir primeiro em cada ronda.")]
        [SerializeField] private bool forceAlliesInitiativeFirst;

        [Header("Progression")]
        [Tooltip("Opcional na cena; se vazio usa PlayerProgressionService.Instance (DontDestroyOnLoad).")]
        [SerializeField] private PlayerProgressionService _progressionService;

        [Tooltip("Desbloqueia todas as passivas do JSON para aliados (teste). Skills activas vêm do save via árvore.")]
        [SerializeField] private bool _devUnlockAllPassives;

        [Header("Painéis de resultado")]
        [SerializeField] private GameObject victoryPanel;
        [SerializeField] private GameObject defeatPanel;

        [Header("Apresentação por ação (timings)")]
        [SerializeField] private float defaultPlaySeconds = 2.5f;
        [SerializeField] private float defaultPostPauseSeconds = 1.5f;
        [SerializeField, Min(0f)] private float _pauseBeforeEnemyRoundSeconds = 1f;
        [SerializeField] private CinemachineCamera _wideBattleCamera;
        [SerializeField] private CombatSkillPresentationTiming[] skillTimings = Array.Empty<CombatSkillPresentationTiming>();

        [Header("Inimigos — apresentação (EnemyAnimationController)")]
        [SerializeField] private float enemyAttackClipMarginSeconds = 0.5f;
        [SerializeField] private float enemyDeathClipMarginSeconds = 1f;

        [Tooltip("Action Shot: tempo máximo que a câmera segura no alvo esperando a animação de morte.")]
        [SerializeField, Min(0f)] private float actionShotDeathHoldCapSeconds = 1.5f;
        [Tooltip("Tempo que o Target Focus segura quando um herói morre numa ação (fim da animação de morte).")]
        [SerializeField, Min(0f)] private float heroDeathHoldSeconds = 1.5f;

        [Header("Feedback de dano (DOTween)")]
        [SerializeField] private Vector3 damagePunchScale = new(0.18f, 0.28f, 0.18f);
        [SerializeField] private float damagePunchDuration = 0.32f;
        [SerializeField] private int damagePunchVibrato = 8;
        [SerializeField] private float damagePunchElasticity = 0.55f;
        [SerializeField] private float damageShrinkDuration = 0.42f;

        [Header("Feedback de corrupção (DOTween)")]
        [Tooltip("Opcional: objeto UI ou marcador que recebe punch quando a corrupção aumenta.")]
        [SerializeField] private Transform corruptionIncreaseFeedbackRoot;
        [SerializeField] private Vector3 corruptionPulseScale = new(0.14f, 0.14f, 0.14f);
        [SerializeField] private float corruptionPulseDuration = 0.32f;
        [SerializeField] private int corruptionPulseVibrato = 10;
        [SerializeField] private float corruptionPulseElasticity = 0.45f;

        private readonly CombatSessionRuntime _runtime = new();
        private readonly CombatBattleOutcomeMonitor _battleOutcomeMonitor = new();

        private CombatPointerRaycastService _pointerRaycast;
        private CombatUnitVisualSynchronizer _unitVisualSynchronizer;
        private CombatTurnAdvanceDriver _turnAdvanceDriver;
        private CombatTurnAdvanceCallbacks _turnAdvanceCallbacks;
        private CombatPlayerTargetSelectionBridge _playerTargetSelection;
        private CombatBattleOutcomePresenter _battleOutcomePresenter;
        private CombatDebugCheatController _debugCheats;
        private CombatActionPresentationOrchestrator _actionPresentation;
        private CombatSceneUnitVisualBinder _sceneUnitVisualBinder;

        private bool _leftClickPressedThisFrame;
        private bool _rightClickPressedThisFrame;
        private Vector2 _pointerScreenPosition;
        private bool _hasPointerScreenPosition;
        private bool _isWaitingForEnemyRoundPause;
        private Coroutine _enemyRoundPauseCoroutine;

        private bool _isBattleReady;
        private bool _combatSessionInitializationStarted;
        public bool IsSceneReady { get; private set; }

        public BattleState BattleState => _runtime.State;
        public BattleSimulator BattleSimulator => _runtime.Simulator;
        public Combatant CurrentSelectedEnemy => _runtime.SelectedEnemyTarget;

        public bool IsBattleOngoing => _isBattleReady && _runtime.IsBattleOngoing;

        public bool IsBattleSessionReady => _isBattleReady;

        public bool IsActionPresentationOngoing => _runtime.IsActionPresentationOngoing;

        /// <summary>
        /// Prefer over direct <see cref="BattleState"/> / <see cref="BattleSimulator"/> access when HUD only needs read-only engine state (AUDITORIA #23).
        /// </summary>
        public bool TryGetBattleEngineForHud(out BattleState battleState, out BattleSimulator battleSimulator)
        {
            battleState = _runtime.State;
            battleSimulator = _runtime.Simulator;
            return battleState != null;
        }

        public bool TryGetOngoingActionPresentationCombatantIds(
            out string actorCombatantId,
            out string targetCombatantId)
        {
            if (!_runtime.PresentationBusy)
            {
                actorCombatantId = string.Empty;
                targetCombatantId = string.Empty;
                return false;
            }

            actorCombatantId = _runtime.OngoingPresentationActorCombatantId;
            targetCombatantId = _runtime.OngoingPresentationTargetCombatantId;
            return true;
        }

        public Transform TryGetUnitVisualRoot(string combatantId)
        {
            if (string.IsNullOrEmpty(combatantId) ||
                !_runtime.UnitVisualRootsByCombatantId.TryGetValue(combatantId, out var root))
            {
                return null;
            }

            return root;
        }

        public bool TryGetPlayerTurnMarkerState(out string combatantId, out bool shouldShowMarker)
        {
            combatantId = null;
            shouldShowMarker = false;
            if (_runtime.State == null || _runtime.BattleEnded)
            {
                return false;
            }

            shouldShowMarker = _runtime.NeedsPlayerInput &&
                !_runtime.PresentationBusy &&
                _runtime.PendingPlayerActor != null &&
                !_runtime.PendingPlayerActor.Health.IsDead &&
                CombatTurnAdvanceDriver.IsPlayerControlled(_runtime.PendingPlayerActor);

            if (shouldShowMarker)
            {
                combatantId = _runtime.PendingPlayerActor.Identity.Id;
            }

            return true;
        }

        public Combatant FindCombatantById(string combatantId) => _runtime.FindCombatantById(combatantId);

        public string PendingPlayerCombatantId => _runtime.PendingPlayerActor?.Identity?.Id;

        public bool IsPlayerCommandingCombatant(Combatant combatant)
        {
            if (combatant == null || _runtime.PresentationBusy)
            {
                return false;
            }

            if (!_runtime.NeedsPlayerInput || _runtime.PendingPlayerActor == null)
            {
                return false;
            }

            return ReferenceEquals(combatant, _runtime.PendingPlayerActor) &&
                   CombatTurnAdvanceDriver.IsPlayerControlled(combatant);
        }

        public void GetSkillBarSelection(out int? zeroBasedSlot, out string ownerCombatantId)
        {
            zeroBasedSlot = _runtime.SkillBarSelectedSlot;
            ownerCombatantId = _runtime.SkillBarSelectedOwnerId;
        }

        public bool TrySelectSkillBarSlot(string ownerCombatantId, int zeroBasedSlot)
        {
            if (_runtime.BattleEnded || _runtime.State == null || _runtime.PresentationBusy)
            {
                return false;
            }

            if (!_runtime.NeedsPlayerInput || _runtime.PendingPlayerActor == null)
            {
                return false;
            }

            if (string.IsNullOrEmpty(ownerCombatantId) || zeroBasedSlot < 0 || zeroBasedSlot > 6)
            {
                return false;
            }

            if (!string.Equals(ownerCombatantId, _runtime.PendingPlayerActor.Identity.Id, StringComparison.Ordinal))
            {
                return false;
            }

            if (!CombatSkillSlotUiEligibility.IsSlotUiInteractable(
                    _runtime.State,
                    _runtime.Simulator,
                    _runtime.PendingPlayerActor,
                    zeroBasedSlot,
                    _runtime.SelectedEnemyTarget))
            {
                return false;
            }

            _runtime.SkillBarSelectedOwnerId = ownerCombatantId;
            _runtime.SkillBarSelectedSlot = zeroBasedSlot;
            _sessionHub?.RaiseSkillBarBindingShouldSync();
            return true;
        }

        public void ClearSkillBarSelection() => _playerTargetSelection?.ClearSkillBarSelection();

        public void NotifySkillBarSlotRequestFailed(int zeroBasedSlot)
        {
            if (_runtime.PendingPlayerActor == null)
            {
                return;
            }

            Debug.LogWarning($"Skill slot {zeroBasedSlot + 1} indisponível (alvo ou fora do loadout).");
            PublishPlayerSkillHelpForAlly(_runtime.PendingPlayerActor, FindAllyIndex(_runtime.PendingPlayerActor));
        }

        public void DebugKillAllEnemiesInstantly()
        {
            if (GameplaySettingsService.WinCombatCheatEnabled)
                _debugCheats?.DebugKillAllEnemiesInstantly(() => _playerTargetSelection?.ClearSkillBarSelection());
        }

        public void DebugKillAllAlliesInstantly()
        {
            if (GameplaySettingsService.LoseCombatCheatEnabled)
                _debugCheats?.DebugKillAllAlliesInstantly(() => _playerTargetSelection?.ClearSkillBarSelection());
        }

        /// <summary>Applies persistent gameplay cheat preferences to the active battle.</summary>
        public void ApplyGameplayCheatPreferences(bool infiniteAllyHealthEnabled, bool doubleAllyDamageEnabled)
        {
            if (_runtime.State == null || _runtime.BattleEnded)
                return;

            EnsureCollaboratorsCreated();
            if (_runtime.IsInfiniteAllyHealthCheatActive != infiniteAllyHealthEnabled)
                _debugCheats.ToggleInfiniteAllyHealthCheat();
            if (_runtime.IsDoubleAllyDamageCheatActive != doubleAllyDamageEnabled)
                _debugCheats.ToggleDoubleAllyDamageCheat();
        }

        private void Awake()
        {
            CombatOverworldFlowDiagnostics.LogPhase(
                "CombatPrototypeController.Awake",
                $"GO='{gameObject.name}', scene='{gameObject.scene.name}', enabled={enabled}",
                this);

            HealDebugTrace.OnLog = static message => Debug.Log(message);
            EnsureCollaboratorsCreated();
            _pointerRaycast.Configure(Camera.main);
            if (_pointerRaycast.MainCamera == null)
            {
                CombatOverworldFlowDiagnostics.LogError(
                    "CombatPrototypeController.Awake",
                    "Main Camera não encontrada",
                    this);
            }
        }

        private void OnEnable()
        {
            CombatOverworldFlowDiagnostics.LogPhase("CombatPrototypeController.OnEnable", null, this);
            SubscribeToInputEvents();
        }

        private void Start()
        {
            TryBeginCombatSessionInitialization("UnityStart");
        }

        /// <summary>
        /// Inicializa BattleState e coroutine de bind (Unity Start ou bootstrap pós-load).
        /// </summary>
        public void TryBeginCombatSessionInitialization(string triggerSource)
        {
            if (_combatSessionInitializationStarted)
            {
                CombatOverworldFlowDiagnostics.LogPhase(
                    "CombatPrototypeController",
                    $"init já em curso/concluída — skip ({triggerSource})",
                    this);
                return;
            }

            if (!isActiveAndEnabled)
            {
                CombatOverworldFlowDiagnostics.LogWarning(
                    "CombatPrototypeController",
                    $"init cancelada — componente inactivo ({triggerSource})",
                    this);
                return;
            }

            _combatSessionInitializationStarted = true;
            CombatOverworldFlowDiagnostics.LogPhase(
                "CombatPrototypeController.TryBeginCombatSessionInitialization",
                triggerSource,
                this);

            EnsureCombatCatalogReferences();
            RefreshSceneUnitVisualBinder();

            var dataDir = Path.Combine(Application.streamingAssetsPath, "Data");
            var skillsPath = Path.Combine(dataDir, "skills.json");
            var skillTreesPath = Path.Combine(dataDir, "skill_trees.json");
            var passivesPath = Path.Combine(dataDir, "passives.json");
            var enemiesPath = Path.Combine(dataDir, "enemies.json");

            if (!File.Exists(skillsPath) || !File.Exists(skillTreesPath) || !File.Exists(passivesPath))
            {
                CombatOverworldFlowDiagnostics.LogError(
                    "CombatPrototypeController.Start",
                    $"JSON em StreamingAssets em falta (skills={File.Exists(skillsPath)}, " +
                    $"trees={File.Exists(skillTreesPath)}, passives={File.Exists(passivesPath)})",
                    this);
                _combatSessionInitializationStarted = false;
                enabled = false;
                return;
            }

            CombatOverworldFlowDiagnostics.LogPhase(
                "CombatPrototypeController.Start",
                "JSON StreamingAssets OK — a criar BattleState",
                this);

            var skills = CombatDataLoader.LoadSkills(skillsPath).ToList();
            var passives = CombatDataLoader.LoadPassives(passivesPath)
                .ToDictionary(passiveDefinition => passiveDefinition.Id, passiveDefinition => passiveDefinition);

            IReadOnlyDictionary<string, EnemyDefinition> enemyDefinitionsById =
                new Dictionary<string, EnemyDefinition>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(enemiesPath))
            {
                enemyDefinitionsById = CombatDataLoader.BuildEnemyDefinitionIndex(
                    CombatDataLoader.LoadEnemies(enemiesPath));
            }

            var skillTreesList = CombatDataLoader.LoadSkillTrees(skillTreesPath);
            var partyCharacterNames = CombatPartyResolver.GetCombatAllyCharacterNames();
            var partyLeaderCharacterName = CombatPartyResolver.GetCombatPartyLeaderCharacterName();
            CombatOverworldFlowDiagnostics.LogPhase(
                "CombatPrototypeController.Start",
                $"party=[{string.Join(", ", partyCharacterNames)}], leader={partyLeaderCharacterName}",
                this);

            var progression = _progressionService != null
                ? _progressionService
                : FindFirstObjectByType<PlayerProgressionService>();
            if (progression == null && !_devUnlockAllPassives)
            {
                var autoRoot = new GameObject(nameof(PlayerProgressionService));
                progression = autoRoot.AddComponent<PlayerProgressionService>();
            }

            _runtime.Random = new SeededRandomSource(UnityEngine.Random.Range(int.MinValue / 2, int.MaxValue / 2));
            _runtime.EventCollector = new CombatEventCollector();
            _runtime.Simulator = new BattleSimulator(_runtime.Random, _runtime.EventCollector);

            _runtime.State = BattleFactory.CreateSampleBattle(
                skills,
                allyCount: 2,
                enemyCount: 4,
                corruptionValue: 0,
                allySkillIds: BattleFactory.DefaultAllySkillIds,
                passivesById: passives,
                unlockAllPassiveNodesForAllies: false,
                enemyDefinitionsById: enemyDefinitionsById);
            _runtime.State.EnemyAlmanac = EnemyAlmanacPersistentStore.Load();

            ApplyCharacterStatsFromCatalog(partyCharacterNames, applyHealth: true);

            if (allyCharacterStatCatalog == null)
            {
                Debug.LogError(
                    "[Combat] AllyCharacterStatCatalog ausente — aliados ficam sem stats/modelos. " +
                    "Verifica CombatSceneCore.prefab ou CombatCatalogLocator.",
                    this);
            }

            if (spawnEnemyModelsFromCatalog && enemyVisualSpawnCatalog == null)
            {
                Debug.LogError(
                    "[Combat] EnemyVisualSpawnCatalog ausente — inimigos ficam como cápsulas.",
                    this);
            }

            StartCoroutine(ApplySaveToBattleStateAndStartCombatRoutine(
                partyCharacterNames,
                skillTreesList,
                progression,
                passives));
        }

        private void OnDisable()
        {
            CancelEnemyRoundPause();
            bool wasBattleReady = _isBattleReady;
            _isBattleReady = false;
            IsSceneReady = false;

            if (!wasBattleReady)
            {
                _combatSessionInitializationStarted = false;
            }
            _battleOutcomeMonitor.End();
            _debugCheats?.ClearAllCombatCheats();
            if (_runtime.State?.EnemyAlmanac != null)
            {
                EnemyAlmanacPersistentStore.Save(_runtime.State.EnemyAlmanac);
            }
            HealDebugTrace.OnLog = null;
            UnsubscribeFromInputEvents();
            _actionPresentation?.StopActorActionRock();
            DOTween.Kill(CorruptionPulseTweenId, false);
            foreach (var combatantIdAndTransform in _runtime.UnitVisualRootsByCombatantId)
            {
                combatantIdAndTransform.Value?.DOKill(false);
            }

            _unitVisualSynchronizer?.Clear();
        }

        private void EnsureCollaboratorsCreated()
        {
            _pointerRaycast ??= new CombatPointerRaycastService();
            _unitVisualSynchronizer ??= new CombatUnitVisualSynchronizer();
            _turnAdvanceDriver ??= new CombatTurnAdvanceDriver();

            _debugCheats ??= new CombatDebugCheatController(
                _runtime,
                _unitVisualSynchronizer,
                enemyDeathClipMarginSeconds);

            _battleOutcomePresenter ??= new CombatBattleOutcomePresenter(
                _runtime,
                _sessionHub,
                victoryPanel,
                defeatPanel,
                logEventsToConsole);

            _actionPresentation ??= new CombatActionPresentationOrchestrator(
                this,
                _runtime,
                _sessionHub,
                _unitVisualSynchronizer,
                BuildActionPresentationSettings(),
                logEventsToConsole);

            _sceneUnitVisualBinder ??= new CombatSceneUnitVisualBinder(
                _runtime,
                _unitVisualSynchronizer,
                BuildSceneUnitVisualBinderSettings());

            _playerTargetSelection ??= new CombatPlayerTargetSelectionBridge(
                _runtime,
                _pointerRaycast,
                _sessionHub,
                FindAllyIndex,
                PublishPlayerSkillHelpForAlly,
                _actionPresentation.PresentChosenAction);

            _turnAdvanceCallbacks ??= new CombatTurnAdvanceCallbacks
            {
                SessionHub = _sessionHub,
                ProcessTurnStartCombatEvents = ProcessTurnStartCombatEvents,
                PresentChosenAction = _actionPresentation.PresentChosenAction,
                FindAllyIndex = FindAllyIndex,
                PublishPlayerSkillHelp = PublishPlayerSkillHelpForAlly,
            };
        }

        private void EnsurePhaseGHudPresenters()
        {
            var hudHost = _sessionHub != null ? _sessionHub.gameObject : gameObject;
            if (FindFirstObjectByType<CombatFlowHudPresenter>() == null)
            {
                hudHost.AddComponent<CombatFlowHudPresenter>();
            }

            if (FindFirstObjectByType<CombatElementMatchupHudPresenter>() == null)
            {
                hudHost.AddComponent<CombatElementMatchupHudPresenter>();
            }

            if (FindFirstObjectByType<EnemyAlmanacPanelPresenter>() == null)
            {
                hudHost.AddComponent<EnemyAlmanacPanelPresenter>();
            }
        }

        private CombatActionPresentationSettings BuildActionPresentationSettings() =>
            new()
            {
                DefaultPlaySeconds = defaultPlaySeconds,
                DefaultPostPauseSeconds = defaultPostPauseSeconds,
                SkillTimings = skillTimings,
                EnemyAttackClipMarginSeconds = enemyAttackClipMarginSeconds,
                EnemyDeathClipMarginSeconds = enemyDeathClipMarginSeconds,
                ActionShotDeathHoldCapSeconds = actionShotDeathHoldCapSeconds,
                HeroDeathHoldSeconds = heroDeathHoldSeconds,
                DamagePunchScale = damagePunchScale,
                DamagePunchDuration = damagePunchDuration,
                DamagePunchVibrato = damagePunchVibrato,
                DamagePunchElasticity = damagePunchElasticity,
                DamageShrinkDuration = damageShrinkDuration,
                SyncHpAsVerticalScale = syncHpAsVerticalScale,
                CorruptionIncreaseFeedbackRoot = corruptionIncreaseFeedbackRoot,
                CorruptionPulseScale = corruptionPulseScale,
                CorruptionPulseDuration = corruptionPulseDuration,
                CorruptionPulseVibrato = corruptionPulseVibrato,
                CorruptionPulseElasticity = corruptionPulseElasticity,
            };

        private CombatSceneUnitVisualBinderSettings BuildSceneUnitVisualBinderSettings() =>
            new()
            {
                AllyVisualRoots = allyVisualRoots,
                EnemyVisualRoots = enemyVisualRoots,
                SpawnEnemyModelsFromCatalog = spawnEnemyModelsFromCatalog,
                EnemyVisualSpawnCatalog = CombatCatalogLocator.ResolveEnemyVisualSpawnCatalog(enemyVisualSpawnCatalog),
                HorseBossVisualDefinition = CombatCatalogLocator.ResolveHorseBossVisualDefinition(horseBossVisualDefinition),
                AllyCharacterStatCatalog = CombatCatalogLocator.ResolveAllyCharacterStatCatalog(allyCharacterStatCatalog),
                EnemyCharacterStatCatalog = CombatCatalogLocator.ResolveEnemyCharacterStatCatalog(enemyCharacterStatCatalog),
                LogContext = this,
            };

        /// <summary>
        /// Repõe catálogos ausentes e recria o binder visual com referências actuais.
        /// </summary>
        public void EnsureCombatCatalogReferences()
        {
            allyCharacterStatCatalog = CombatCatalogLocator.ResolveAllyCharacterStatCatalog(allyCharacterStatCatalog);
            enemyCharacterStatCatalog = CombatCatalogLocator.ResolveEnemyCharacterStatCatalog(enemyCharacterStatCatalog);
            enemyVisualSpawnCatalog = CombatCatalogLocator.ResolveEnemyVisualSpawnCatalog(enemyVisualSpawnCatalog);
            horseBossVisualDefinition = CombatCatalogLocator.ResolveHorseBossVisualDefinition(horseBossVisualDefinition);

            if (enemyVisualSpawnCatalog != null)
            {
                spawnEnemyModelsFromCatalog = true;
            }
        }

        private void RefreshSceneUnitVisualBinder()
        {
            EnsureCollaboratorsCreated();
            _sceneUnitVisualBinder = new CombatSceneUnitVisualBinder(
                _runtime,
                _unitVisualSynchronizer,
                BuildSceneUnitVisualBinderSettings());
        }

        /// <summary>
        /// Chamado pelo bootstrap ao entrar na CombatScene vinda do Overworld rework.
        /// </summary>
        public void RefreshSceneUnitVisualBinderForRuntimeBootstrap()
        {
            EnsureCombatCatalogReferences();
            RefreshSceneUnitVisualBinder();
        }

        private IEnumerator ApplySaveToBattleStateAndStartCombatRoutine(
            IReadOnlyList<string> partyCharacterNames,
            IReadOnlyList<CharacterSkillTreesDefinition> skillTreesList,
            PlayerProgressionService progression,
            IReadOnlyDictionary<string, PassiveDefinition> passives)
        {
            CombatOverworldFlowDiagnostics.LogPhase(
                "CombatPrototypeController coroutine",
                "LoadExplorationSaveForCombatStartAsync",
                this);

            var loadContext = ExplorationLoadContext.EnsureRuntimeInstance(allyCharacterStatCatalog);
            var loadSaveTask = loadContext.LoadExplorationSaveForCombatStartAsync();

            while (!loadSaveTask.IsCompleted)
            {
                yield return null;
            }

            if (loadSaveTask.IsFaulted)
            {
                CombatOverworldFlowDiagnostics.LogError(
                    "CombatPrototypeController coroutine",
                    $"LoadExplorationSaveForCombatStartAsync: {loadSaveTask.Exception?.GetBaseException().Message}",
                    this);
            }

            CombatOverworldFlowDiagnostics.LogPhase(
                "CombatPrototypeController coroutine",
                "SeedBattleFromExploration",
                this);

            CombatExplorationBridge.Instance?.SeedBattleFromExploration(_runtime.State);
            ApplyCombatItemBonusesFromLedger(partyCharacterNames);

            partyCharacterNames = CombatPartyResolver.GetCombatAllyCharacterNames();
            ApplyCharacterStatsFromCatalog(partyCharacterNames, applyHealth: false);

            ApplyPerAllyLoadoutsAndProgression(
                partyCharacterNames,
                skillTreesList,
                progression,
                passives);

            EnsureCombatCatalogReferences();
            RefreshSceneUnitVisualBinder();

            CombatOverworldFlowDiagnostics.LogPhase(
                "CombatPrototypeController coroutine",
                $"TryBindSceneViewsToBattle (allyCatalog={(allyCharacterStatCatalog != null ? allyCharacterStatCatalog.name : "null")}, " +
                $"enemyCatalog={(enemyVisualSpawnCatalog != null ? enemyVisualSpawnCatalog.name : "null")})",
                this);

            if (!_sceneUnitVisualBinder.TryBindSceneViewsToBattle())
            {
                CombatOverworldFlowDiagnostics.LogError(
                    "CombatPrototypeController coroutine",
                    "TryBindSceneViewsToBattle falhou — placeholders",
                    this);
                enabled = false;
                yield break;
            }

            CombatOverworldFlowDiagnostics.LogPhase(
                "CombatPrototypeController coroutine",
                "bind OK — EmitBattleStarted",
                this);

            IsSceneReady = true;
            while (SceneTransitionHandler.IsTransitioning)
                yield return null;

            ApplyGameplayCheatPreferences(
                GameplaySettingsService.InfiniteAllyHealthEnabled,
                GameplaySettingsService.DoubleAllyDamageEnabled);
            _runtime.Simulator.EmitBattleStarted(_runtime.State);
            _battleOutcomeMonitor.Begin(_runtime.State, _runtime.EventCollector, EndBattle);
            EnsurePhaseGHudPresenters();
            ApplyDebugInitiativeOverrides();
            if (_runtime.State.Initiative != null)
            {
                _sessionHub?.RaiseBattleInitiativeResolved(_runtime.State.Initiative.FirstActingSide);
            }

            // Stats de combate escritos na iniciativa deslocam o HP atual; reaplica o HP salvo do overworld.
            CombatExplorationBridge.Instance?.ReapplyCombatStartHitPoints(_runtime.State);

            // Depois da iniciativa: CombatCharacterStatsRuntime reescreve os stats nesse evento.
            CombatConsumableItems.ApplyPendingItems(_runtime.State);

            _turnAdvanceDriver.BeginRound(_runtime);
            _isBattleReady = true;
            _sessionHub?.RaiseCombatSessionReadyForUi(this);

            CombatOverworldFlowDiagnostics.LogPhase(
                "CombatPrototypeController coroutine",
                "IsBattleSessionReady=true — combate pronto",
                this);
        }

        private void Update()
        {
            if (!_isBattleReady || SceneTransitionHandler.IsTransitioning || _runtime.BattleEnded || _runtime.State == null
                || PauseTimeController.IsPaused)
            {
                ConsumeFrameInputFlags();
                return;
            }

            // Batalha decidida: ninguém mais age. Sem isto o loop abaixo nunca termina na vitória (aliados vivos
            // não podem preparar turno) e repete a ronda inimiga para sempre se a party já começar morta.
            if (_runtime.State.IsFinished)
            {
                EndBattle();
            }

            while (!_runtime.State.IsFinished && !_runtime.BattleEnded && !_runtime.NeedsPlayerInput && !_runtime.PresentationBusy && !_isWaitingForEnemyRoundPause)
            {
                if (_runtime.ActorIndex >= _runtime.RoundOrder.Count)
                {
                    _turnAdvanceDriver.BeginRound(_runtime);
                }

                if (_runtime.RoundOrder.Count == 0 || TryBeginEnemyRoundPause())
                {
                    break;
                }

                if (!_turnAdvanceDriver.TryAdvanceCombatStep(_runtime, _turnAdvanceCallbacks))
                {
                    break;
                }
            }

            _playerTargetSelection.TryDeselectSkillBarWithRightButton(_rightClickPressedThisFrame);
            _playerTargetSelection.PickTargetFromMouse(
                _leftClickPressedThisFrame,
                _pointerScreenPosition,
                _hasPointerScreenPosition);
            _unitVisualSynchronizer.SyncUnitVisuals(
                _runtime.UnitVisualRootsByCombatantId,
                _runtime.FindCombatantById,
                enemyDeathClipMarginSeconds,
                syncHpAsVerticalScale,
                _runtime.DamageFeedbackBusy,
                _runtime.DeathPresentationPending);
            ConsumeFrameInputFlags();
        }

        private bool TryBeginEnemyRoundPause()
        {
            var actor = _runtime.RoundOrder[_runtime.ActorIndex];
            if (actor.Health.IsDead || actor.Position.Side != Side.Enemies ||
                _runtime.AnnouncedRoundSide == Side.Enemies)
            {
                return false;
            }

            _runtime.AnnouncedRoundSide = Side.Enemies;
            _enemyRoundPauseCoroutine = StartCoroutine(WaitBeforeEnemyRound());
            _sessionHub?.RaiseCombatRoundSideBegan(Side.Enemies);
            return true;
        }

        private IEnumerator WaitBeforeEnemyRound()
        {
            _isWaitingForEnemyRoundPause = true;
            var mainCamera = Camera.main;
            var brain = mainCamera != null ? mainCamera.GetComponent<CinemachineBrain>() : null;
            if (_wideBattleCamera == null)
            {
                foreach (var camera in FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
                {
                    if (string.Equals(camera.name, "WideBattle_CinemachineCamera", StringComparison.OrdinalIgnoreCase))
                    {
                        _wideBattleCamera = camera;
                        break;
                    }
                }
            }

            _sessionHub?.RaiseCinemachineFocusEnded();
            yield return new WaitForSeconds(Mathf.Max(0f, _pauseBeforeEnemyRoundSeconds));
            while (brain != null && brain.isActiveAndEnabled &&
                   (brain.IsBlending || (_wideBattleCamera != null && _wideBattleCamera.isActiveAndEnabled &&
                                         !ReferenceEquals(brain.ActiveVirtualCamera, _wideBattleCamera))))
            {
                yield return null;
            }

            _isWaitingForEnemyRoundPause = false;
            _enemyRoundPauseCoroutine = null;
        }

        private void CancelEnemyRoundPause()
        {
            if (_enemyRoundPauseCoroutine != null)
            {
                StopCoroutine(_enemyRoundPauseCoroutine);
                _enemyRoundPauseCoroutine = null;
            }

            _isWaitingForEnemyRoundPause = false;
        }

        private bool _battleOutcomePending;

        private void EndBattle()
        {
            CancelEnemyRoundPause();
            if (_runtime.BattleEnded || _battleOutcomePending)
            {
                return;
            }

            _battleOutcomePending = true;
            StartCoroutine(EndBattleWhenPresentationSettlesRoutine());
        }

        private IEnumerator EndBattleWhenPresentationSettlesRoutine()
        {
            // Wait for the last action/death presentation to finish and for the camera to return.
            var presentationWaitSeconds = 0f;
            while (_runtime != null && (_runtime.PresentationBusy || _runtime.DeathPresentationPending.Count > 0))
            {
                if (presentationWaitSeconds >= MaxOutcomePresentationSeconds)
                {
                    Debug.LogWarning("[Combat] Apresentação final não terminou a tempo — mostrando o resultado mesmo assim.", this);
                    break;
                }

                presentationWaitSeconds += PauseTimeController.IsPaused ? 0f : Time.unscaledDeltaTime;
                yield return null;
            }

            _sessionHub?.RaiseCinemachineFocusEnded();
            var brain = Camera.main != null ? Camera.main.GetComponent<CinemachineBrain>() : null;
            var wideBattleCamera = ResolveWideBattleCamera();
            var cameraReturnDeadline = Time.unscaledTime + MaxOutcomeCameraReturnSeconds;
            while (Time.unscaledTime < cameraReturnDeadline && brain != null && brain.isActiveAndEnabled &&
                   (brain.IsBlending || (wideBattleCamera != null && wideBattleCamera.isActiveAndEnabled &&
                                         !ReferenceEquals(brain.ActiveVirtualCamera, wideBattleCamera))))
            {
                yield return null;
            }

            _battleOutcomePending = false;

            if (_runtime == null || _runtime.BattleEnded)
            {
                yield break;
            }

            _battleOutcomeMonitor.End();
            _battleOutcomePresenter.EndBattle(
                _debugCheats.ClearAllCombatCheats,
                () => _playerTargetSelection?.ClearSkillBarSelection());
        }

        private CinemachineCamera ResolveWideBattleCamera()
        {
            if (_wideBattleCamera != null)
            {
                return _wideBattleCamera;
            }

            foreach (var camera in FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
            {
                if (string.Equals(camera.name, "WideBattle_CinemachineCamera", StringComparison.OrdinalIgnoreCase))
                {
                    _wideBattleCamera = camera;
                    return _wideBattleCamera;
                }
            }

            return null;
        }

        private void SubscribeToInputEvents()
        {
            if (InputManager.Instance == null)
            {
                return;
            }

            InputManager.Instance.OnPointerPositionChanged += OnPointerPositionChanged;
            InputManager.Instance.OnLeftClickPressed += OnLeftClickPressed;
            InputManager.Instance.OnRightClickPressed += OnRightClickPressed;
            InputManager.Instance.OnCombatCheatKillAllEnemiesPressed += OnCombatCheatKillAllEnemiesPressed;
            InputManager.Instance.OnCombatCheatKillAllAlliesPressed += OnCombatCheatKillAllAlliesPressed;
            InputManager.Instance.OnCombatCheatInfiniteAllyHealthPressed += OnCombatCheatInfiniteAllyHealthPressed;
            InputManager.Instance.OnCombatCheatDoubleAllyDamagePressed += OnCombatCheatDoubleAllyDamagePressed;
            InputManager.Instance.OnCombatCheatInstakillHoveredPressed += OnCombatCheatInstakillHoveredPressed;
        }

        private void UnsubscribeFromInputEvents()
        {
            if (InputManager.Instance == null)
            {
                return;
            }

            InputManager.Instance.OnPointerPositionChanged -= OnPointerPositionChanged;
            InputManager.Instance.OnLeftClickPressed -= OnLeftClickPressed;
            InputManager.Instance.OnRightClickPressed -= OnRightClickPressed;
            InputManager.Instance.OnCombatCheatKillAllEnemiesPressed -= OnCombatCheatKillAllEnemiesPressed;
            InputManager.Instance.OnCombatCheatKillAllAlliesPressed -= OnCombatCheatKillAllAlliesPressed;
            InputManager.Instance.OnCombatCheatInfiniteAllyHealthPressed -= OnCombatCheatInfiniteAllyHealthPressed;
            InputManager.Instance.OnCombatCheatDoubleAllyDamagePressed -= OnCombatCheatDoubleAllyDamagePressed;
            InputManager.Instance.OnCombatCheatInstakillHoveredPressed -= OnCombatCheatInstakillHoveredPressed;
        }

        private void OnPointerPositionChanged(Vector2 pointerScreenPosition)
        {
            _pointerScreenPosition = pointerScreenPosition;
            _hasPointerScreenPosition = true;
        }

        private void OnLeftClickPressed()
        {
            if (!PauseTimeController.IsPaused)
            {
                _leftClickPressedThisFrame = true;
            }
        }

        private void OnRightClickPressed()
        {
            if (!PauseTimeController.IsPaused)
            {
                _rightClickPressedThisFrame = true;
            }
        }
        private void OnCombatCheatKillAllEnemiesPressed() => DebugKillAllEnemiesInstantly();
        private void OnCombatCheatKillAllAlliesPressed() => DebugKillAllAlliesInstantly();
        private void OnCombatCheatInfiniteAllyHealthPressed() => _debugCheats?.ToggleInfiniteAllyHealthCheat();
        private void OnCombatCheatDoubleAllyDamagePressed() => _debugCheats?.ToggleDoubleAllyDamageCheat();

        private void OnCombatCheatInstakillHoveredPressed()
        {
            if (!GameplaySettingsService.InstakillHoveredCheatEnabled
                || _debugCheats == null || _pointerRaycast == null || PauseTimeController.IsPaused)
            {
                return;
            }

            if (!_pointerRaycast.TryRaycastCombatCapsuleTagFromInputManager(out var capsuleTag))
            {
                Debug.Log("Cheat I ignorado: nenhuma entidade sob o cursor.");
                return;
            }

            var target = FindCombatantById(capsuleTag.combatantId);
            if (_debugCheats.DebugKillCombatantInstantly(
                    target,
                    () => _playerTargetSelection?.ClearSkillBarSelection()))
            {
                if (_instakillFocusRoutine != null)
                {
                    StopCoroutine(_instakillFocusRoutine);
                }

                _instakillFocusRoutine = StartCoroutine(InstakillCameraFocusRoutine(target));
            }
        }

        private Coroutine _instakillFocusRoutine;

        // Mesmo zoom do Action Shot: foca a vítima do cheat I durante a animação de morte e volta ao plano geral.
        private IEnumerator InstakillCameraFocusRoutine(Combatant target)
        {
            if (_sessionHub == null
                || !_runtime.UnitVisualRootsByCombatantId.TryGetValue(target.Identity.Id, out var visualRoot)
                || visualRoot == null)
            {
                _instakillFocusRoutine = null;
                yield break;
            }

            _sessionHub.RaiseActionShotActorFocus(visualRoot, target.Identity.Faction == Faction.Enemy);

            var holdSeconds = 1f;
            if (_unitVisualSynchronizer.TryGetAnimationController(target.Identity.Id, out var animationController))
            {
                holdSeconds = Mathf.Max(
                    holdSeconds,
                    animationController.ComputeDeathVisualSequenceTotalSeconds(enemyDeathClipMarginSeconds));
            }

            yield return new WaitForSeconds(holdSeconds);
            _sessionHub.RaiseCinemachineFocusEnded();
            _instakillFocusRoutine = null;
        }

        private void ConsumeFrameInputFlags()
        {
            _leftClickPressedThisFrame = false;
            _rightClickPressedThisFrame = false;
        }

        private void ApplyDebugInitiativeOverrides()
        {
            if (!forceAlliesInitiativeFirst || _runtime.State?.Initiative is null)
            {
                return;
            }

            var rolledInitiative = _runtime.State.Initiative;
            _runtime.State.Initiative = new BattleInitiativeSnapshot
            {
                FirstActingSide = Side.Allies,
                AllyTeamTotal = rolledInitiative.AllyTeamTotal,
                EnemyTeamTotal = rolledInitiative.EnemyTeamTotal,
                RollsByCombatantId = rolledInitiative.RollsByCombatantId,
            };

            if (logEventsToConsole)
            {
                Debug.Log(
                    $"Debug: iniciativa forçada para aliados " +
                    $"(rolagem original: aliados {rolledInitiative.AllyTeamTotal} vs inimigos {rolledInitiative.EnemyTeamTotal}, " +
                    $"vencedor seria {rolledInitiative.FirstActingSide}).");
            }
        }

        private void PublishPlayerSkillHelpForAlly(Combatant ally, int allyIndex)
        {
            if (ally == null)
            {
                return;
            }

            var text = CombatSkillBarDebug.BuildHotbarPanelText(
                ally,
                allyIndex,
                _runtime.State,
                _runtime.Simulator,
                _runtime.SelectedEnemyTarget);
            _sessionHub?.RaisePlayerSkillHelpText(text);
        }

        private int FindAllyIndex(Combatant ally)
        {
            for (var allySearchIndex = 0; allySearchIndex < _runtime.State.Allies.Count; allySearchIndex++)
            {
                if (ReferenceEquals(_runtime.State.Allies[allySearchIndex], ally))
                {
                    return allySearchIndex;
                }
            }

            return 0;
        }

        private void ProcessTurnStartCombatEvents(int turnEventStartIndex)
        {
            if (_runtime.EventCollector == null || _runtime.State == null ||
                turnEventStartIndex >= _runtime.EventCollector.Events.Count)
            {
                return;
            }

            var turnEvents = _runtime.EventCollector.Events.GetRange(
                turnEventStartIndex,
                _runtime.EventCollector.Events.Count - turnEventStartIndex);
            var narrativeLines = new List<string>();
            foreach (var combatEvent in turnEvents)
            {
                if (combatEvent.EventType == BattleEventType.CombatantSpawned)
                {
                    _sceneUnitVisualBinder.TrySpawnSummonedEnemyVisual(combatEvent);
                    var summonLine = PlayerFacingText.FormatCombatantSpawnedLine(_runtime.State, combatEvent);
                    if (!string.IsNullOrEmpty(summonLine))
                    {
                        narrativeLines.Add(summonLine);
                    }
                }
            }

            if (narrativeLines.Count > 0)
            {
                _sessionHub?.RaiseNarrativeLines(narrativeLines);
            }

            if (logEventsToConsole && _runtime.EventCollector.Events.Count > 0)
            {
                var lastEvent = _runtime.EventCollector.Events[^1];
                Debug.Log(
                    $"[Combat] {lastEvent.EventType} turn={lastEvent.Turn} actor={lastEvent.ActorId} " +
                    $"target={lastEvent.TargetId} skill={lastEvent.SkillId} dmg={lastEvent.DamageAmount}");
            }
        }

        private void ApplyCharacterStatsFromCatalog(
            IReadOnlyList<string> partyCharacterNames,
            bool applyHealth = true)
        {
            if (allyCharacterStatCatalog == null || _runtime.State == null)
            {
                return;
            }

            partyCharacterNames ??= CombatPartyResolver.GetCombatAllyCharacterNames();

            for (var allyIndex = 0; allyIndex < _runtime.State.Allies.Count && allyIndex < partyCharacterNames.Count; allyIndex++)
            {
                var characterName = partyCharacterNames[allyIndex];
                var ally = _runtime.State.Allies[allyIndex];
                var partyLeaderCharacterName = CombatPartyResolver.GetCombatPartyLeaderCharacterName();
                ally.PartyRole = CombatPartyRoleRules.FromOverworldPartyNames(characterName, partyLeaderCharacterName);

                if (!allyCharacterStatCatalog.TryGetDefinition(characterName, out var allyCharacterStatDefinition))
                {
                    continue;
                }

                allyCharacterStatDefinition.ApplyToCombatant(
                    ally,
                    preserveCurrentHitPoints: false,
                    applyHealth: applyHealth);

                var existingIdentity = ally.Identity;
                ally.Identity = new IdentityComponent
                {
                    Id = existingIdentity.Id,
                    DisplayName = characterName,
                    Faction = existingIdentity.Faction,
                    Tags = existingIdentity.Tags,
                };

                if (ally.Position != null)
                {
                    ally.Position.FrontRank = allyIndex + 1;
                }
            }
        }

        private void ApplyCombatItemBonusesFromLedger(IReadOnlyList<string> partyCharacterNames)
        {
            if (_runtime.State == null || allyCharacterStatCatalog == null)
            {
                return;
            }

            var ledger = CombatItemBonusPersistentStore.Load();
            var itemsById = CombatItemRuntimeService.LoadItemsById();
            partyCharacterNames ??= CombatPartyResolver.GetCombatAllyCharacterNames();

            for (var allyIndex = 0; allyIndex < _runtime.State.Allies.Count && allyIndex < partyCharacterNames.Count; allyIndex++)
            {
                var characterName = partyCharacterNames[allyIndex];
                var ally = _runtime.State.Allies[allyIndex];
                if (!allyCharacterStatCatalog.TryGetDefinition(characterName, out var allyCharacterStatDefinition))
                {
                    continue;
                }

                var progressionCharacterId = !string.IsNullOrWhiteSpace(allyCharacterStatDefinition.ProgressionCharacterId)
                    ? allyCharacterStatDefinition.ProgressionCharacterId
                    : ResolveProgressionCharacterId(characterName);
                if (string.IsNullOrWhiteSpace(progressionCharacterId))
                {
                    continue;
                }

                var baseline = new CombatantBaseStatSnapshot
                {
                    MaxHp = allyCharacterStatDefinition.MaxHitPoints,
                    DefenseChance = allyCharacterStatDefinition.DefenseChance,
                    CritChance = allyCharacterStatDefinition.CritChance,
                    Speed = ally.Stats.Speed,
                    Accuracy = ally.Stats.Accuracy,
                };
                var modified = ledger.ComputeModifiedStats(progressionCharacterId, baseline, itemsById);
                CombatItemStatApplier.WriteStatsToCombatant(ally, ally.Health.MaxHp, modified);
            }
        }

        private void ApplyPerAllyLoadoutsAndProgression(
            IReadOnlyList<string> partyCharacterNames,
            IReadOnlyList<CharacterSkillTreesDefinition> skillTreesList,
            PlayerProgressionService progression,
            IReadOnlyDictionary<string, PassiveDefinition> passivesById)
        {
            if (_runtime.State == null || partyCharacterNames == null)
            {
                return;
            }

            for (var allyIndex = 0; allyIndex < _runtime.State.Allies.Count && allyIndex < partyCharacterNames.Count; allyIndex++)
            {
                var characterName = partyCharacterNames[allyIndex];
                var ally = _runtime.State.Allies[allyIndex];
                var progressionCharacterId = ResolveProgressionCharacterId(characterName);
                var innateSkillIds = ResolveInnateSkillIds(progressionCharacterId);
                List<string> allySkillIds;

                IReadOnlyDictionary<string, bool> unlockedForBattle =
                    new Dictionary<string, bool>(StringComparer.Ordinal);

                if (!string.IsNullOrWhiteSpace(progressionCharacterId))
                {
                    var characterTrees = SkillTreeLookup.FindCharacterTrees(skillTreesList, progressionCharacterId);
                    if (characterTrees != null && progression != null)
                    {
                        unlockedForBattle = progression.GetUnlockedNodesForCharacter(progressionCharacterId);
                        allySkillIds = SkillTreeLookup.BuildPlayerSkillLoadout(
                            characterTrees,
                            unlockedForBattle,
                            innateSkillIds);
                        var pointsSpent = SkillTreeLookup.SumUnlockedNodeCosts(characterTrees, unlockedForBattle);
                        ApplyLoadoutAndProgressionToAlly(
                            ally,
                            allySkillIds,
                            unlockedForBattle,
                            pointsSpent,
                            progressionCharacterId,
                            passivesById);
                        continue;
                    }

                    if (characterTrees != null)
                    {
                        allySkillIds = SkillTreeLookup.BuildPlayerSkillLoadout(
                            characterTrees,
                            unlockedForBattle,
                            innateSkillIds);
                        ApplyLoadoutAndProgressionToAlly(
                            ally,
                            allySkillIds,
                            unlockedForBattle,
                            pointsSpent: 0,
                            progressionCharacterId,
                            passivesById);
                        continue;
                    }
                }

                allySkillIds = innateSkillIds.Count > 0
                    ? innateSkillIds.ToList()
                    : BattleFactory.DefaultAllySkillIds.ToList();
                ApplyLoadoutAndProgressionToAlly(
                    ally,
                    allySkillIds,
                    unlockedForBattle,
                    pointsSpent: 0,
                    progressionCharacterId,
                    passivesById);
            }

            if (_devUnlockAllPassives && passivesById != null)
            {
                BattleFactory.UnlockAllPassivesFromCatalog(_runtime.State, passivesById);
            }
        }

        private static void ApplyLoadoutAndProgressionToAlly(
            Combatant ally,
            IReadOnlyList<string> allySkillIds,
            IReadOnlyDictionary<string, bool> unlockedForBattle,
            int pointsSpent,
            string progressionCharacterId,
            IReadOnlyDictionary<string, PassiveDefinition> passivesById)
        {
            ally.SkillLoadout.Skills.Clear();
            if (allySkillIds != null)
            {
                foreach (var skillId in allySkillIds)
                {
                    if (!string.IsNullOrWhiteSpace(skillId))
                    {
                        ally.SkillLoadout.Skills.Add(skillId);
                    }
                }
            }

            ally.Progression.UnlockedNodes.Clear();
            foreach (var nodeIdAndUnlocked in unlockedForBattle)
            {
                ally.Progression.UnlockedNodes[nodeIdAndUnlocked.Key] = nodeIdAndUnlocked.Value;
            }

            BattleFactory.UnlockAlwaysOnKitPassives(ally, progressionCharacterId, passivesById);
            ally.Progression.SpentPoints = pointsSpent;
        }

        private string ResolveProgressionCharacterId(string characterName)
        {
            if (allyCharacterStatCatalog != null &&
                allyCharacterStatCatalog.TryGetDefinition(characterName, out var allyCharacterStatDefinition) &&
                !string.IsNullOrWhiteSpace(allyCharacterStatDefinition.ProgressionCharacterId))
            {
                return allyCharacterStatDefinition.ProgressionCharacterId;
            }

            return null;
        }

        private static IReadOnlyList<string> ResolveInnateSkillIds(string progressionCharacterId) =>
            BattleFactory.ResolveInnateSkillIds(progressionCharacterId);
    }
}
