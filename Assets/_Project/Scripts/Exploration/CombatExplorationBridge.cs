using System;
using System.Collections.Generic;
using Erumperem.Combat;
using Game.Core.Domain;
using Game.Core.Models;
using Services.DebugUtilities;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Coordena save/load de exploração com entradas e saídas de combate:
/// posição, HP dos heróis e corrupção.
/// </summary>
public sealed class CombatExplorationBridge : MonoBehaviour
{
    private const float CombatReentryBlockSeconds = 3f;
    private const float HorseBossCombatReentryBlockSeconds = 3f;
    // enemy_2 é o slot mais à direita na CombatScene (maior z no CombatSceneCore).
    private const int HorseBossRightmostEnemySlotIndex = 1;
    private const float PostCombatMonsterSpawnBlockSeconds = 3f;
    private const float ExplorationSceneCombatContactActivationDelaySeconds = 3f;
    private const float VictoryReturnSeparationFromCombatEntry = 6f;
    private const int DefaultCombatEnemyRosterSize = 4;

    public static CombatExplorationBridge Instance { get; private set; }

    public static bool IsCombatReentryBlocked =>
        Instance != null && Time.time < Instance._combatReentryBlockedUntil;

    /// <summary>Bloqueia reentrada no Horse Boss no overworld durante 10s após sair do combate dele.</summary>
    public static bool IsHorseBossCombatReentryBlocked =>
        Time.time < _staticHorseBossCombatReentryBlockedUntil
        || (Instance != null && Time.time < Instance._horseBossCombatReentryBlockedUntil);

    /// <summary>Bloqueia spawn de inimigos no overworld durante alguns segundos após o combate.</summary>
    public static bool IsMonsterSpawnBlocked =>
        Instance != null && Time.time < Instance._monsterSpawnBlockedUntil;

    /// <summary>Bloqueia contatos de combate logo após carregar o overworld.</summary>
    public static bool AreExplorationCombatContactsBlocked =>
        Instance != null && Time.time < Instance._explorationCombatContactsBlockedUntil;

    /// <summary>
    /// Após combate iniciado por contacto estático, bloqueia reentrada até o jogador sair da zona.
    /// Persiste entre reloads de cena (DontDestroyOnLoad).
    /// </summary>
    public static bool RequiresCombatEntryZoneClearance =>
        Instance != null && Instance._requiresCombatEntryZoneClearance;

    private bool _hasPendingCombatReturn;
    private bool _lastBattleAlliesWon;
    private bool _lastCombatWasFromStaticContact;
    private bool _enteredCombatFromHorseBoss;
    private bool _requiresCombatEntryZoneClearance;
    private BattleState _lastBattleState;
    private float _combatReentryBlockedUntil;
    private float _horseBossCombatReentryBlockedUntil;
    private float _monsterSpawnBlockedUntil;
    private float _explorationCombatContactsBlockedUntil;
    private bool _hasLastCombatEntryPosition;
    private Vector3 _lastCombatEntryWorldPosition;
    private IReadOnlyList<string> _pendingCombatAllyCharacterNames;
    private int _pendingHorseBossEnemySlotIndex = -1;
    private string _explorationSceneNameAtCombatEntry;
    private bool _combatEntryPrepareCompleted;
    private readonly Dictionary<string, int> _seededStartHitPointsByCharacter =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    private static bool _hasStaticPendingHorseBossEncounter;
    private static int _staticPendingHorseBossEnemySlotIndex = -1;
    private static float _staticHorseBossCombatReentryBlockedUntil;
    private static bool _staticEnteredCombatFromHorseBoss;
    private static IReadOnlyList<string> _cachedPendingCombatAllyCharacterNames;
    private static string _staticPendingHorseBossInstanceId;

    /// <summary>Boss do overworld a spawnar (engine id: mutated_steed, chimera, ankoku_matsuda).</summary>
    public const string DefaultBossArchetypeId = "mutated_steed";

    private static string _staticPendingBossArchetypeId = DefaultBossArchetypeId;

    /// <summary>Lê e repõe o arquétipo de boss registado pelo contacto do overworld.</summary>
    public static string ConsumePendingBossArchetypeId()
    {
        var bossArchetypeId = ResolveBossArchetypeId(_staticPendingBossArchetypeId);
        _staticPendingBossArchetypeId = DefaultBossArchetypeId;
        return bossArchetypeId;
    }

