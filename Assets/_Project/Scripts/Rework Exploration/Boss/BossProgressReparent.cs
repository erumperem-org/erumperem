using UnityEngine;

/// <summary>
/// Troca o parent de um objeto conforme o progresso do <see cref="BossProgressManager"/>:
/// com a condição atendida ("ativado") o objeto vai para <c>parentWhenActive</c>;
/// caso contrário ("não ativado") vai para <c>parentWhenInactive</c>.
///
/// Limiar: todos os bosses derrotados (<c>requireAllBosses</c>) ou, se desligado,
/// pelo menos <c>requiredDefeatedCount</c> derrotados. Sem nenhum boss na lista do manager,
/// o limiar nunca é atingido.
///
/// <c>visibleAtHigherCounts</c> define de que lado do limiar o estado "ativado" vale:
/// ligado = ativado quando o limiar é atingido (mais bosses derrotados);
/// desligado = ativado enquanto o limiar NÃO foi atingido (menos bosses derrotados).
///
/// Reage ao evento <see cref="BossProgressManager.DefeatedCountChanged"/>, então atualiza
/// sozinho quando um boss é derrotado e depois da contagem inicial do manager.
/// </summary>
public class BossProgressReparent : MonoBehaviour
{
    [Header("Progresso")]
    [SerializeField] private BossProgressManager progress;

    [Tooltip("Se ligado, a condição exige TODOS os bosses do manager derrotados. Se desligado, usa 'Required Defeated Count'.")]
    [SerializeField] private bool requireAllBosses = true;

    [Min(1)]
    [SerializeField] private int requiredDefeatedCount = 1;

    [Tooltip("Ligado: o estado 'ativado' (Parent When Active) vale em quantidades MAIORES de derrotados (limiar atingido). " +
             "Desligado: vale em quantidades MENORES (limiar ainda não atingido).")]
    [SerializeField] private bool visibleAtHigherCounts = true;

    [Header("Objeto e parents")]
    [Tooltip("Objeto que muda de parent. Se vazio, usa este próprio GameObject.")]
    [SerializeField] private Transform objectToMove;

    [Tooltip("Novo parent quando a condição é atendida.")]
    [SerializeField] private Transform parentWhenActive;

    [Tooltip("Novo parent quando a condição NÃO é atendida.")]
    [SerializeField] private Transform parentWhenInactive;

    [Tooltip("Se ligado, mantém a posição/rotação/escala de mundo ao trocar de parent.")]
    [SerializeField] private bool worldPositionStays = false;

    private void OnEnable()
    {
        if (progress == null)
        {
            Debug.LogError($"[{nameof(BossProgressReparent)}] BossProgressManager não atribuído em '{name}'.", this);
            return;
        }

        progress.DefeatedCountChanged += HandleCountChanged;

        // Se o manager já contou (nosso OnEnable veio depois do Start dele), aplica agora;
        // senão o evento chega assim que ele contar.
        Apply(progress.DefeatedCount, progress.TotalCount);
    }

    private void OnDisable()
    {
        if (progress != null)
        {
            progress.DefeatedCountChanged -= HandleCountChanged;
        }
    }

    private void HandleCountChanged(int defeated, int total)
    {
        Apply(defeated, total);
    }

    private void Apply(int defeated, int total)
    {
        bool thresholdReached = total > 0 &&
                                (requireAllBosses ? defeated >= total : defeated >= requiredDefeatedCount);

        bool conditionMet = visibleAtHigherCounts ? thresholdReached : !thresholdReached;

        Transform newParent = conditionMet ? parentWhenActive : parentWhenInactive;
        if (newParent == null)
        {
            Debug.LogWarning($"[{nameof(BossProgressReparent)}] Parent de destino não atribuído em '{name}' " +
                             $"({(conditionMet ? nameof(parentWhenActive) : nameof(parentWhenInactive))}).", this);
            return;
        }

        Transform moving = objectToMove != null ? objectToMove : transform;

        if (moving.parent != newParent)
        {
            moving.SetParent(newParent, worldPositionStays);
        }
    }
}