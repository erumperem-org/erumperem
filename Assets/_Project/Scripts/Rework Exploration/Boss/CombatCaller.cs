using UnityEngine;

/// <summary>Boss disponíveis para o combate. O engine id de cada um é resolvido em <see cref="CombatCaller"/>.</summary>
public enum BossArchetype
{
    MutatedSteed,
    Chimera,
    AnkokuMatsuda
}

/// <summary>
/// Inicia o combate contra um boss do overworld a partir de uma chamada direta,
/// sem detector, sem zona de contato e sem os bloqueios de entrada em combate.
/// O id da instância é sempre informado por quem chama (ex.: o bossId de um BossInteractable):
/// use <see cref="BeginCombat(string)"/> para o boss configurado no Inspector ou
/// <see cref="BeginCombat(string, BossArchetype)"/> para escolher o boss por código.
/// </summary>
[DisallowMultipleComponent]
public sealed class CombatCaller : MonoBehaviour
{
    private const string CombatSceneName = "CombatScene";
    private const int CombatEnemyRosterSize = 4;

    [Tooltip("Boss deste combate.")]
    [SerializeField] private BossArchetype bossArchetype = BossArchetype.MutatedSteed;

    private bool _combatTriggered;

    public BossInteractable bossInteractable;

    private void OnEnable()
    {
        _combatTriggered = false;
    }

    /// <summary>Inicia o combate com o boss configurado no Inspector, usando <paramref name="instanceId"/> como id da instância.</summary>
    public void BeginCombat()
    {
        BeginCombat(bossInteractable.BossId, bossArchetype);
    }

    /// <summary>Inicia o combate com o boss indicado, usando <paramref name="instanceId"/> como id da instância.</summary>
    public void BeginCombat(string instanceId, BossArchetype archetype)
    {
        if (_combatTriggered)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(instanceId))
        {
            Debug.LogError("[CombatCaller] instanceId vazio.", this);
            return;
        }

        if (!TryGetEngineId(archetype, out string engineId))
        {
            Debug.LogError($"[CombatCaller] Boss sem engine id mapeado: {archetype}.", this);
            return;
        }

        ExplorationLoadContext.EnsureRuntimeInstance();
        _combatTriggered = true;
        CombatExplorationBridge.RegisterHorseBossOverworldEncounter(instanceId, CombatEnemyRosterSize, engineId);
        SceneTransitionHandler.LoadScene(CombatSceneName);
    }

    /// <summary>Converte o enum no engine id esperado pelo CombatExplorationBridge.</summary>
    private static bool TryGetEngineId(BossArchetype archetype, out string engineId)
    {
        switch (archetype)
        {
            case BossArchetype.MutatedSteed:
                engineId = "mutated_steed";
                return true;
            case BossArchetype.Chimera:
                engineId = "chimera";
                return true;
            case BossArchetype.AnkokuMatsuda:
                engineId = "ankoku_matsuda";
                return true;
            default:
                engineId = null;
                return false;
        }
    }
}