    /// <summary>Blank ids fall back to the default boss; others are trimmed.</summary>
    private static string ResolveBossArchetypeId(string bossArchetypeId) =>
        string.IsNullOrWhiteSpace(bossArchetypeId) ? DefaultBossArchetypeId : bossArchetypeId.Trim();
    private static readonly HashSet<string> DefeatedHorseBossInstanceIds = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Indica se a instância de Horse Boss do overworld já foi derrotada nesta sessão.</summary>
    public static bool IsHorseBossInstanceDefeated(string horseBossInstanceId) =>
        !string.IsNullOrEmpty(horseBossInstanceId) && DefeatedHorseBossInstanceIds.Contains(horseBossInstanceId);

    /// <summary>Esquece bosses derrotados e combates pendentes da sessão (New Game / Reset Save).</summary>
    public static void ResetSessionState()
    {
        DefeatedHorseBossInstanceIds.Clear();
        ForgetBossEncounter();
        ClearPendingHorseBossEncounter();
        _staticPendingBossArchetypeId = DefaultBossArchetypeId;
        _staticHorseBossCombatReentryBlockedUntil = 0f;
        _cachedPendingCombatAllyCharacterNames = null;

        if (Instance != null)
        {
            Instance.ClearPendingReturn();
            Instance._combatEntryPrepareCompleted = false;
            Instance._requiresCombatEntryZoneClearance = false;
            Instance._lastCombatWasFromStaticContact = false;
            Instance._seededStartHitPointsByCharacter.Clear();
        }
    }

