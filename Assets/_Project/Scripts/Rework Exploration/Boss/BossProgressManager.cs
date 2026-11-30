using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mantém a contagem de bosses derrotados a partir do save de cada <see cref="BossInteractable"/>.
///
/// Arraste os bosses da cena para a lista no Inspector. O manager lê o save de cada um
/// (via <see cref="BossInteractable.RefreshFromSave"/>) e expõe:
///   - <see cref="DefeatedCount"/>: quantos estão derrotados
///   - <see cref="TotalCount"/>: quantos bosses válidos (não nulos, sem repetição) há na lista
///   - <see cref="DefeatedCountChanged"/>: disparado quando a contagem muda
///
/// A contagem é recalculada no Start e sempre que um boss da lista dispara
/// <see cref="BossInteractable.Defeated"/>. Para forçar uma releitura do disco
/// (ex.: depois de trocar de slot), chame <see cref="Recount"/>.
/// </summary>
public class BossProgressManager : MonoBehaviour
{
    [Header("Bosses desta cena")]
    [SerializeField] private List<BossInteractable> bosses = new List<BossInteractable>();

    public int DefeatedCount { get; private set; }
    public int TotalCount { get; private set; }

    /// <summary>Argumentos: (derrotados, total).</summary>
    public event Action<int, int> DefeatedCountChanged;

    private readonly HashSet<BossInteractable> subscribed = new HashSet<BossInteractable>();

    private void OnEnable()
    {
        SubscribeToBosses();
    }

    private void OnDisable()
    {
        UnsubscribeFromBosses();
    }

    // Start (e não Awake/OnEnable): o save e o SaveSlotAccess já precisam existir.
    private void Start()
    {
        Recount();
    }

    /// <summary>Relê o save de todos os bosses da lista e recalcula a contagem.</summary>
    public void Recount()
    {
        SubscribeToBosses();

        int total = 0;
        int defeated = 0;
        var seen = new HashSet<BossInteractable>();

        foreach (BossInteractable boss in bosses)
        {
            if (boss == null || !seen.Add(boss))
            {
                continue;
            }

            // Garante que IsDefeated reflita o disco, mesmo que o Start do boss ainda não tenha rodado.
            boss.RefreshFromSave();

            total++;
            if (boss.IsDefeated)
            {
                defeated++;
            }
        }

        SetCounts(defeated, total);
    }

    /// <summary>Conta sem reler o disco, usando só o estado atual dos bosses (barato, chamado nos eventos).</summary>
    private void CountFromMemory()
    {
        int total = 0;
        int defeated = 0;
        var seen = new HashSet<BossInteractable>();

        foreach (BossInteractable boss in bosses)
        {
            if (boss == null || !seen.Add(boss))
            {
                continue;
            }

            total++;
            if (boss.IsDefeated)
            {
                defeated++;
            }
        }

        SetCounts(defeated, total);
    }

    private void SetCounts(int defeated, int total)
    {
        bool changed = defeated != DefeatedCount || total != TotalCount;

        DefeatedCount = defeated;
        TotalCount = total;

        if (changed)
        {
            DefeatedCountChanged?.Invoke(DefeatedCount, TotalCount);
        }
    }

    private void HandleBossDefeated(BossInteractable boss)
    {
        CountFromMemory();
    }

    private void SubscribeToBosses()
    {
        foreach (BossInteractable boss in bosses)
        {
            if (boss != null && subscribed.Add(boss))
            {
                boss.Defeated += HandleBossDefeated;
            }
        }
    }

    private void UnsubscribeFromBosses()
    {
        foreach (BossInteractable boss in subscribed)
        {
            if (boss != null)
            {
                boss.Defeated -= HandleBossDefeated;
            }
        }

        subscribed.Clear();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        var seen = new HashSet<BossInteractable>();
        foreach (BossInteractable boss in bosses)
        {
            if (boss != null && !seen.Add(boss))
            {
                Debug.LogWarning($"[{nameof(BossProgressManager)}] '{boss.name}' aparece mais de uma vez na lista; " +
                                 "será contado só uma vez.", this);
            }
        }
    }
#endif
}