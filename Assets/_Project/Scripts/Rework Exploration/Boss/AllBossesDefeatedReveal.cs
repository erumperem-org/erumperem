using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Avalia todos os <see cref="BossInteractable"/> da cena e exibe um GameObject quando
/// TODOS foram derrotados (oculta caso contrário). Lê o estado salvo do slot atual e também
/// reage ao evento <see cref="BossInteractable.Defeated"/> durante o jogo.
///
/// Só conta os bosses da(s) cena(s) carregada(s). Se não houver nenhum boss, o objeto
/// permanece oculto (não existe "todos derrotados" sem bosses).
///
/// Não coloque este script no próprio objeto controlado: ao ocultá-lo, o script
/// seria desativado junto e deixaria de atualizar.
/// </summary>
public class AllBossesDefeatedReveal : MonoBehaviour
{
    [Tooltip("Objeto exibido quando todos os bosses foram derrotados e ocultado caso contrário.")]
    [SerializeField] private GameObject target;

    private readonly List<BossInteractable> bosses = new List<BossInteractable>();

    private void OnEnable()
    {
        CollectBosses();

        foreach (BossInteractable boss in bosses)
        {
            boss.Defeated += HandleBossDefeated;
        }

        Evaluate();
    }

    private void Start()
    {
        // A ordem dos Start entre componentes não é garantida: relê o save de cada boss para não
        // depender de eles já terem rodado o deles (a leitura é idempotente).
        foreach (BossInteractable boss in bosses)
        {
            boss.RefreshFromSave();
        }

        Evaluate();
    }

    private void OnDisable()
    {
        foreach (BossInteractable boss in bosses)
        {
            if (boss != null)
            {
                boss.Defeated -= HandleBossDefeated;
            }
        }

        bosses.Clear();
    }

    private void CollectBosses()
    {
        bosses.Clear();
        bosses.AddRange(FindObjectsByType<BossInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None));
    }

    private void HandleBossDefeated(BossInteractable defeatedBoss)
    {
        Evaluate();
    }

    private void Evaluate()
    {
        if (target == null)
        {
            Debug.LogError($"[{nameof(AllBossesDefeatedReveal)}] Target não atribuído em '{name}'.", this);
            return;
        }

        if (target == gameObject)
        {
            Debug.LogWarning($"[{nameof(AllBossesDefeatedReveal)}] O target é o próprio objeto deste script; " +
                             "mova o script para outro GameObject.", this);
        }

        bool allDefeated = bosses.Count > 0;
        foreach (BossInteractable boss in bosses)
        {
            if (boss != null && !boss.IsDefeated)
            {
                allDefeated = false;
                break;
            }
        }

        if (target.activeSelf != allDefeated)
        {
            target.SetActive(allDefeated);
        }
    }
}