    private static void ForgetBossEncounter()
    {
        _staticPendingHorseBossInstanceId = null;
        _staticEnteredCombatFromHorseBoss = false;
        if (Instance != null)
        {
            Instance._enteredCombatFromHorseBoss = false;
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        if ((_pendingCombatAllyCharacterNames == null || _pendingCombatAllyCharacterNames.Count == 0)
            && _cachedPendingCombatAllyCharacterNames != null
            && _cachedPendingCombatAllyCharacterNames.Count > 0)
        {
            _pendingCombatAllyCharacterNames = _cachedPendingCombatAllyCharacterNames;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>Party [Main, Companion] capturada ao entrar em combate (autoritativa na cena de combate).</summary>
    public IReadOnlyList<string> TryGetPendingCombatAllyCharacterNames() =>
        _pendingCombatAllyCharacterNames ?? _cachedPendingCombatAllyCharacterNames;

    /// <summary>
    /// Evita segunda captura/party quando <see cref="NotifyEnteringCombat"/> é chamado
    /// duas vezes ainda na cena de exploração (ex.: orchestrator + load antigo no Inspector).
    /// </summary>
    public static bool TrySkipDuplicateCombatEntryPrepare()
    {
        if (Instance == null || !Instance._combatEntryPrepareCompleted)
        {
            return false;
        }

        var loadContext = ExplorationLoadContext.Instance;
        if (loadContext == null || loadContext.SnapshotCountForCombatEntry <= 0)
        {
            return false;
        }

        if (Instance._pendingCombatAllyCharacterNames == null
            || Instance._pendingCombatAllyCharacterNames.Count == 0)
        {
            return false;
        }

        var activeSceneName = SceneManager.GetActiveScene().name;
        if (!ExplorationSceneNames.IsOverworldExplorationScene(activeSceneName))
        {
            return false;
        }

        LoggerService.PrintLogMessage(LogLevel.Debug,
            "[COMBAT-BRIDGE] Prepare de combate ignorado — entrada já capturada nesta sessão.",
            LogCategory.Player);
        return true;
    }

    public void BlockExplorationCombatContactsAfterSceneLoad()
    {
        _explorationCombatContactsBlockedUntil = Mathf.Max(
            _explorationCombatContactsBlockedUntil,
            Time.time + ExplorationSceneCombatContactActivationDelaySeconds);

        LoggerService.PrintLogMessage(LogLevel.Debug,
            $"[COMBAT-BRIDGE] Contatos de combate bloqueados por " +
            $"{ExplorationSceneCombatContactActivationDelaySeconds:F1}s após load do overworld.",
            LogCategory.Player);
    }

    /// <summary>
    /// Regista encounter Horse Boss vindo do overworld (estático + bridge quando existir).
    /// </summary>
    public static void RegisterHorseBossOverworldEncounter(
        string horseBossInstanceId,
        int enemyRosterSize = DefaultCombatEnemyRosterSize,
        string bossArchetypeId = DefaultBossArchetypeId)
    {
        _staticPendingHorseBossInstanceId = horseBossInstanceId;
        _staticPendingBossArchetypeId = ResolveBossArchetypeId(bossArchetypeId);

        if (Instance != null)
        {
            Instance.NotifyEnteringHorseBossCombat(enemyRosterSize);
            return;
        }

        var clampedRosterSize = Mathf.Max(1, enemyRosterSize);
        var horseBossEnemySlotIndex = HorseBossRightmostEnemySlotIndex;
        RememberPendingHorseBossEncounter(horseBossEnemySlotIndex);
        _staticEnteredCombatFromHorseBoss = true;

        LoggerService.PrintLogMessage(LogLevel.Warning,
            $"[COMBAT-BRIDGE] Encounter Horse Boss registado sem bridge activo — slot enemy_{horseBossEnemySlotIndex + 1}.",
            LogCategory.Player);
    }

    /// <summary>
    /// Combate especial: exactamente um inimigo (slot aleatório 0..roster-1) será o Horse Boss na CombatScene.
    /// </summary>
    public void NotifyEnteringHorseBossCombat(int enemyRosterSize = DefaultCombatEnemyRosterSize)
    {
        var clampedRosterSize = Mathf.Max(1, enemyRosterSize);
        var horseBossEnemySlotIndex = HorseBossRightmostEnemySlotIndex;
        RememberPendingHorseBossEncounter(horseBossEnemySlotIndex);
        _enteredCombatFromHorseBoss = true;
        _staticEnteredCombatFromHorseBoss = true;

        LoggerService.PrintLogMessage(LogLevel.Debug,
            $"[COMBAT-BRIDGE] Encounter Horse Boss: slot inimigo aleatório = enemy_{horseBossEnemySlotIndex + 1}.",
            LogCategory.Player);

        NotifyEnteringCombat();
        NotifyStaticCombatContactTriggered();
    }

    /// <summary>
    /// Lê e limpa o encounter Horse Boss pendente (estático — sobrevive a recriação do bridge em runtime).
    /// </summary>
    public static bool TryConsumePendingHorseBossEncounter(out int enemySlotIndex)
    {
        if (_hasStaticPendingHorseBossEncounter && _staticPendingHorseBossEnemySlotIndex >= 0)
        {
            enemySlotIndex = _staticPendingHorseBossEnemySlotIndex;
            ClearPendingHorseBossEncounter();

            LoggerService.PrintLogMessage(LogLevel.Debug,
                $"[COMBAT-BRIDGE] Encounter Horse Boss consumido na CombatScene: slot enemy_{enemySlotIndex + 1}.",
                LogCategory.Player);
            return true;
        }

        enemySlotIndex = -1;
        if (Instance != null && Instance.TryConsumePendingHorseBossEnemySlotIndex(out enemySlotIndex))
        {
            LoggerService.PrintLogMessage(LogLevel.Debug,
                $"[COMBAT-BRIDGE] Encounter Horse Boss consumido (fallback instância): slot enemy_{enemySlotIndex + 1}.",
                LogCategory.Player);
            return true;
        }

        // Combate normal: se o jogador abandonou uma luta de boss antes, esta vitória não pode contar para aquele boss.
        ForgetBossEncounter();
        return false;
    }

    /// <summary>
    /// Lê e limpa o slot reservado para Horse Boss (só válido na primeira chamada após o contacto no overworld).
    /// </summary>
    public bool TryConsumePendingHorseBossEnemySlotIndex(out int enemySlotIndex)
    {
        enemySlotIndex = _pendingHorseBossEnemySlotIndex;
        if (_pendingHorseBossEnemySlotIndex < 0)
        {
            return false;
        }

        _pendingHorseBossEnemySlotIndex = -1;
        return true;
    }

    private static void RememberPendingHorseBossEncounter(int horseBossEnemySlotIndex)
    {
        _hasStaticPendingHorseBossEncounter = true;
        _staticPendingHorseBossEnemySlotIndex = horseBossEnemySlotIndex;

        if (Instance != null)
        {
            Instance._pendingHorseBossEnemySlotIndex = horseBossEnemySlotIndex;
        }
    }

    private static void ClearPendingHorseBossEncounter()
    {
        _hasStaticPendingHorseBossEncounter = false;
        _staticPendingHorseBossEnemySlotIndex = -1;

        if (Instance != null)
        {
            Instance._pendingHorseBossEnemySlotIndex = -1;
        }
    }

    private static void BlockHorseBossCombatReentry(float blockDurationSeconds)
    {
        var blockedUntil = Time.time + blockDurationSeconds;
        _staticHorseBossCombatReentryBlockedUntil = blockedUntil;

        if (Instance != null)
        {
            Instance._horseBossCombatReentryBlockedUntil = blockedUntil;
        }

        LoggerService.PrintLogMessage(LogLevel.Debug,
            $"[COMBAT-BRIDGE] Horse Boss bloqueado por {blockDurationSeconds:F0}s após combate.",
            LogCategory.Player);
    }

    /// <summary>Chamado imediatamente antes de carregar a cena de combate.</summary>
    public void NotifyEnteringCombat()
    {
        _hasPendingCombatReturn = false;
        _lastBattleState = null;
        _lastBattleAlliesWon = false;
        _hasLastCombatEntryPosition = false;
        // Reseta flags de combate anterior para não contaminar o novo ciclo.
        // _lastCombatWasFromStaticContact é setado DEPOIS por NotifyStaticCombatContactTriggered
        // se aplicável — então é seguro zerar aqui.
        _lastCombatWasFromStaticContact = false;

        if (ExplorationLoadContext.Instance == null)
        {
            LoggerService.PrintLogMessage(LogLevel.Warning,
                "[COMBAT-BRIDGE] ExplorationLoadContext ausente — estado de exploração não salvo.",
                LogCategory.Player);
            _pendingCombatAllyCharacterNames = CombatPartyResolver.NormalizeCombatParty(null);
            return;
        }

        var loadContext = ExplorationLoadContext.Instance;
        var activeSceneName = SceneManager.GetActiveScene().name;
        var canCaptureFromActiveExplorationScene =
            ExplorationSceneNames.IsOverworldExplorationScene(activeSceneName);

        loadContext.ConfigureForExplorationScene(
            ResolveExplorationSceneNameForCombatEntry(loadContext));

        var hasPendingPartyFromEarlierPrepare =
            _pendingCombatAllyCharacterNames != null && _pendingCombatAllyCharacterNames.Count > 0;

        if (canCaptureFromActiveExplorationScene)
        {
            if (!loadContext.CaptureExplorationStateBeforeCombatEntry())
            {
                LoggerService.PrintLogMessage(LogLevel.Warning,
                    "[COMBAT-BRIDGE] Falha ao capturar snapshots antes do combate — tentando party do rework.",
                    LogCategory.Player);
            }
        }
        else if (hasPendingPartyFromEarlierPrepare)
        {
            LoggerService.PrintLogMessage(LogLevel.Debug,
                "[COMBAT-BRIDGE] Captura ignorada — já preparado fora da cena de exploração; " +
                "snapshots/party existentes mantidos.",
                LogCategory.Player);
        }
        else
        {
            LoggerService.PrintLogMessage(LogLevel.Warning,
                "[COMBAT-BRIDGE] Fora da exploração sem party pendente — snapshots anteriores mantidos.",
                LogCategory.Player);
        }

        if (canCaptureFromActiveExplorationScene || !hasPendingPartyFromEarlierPrepare)
        {
            var partyFromSnapshots = loadContext.GetCombatAllyCharacterNamesFromSnapshots();
            if (partyFromSnapshots.Count == 0
                && ReworkExplorationStateAdapter.TryFindReworkController(out var reworkController)
                && ReworkExplorationStateAdapter.TryGetReworkPartyCharacterNames(
                    reworkController,
                    out var mainCharacterName,
                    out var companionCharacterName))
            {
                partyFromSnapshots = CombatPartyResolver.BuildPartyNamesFromSnapshots(
                    new List<PlayableCharacterSnapshot>
                    {
                        new PlayableCharacterSnapshot(
                            mainCharacterName,
                            Vector3.zero,
                            Quaternion.identity,
                            PlayableCharacterState.Main,
                            0f),
                        new PlayableCharacterSnapshot(
                            companionCharacterName,
                            Vector3.zero,
                            Quaternion.identity,
                            PlayableCharacterState.Companion,
                            0f),
                    });
            }

            _pendingCombatAllyCharacterNames = CombatPartyResolver.NormalizeCombatParty(partyFromSnapshots);
        }

        LoggerService.PrintLogMessage(LogLevel.Debug,
            $"[COMBAT-BRIDGE] Party de combate: {string.Join(", ", _pendingCombatAllyCharacterNames)}.",
            LogCategory.Player);

        _explorationSceneNameAtCombatEntry = loadContext.ConfiguredExplorationSceneName;
        RememberCombatEntryPosition(loadContext);

        LoggerService.PrintLogMessage(LogLevel.Debug,
            $"[COMBAT-BRIDGE] Estado de exploração salvo antes do combate (retorno: {_explorationSceneNameAtCombatEntry}).",
            LogCategory.Player);

        CombatOverworldFlowDiagnostics.LogPhase(
            "CombatExplorationBridge.NotifyEnteringCombat",
            $"snapshots={loadContext.SnapshotCountForCombatEntry}, " +
            $"party={string.Join(", ", _pendingCombatAllyCharacterNames ?? Array.Empty<string>())}");

        _cachedPendingCombatAllyCharacterNames = _pendingCombatAllyCharacterNames;
        CombatEntrySnapshotCache.StoreFromExplorationLoadContext(loadContext);

        _combatEntryPrepareCompleted = loadContext.SnapshotCountForCombatEntry > 0
            && _pendingCombatAllyCharacterNames != null
            && _pendingCombatAllyCharacterNames.Count > 0;
    }

    static string ResolveExplorationSceneNameForCombatEntry(ExplorationLoadContext loadContext)
    {
        var activeScene = SceneManager.GetActiveScene();
        if (activeScene.IsValid() && ExplorationSceneNames.IsOverworldExplorationScene(activeScene.name))
        {
            return activeScene.name;
        }

        return loadContext != null ? loadContext.ConfiguredExplorationSceneName : ExplorationSceneNames.LegacyOverworld;
    }

    static bool IsReturnToExplorationSceneName(string targetSceneName)
    {
        if (string.IsNullOrWhiteSpace(targetSceneName))
        {
            return false;
        }

        if (ExplorationSceneNames.IsOverworldExplorationScene(targetSceneName))
        {
            return true;
        }

        return string.Equals(targetSceneName, "Overworld", StringComparison.Ordinal);
    }

    /// <summary>Marca que o combate veio de um inimigo estático — exige sair da zona antes de reentrar.</summary>
    public void NotifyStaticCombatContactTriggered()
    {
        _lastCombatWasFromStaticContact = true;
        _requiresCombatEntryZoneClearance = true;
    }

    /// <summary>Chamado quando o jogador deixa a zona de contacto do inimigo estático.</summary>
    public void NotifyPlayerLeftCombatEntryZone()
    {
        _requiresCombatEntryZoneClearance = false;
    }

    /// <summary>
    /// Aplica HP e corrupção da exploração ao estado de combate recém-criado.
    /// Não cura — copia valores actuais do save de exploração.
    /// </summary>
    public void SeedBattleFromExploration(BattleState battleState)
    {
        if (battleState == null)
        {
            return;
        }

        var loadContext = ExplorationLoadContext.EnsureRuntimeInstance();
        Debug.Log("[Save] SeedBattleFromExploration: a aplicar HP/corrupção do save aos aliados.");

        var savedAllyHealthByCharacter = loadContext.GetSavedHealthByCharacterName();
        if (savedAllyHealthByCharacter.Count == 0)
        {
            Debug.LogWarning(
                "[Save] SeedBattleFromExploration: nenhum snapshot em memória — " +
                "verifica se exploration_save.json existe e foi carregado.");
        }

        var allies = battleState.Allies;
        var combatAllyCharacterNames = CombatPartyResolver.GetCombatAllyCharacterNames();
        var isPartyWiped = IsWholePartyDefeated(combatAllyCharacterNames, savedAllyHealthByCharacter);
        if (isPartyWiped)
        {
            LoggerService.PrintLogMessage(LogLevel.Warning,
                "[COMBAT-BRIDGE] Party inteira salva com 0 HP — combate inicia com HP cheio.",
                LogCategory.Player);
        }

        for (int allyIndex = 0; allyIndex < allies.Count && allyIndex < combatAllyCharacterNames.Count; allyIndex++)
        {
            var characterName = combatAllyCharacterNames[allyIndex];
            if (!savedAllyHealthByCharacter.TryGetValue(characterName, out var allyHealth))
            {
                LoggerService.PrintLogMessage(LogLevel.Warning,
                    $"[COMBAT-BRIDGE] Snapshot de HP ausente para '{characterName}'.",
                    LogCategory.Player);
                continue;
            }

            if (allyHealth.MaxHealth <= 0f)
            {
                LoggerService.PrintLogMessage(LogLevel.Warning,
                    $"[COMBAT-BRIDGE] HP máximo inválido para '{characterName}'.",
                    LogCategory.Player);
                continue;
            }

            var ally = allies[allyIndex];
            var hitPointsBeforeSeed = ally.Health.CurrentHp;
            var maxHitPointsBeforeSeed = ally.Health.MaxHp;

            // O máximo de combate (stats + deltas) já foi escrito pelo catálogo; o overworld só define o atual.
            int maxHitPoints = maxHitPointsBeforeSeed;
            int currentHitPoints = isPartyWiped
                ? maxHitPoints
                : CombatHitPointCarryover.ResolveStartHitPoints(allyHealth.CurrentHealth, maxHitPoints);
            _seededStartHitPointsByCharacter[characterName] = currentHitPoints;

            ally.Health = new HealthComponent
            {
                MaxHp = maxHitPoints,
                CurrentHp = currentHitPoints,
                IsDead = currentHitPoints <= 0,
                IsDeathblowPending = false,
            };

            Debug.Log(
                $"[Save] Combate seed '{characterName}': save CurrentHealth={allyHealth.CurrentHealth:F1} " +
                $"→ CurrentHp={currentHitPoints}/{maxHitPoints} " +
                $"(antes do seed: {hitPointsBeforeSeed}/{maxHitPointsBeforeSeed}).");

            LoggerService.PrintLogMessage(LogLevel.Debug,
                $"[HEAL-DEBUG] [COMBAT-SEED] '{characterName}' HP seed " +
                $"{hitPointsBeforeSeed}/{maxHitPointsBeforeSeed} → {currentHitPoints}/{maxHitPoints}.",
                LogCategory.Player);
        }

        var explorationCorruption = loadContext.GetSavedCorruptionValue();
        battleState.CorruptionValue = Math.Max(0, explorationCorruption);

        if (CorruptionManager.Instance != null)
        {
            CorruptionManager.Instance.SetCorruptionValue(battleState.CorruptionValue);
        }

        LoggerService.PrintLogMessage(LogLevel.Debug,
            $"[COMBAT-BRIDGE] Combate inicializado com corrupção {battleState.CorruptionValue:F1}.",
            LogCategory.Player);
    }

    /// <summary>Saves antigos podem ter a party toda morta, o que tornaria o combate impossível de jogar.</summary>
    private static bool IsWholePartyDefeated(
        IReadOnlyList<string> partyCharacterNames,
        IReadOnlyDictionary<string, AllyHealthState> savedHealthByCharacter)
    {
        foreach (var characterName in partyCharacterNames)
        {
            // Mesmo arredondamento do HP inicial: menos de meio ponto também entraria morto.
            if (!savedHealthByCharacter.TryGetValue(characterName, out var health)
                || CombatHitPointCarryover.ResolveStartHitPoints(health.CurrentHealth, int.MaxValue) > 0)
            {
                return false;
            }
        }

        return partyCharacterNames.Count > 0;
    }

    /// <summary>
    /// Reaplica o HP inicial salvo depois de os stats de combate serem escritos (escrever um
    /// máximo novo desloca o HP atual). Chamar após o início de iniciativa.
    /// </summary>
    public void ReapplyCombatStartHitPoints(BattleState battleState)
    {
        if (battleState == null)
        {
            return;
        }

        var allies = battleState.Allies;
        var combatAllyCharacterNames = CombatPartyResolver.GetCombatAllyCharacterNames();
        for (int allyIndex = 0; allyIndex < allies.Count && allyIndex < combatAllyCharacterNames.Count; allyIndex++)
        {
            if (!_seededStartHitPointsByCharacter.TryGetValue(combatAllyCharacterNames[allyIndex], out var savedHitPoints))
            {
                continue;
            }

            var ally = allies[allyIndex];
            var currentHitPoints = CombatHitPointCarryover.ResolveStartHitPoints(savedHitPoints, ally.Health.MaxHp);
            ally.Health = new HealthComponent
            {
                MaxHp = ally.Health.MaxHp,
                CurrentHp = currentHitPoints,
                IsDead = currentHitPoints <= 0,
                IsDeathblowPending = false,
            };
        }
    }

    /// <summary>Regista o resultado do combate, persiste HP/corrupção e bloqueia spawn temporário.</summary>
    public void NotifyCombatEnded(BattleState battleState, bool alliesWon)
    {
        _seededStartHitPointsByCharacter.Clear();
        _combatEntryPrepareCompleted = false;
        _cachedPendingCombatAllyCharacterNames = null;
        CombatEntrySnapshotCache.Clear();
        _hasPendingCombatReturn = true;
        _lastBattleAlliesWon = alliesWon;
        _lastBattleState = battleState;
        _combatReentryBlockedUntil = Time.time + CombatReentryBlockSeconds;
        _monsterSpawnBlockedUntil = Time.time + PostCombatMonsterSpawnBlockSeconds;

        // FIX 3: Horse Boss flags são lidos ANTES de serem limpos, para que
        // TryCompleteReturnToExploration ainda os veja caso loadContext seja null aqui.
        // O cooldown é aplicado agora mas os flags só são limpos após uso em
        // TryCompleteReturnToExploration → evita perda do estado em retry.
        if (_enteredCombatFromHorseBoss || _staticEnteredCombatFromHorseBoss)
        {
            if (alliesWon && !string.IsNullOrEmpty(_staticPendingHorseBossInstanceId))
            {
                DefeatedHorseBossInstanceIds.Add(_staticPendingHorseBossInstanceId);
                BossInteractable.SaveDefeated(_staticPendingHorseBossInstanceId);

                LoggerService.PrintLogMessage(LogLevel.Debug,
                    $"[COMBAT-BRIDGE] Horse Boss '{_staticPendingHorseBossInstanceId}' derrotado — removido do overworld.",
                    LogCategory.Player);
            }

            BlockHorseBossCombatReentry(HorseBossCombatReentryBlockSeconds);
            // Limpa aqui, não em TryCompleteReturnToExploration
            ForgetBossEncounter();
        }

        var loadContext = ExplorationLoadContext.Instance;
        if (loadContext == null)
        {
            LoggerService.PrintLogMessage(LogLevel.Warning,
                "[COMBAT-BRIDGE] ExplorationLoadContext ausente — HP/corrupção pós-combate não persistidos.",
                LogCategory.Player);
            return;
        }

        loadContext.ApplyCombatHealthAndCorruptionToSnapshots(
            battleState,
            CombatPartyResolver.GetCombatAllyCharacterNames(),
            ResolvePostCombatCorruptionValue(battleState),
            persistToDisk: true,
            alliesWon: alliesWon);

        LoggerService.PrintLogMessage(LogLevel.Debug,
            "[COMBAT-BRIDGE] HP e corrupção pós-combate persistidos.",
            LogCategory.Player);
    }

    /// <summary>
    /// Prepara o save de exploração e carrega Overworld.
    /// Retorna <c>true</c> se tratou o retorno pós-combate.
    /// </summary>
    public bool TryCompleteReturnToExploration(string targetSceneName)
    {
        if (!_hasPendingCombatReturn || _lastBattleState == null)
        {
            return false;
        }

        if (!IsReturnToExplorationSceneName(targetSceneName))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(_explorationSceneNameAtCombatEntry)
            && !string.Equals(targetSceneName, _explorationSceneNameAtCombatEntry, StringComparison.Ordinal)
            && !ExplorationSceneNames.MatchesConfiguredExplorationScene(
                targetSceneName,
                _explorationSceneNameAtCombatEntry))
        {
            targetSceneName = _explorationSceneNameAtCombatEntry;
        }

        // FIX 3 (continuação): limpa Horse Boss flags aqui, após confirmação de retorno.
        if (_enteredCombatFromHorseBoss || _staticEnteredCombatFromHorseBoss)
        {
            _enteredCombatFromHorseBoss = false;
            _staticEnteredCombatFromHorseBoss = false;

            LoggerService.PrintLogMessage(LogLevel.Debug,
                "[COMBAT-BRIDGE] Flags Horse Boss limpos no retorno à exploração.",
                LogCategory.Player);
        }

        var loadContext = ExplorationLoadContext.Instance;
        if (loadContext == null)
        {
            LoggerService.PrintLogMessage(LogLevel.Warning,
                "[COMBAT-BRIDGE] ExplorationLoadContext ausente — retorno sem restaurar estado.",
                LogCategory.Player);
            ClearPendingReturn();
            SceneTransitionHandler.LoadScene(targetSceneName);
            return true;
        }

        var returnFromStaticSpawnContact = _lastCombatWasFromStaticContact;

        if (returnFromStaticSpawnContact)
        {
            loadContext.ReturnSnapshotsToResetSpawn();
            _requiresCombatEntryZoneClearance = false;
            // FIX 2: limpa o flag de contato estático tanto em vitória quanto em derrota.
            _lastCombatWasFromStaticContact = false;

            LoggerService.PrintLogMessage(LogLevel.Debug,
                "[COMBAT-BRIDGE] Retorno de contato estático — snapshots movidos para reset spawn.",
                LogCategory.Player);
        }
        else if (_lastBattleAlliesWon)
        {
            // FIX 1: separado de _hasLastCombatEntryPosition — _requiresCombatEntryZoneClearance
            // é sempre limpo em vitória, independente de ter posição salva.
            if (_hasLastCombatEntryPosition)
            {
                loadContext.NudgeSnapshotsAwayFromWorldPoint(
                    _lastCombatEntryWorldPosition,
                    VictoryReturnSeparationFromCombatEntry);

                LoggerService.PrintLogMessage(LogLevel.Debug,
                    $"[COMBAT-BRIDGE] Vitória: snapshots afastados do ponto de entrada " +
                    $"{_lastCombatEntryWorldPosition} por {VictoryReturnSeparationFromCombatEntry}u.",
                    LogCategory.Player);
            }
            else
            {
                LoggerService.PrintLogMessage(LogLevel.Warning,
                    "[COMBAT-BRIDGE] Vitória sem posição de entrada registada — nudge ignorado.",
                    LogCategory.Player);
            }

            // FIX 1: sempre limpa a flag de clearance em vitória, mesmo sem posição.
            _requiresCombatEntryZoneClearance = false;
        }
        else
        {
            // Derrota
            loadContext.ApplyCombatDefeatReturnToVillage();
            _requiresCombatEntryZoneClearance = false;
            // FIX 2: garante limpeza do flag de contato estático também em derrota.
            _lastCombatWasFromStaticContact = false;

            LoggerService.PrintLogMessage(LogLevel.Debug,
                "[COMBAT-BRIDGE] Derrota: snapshots reposicionados na aldeia.",
                LogCategory.Player);
        }

        var isVillageReturnAfterCombat = !_lastBattleAlliesWon;
        ClearPendingReturn();
        loadContext.FinishCombatReturnAndLoadExploration(targetSceneName, isVillageReturnAfterCombat);
        return true;
    }

    private static void RememberCombatEntryPosition(ExplorationLoadContext loadContext)
    {
        if (loadContext == null)
        {
            return;
        }

        var combatAllyCharacterNames = CombatPartyResolver.GetCombatAllyCharacterNames();
        var mainCharacterName = combatAllyCharacterNames.Count > 0
            ? combatAllyCharacterNames[0]
            : null;

        if (!string.IsNullOrWhiteSpace(mainCharacterName) &&
            loadContext.TryGetSavedPositionForCharacter(mainCharacterName, out var entryPosition))
        {
            Instance._lastCombatEntryWorldPosition = entryPosition;
            Instance._hasLastCombatEntryPosition = true;
            return;
        }

        Instance._hasLastCombatEntryPosition = false;
    }

    private static double ResolvePostCombatCorruptionValue(BattleState battleState)
    {
        if (CorruptionManager.Instance != null)
        {
            return CorruptionManager.Instance.GetCorruptionValue();
        }

        return battleState?.CorruptionValue ?? 0d;
    }

    private void ClearPendingReturn()
    {
        _hasPendingCombatReturn = false;
        _lastBattleState = null;
        _pendingCombatAllyCharacterNames = null;
    }
}
