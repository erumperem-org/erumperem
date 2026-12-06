using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Mostra ou oculta um GameObject conforme o progresso do <see cref="BossProgressManager"/>.
/// (O nome da classe é histórico: ela não troca mais o parent, só controla a visibilidade.)
///
/// Limiar: todos os bosses derrotados (<c>requireAllBosses</c>, exige pelo menos um boss no manager)
/// ou, se desligado, pelo menos <c>requiredDefeatedCount</c> derrotados (0 = sempre atingido).
/// ATENÇÃO: com <c>requireAllBosses</c> ligado o <c>requiredDefeatedCount</c> é IGNORADO.
///
/// Os dois bools definem em que lados do limiar o objeto fica VISÍVEL:
/// <c>visibleAtHigherCounts</c> = visível quando o limiar é atingido (derrotados IGUAL ou MAIOR que o limiar);
/// <c>visibleAtLowerCounts</c> = visível enquanto o limiar NÃO foi atingido (derrotados MENOR que o limiar).
/// Os dois ligados = sempre visível; os dois desligados = nunca visível.
///
/// Reage ao evento <see cref="BossProgressManager.DefeatedCountChanged"/>, então atualiza
/// sozinho quando um boss é derrotado e depois da contagem inicial do manager.
///
/// A assinatura é feita no Awake e só removida no OnDestroy (e não no OnDisable) de propósito: se este
/// script estiver no próprio objeto controlado, ao ocultá-lo ele ainda precisa receber o evento para
/// reaparecer. Por isso o script precisa estar em um objeto ATIVO quando a cena carrega (o Awake não roda
/// em objetos inativos): o mais seguro é colocá-lo em um objeto sempre ativo e apontar o objeto
/// controlado em <c>target</c>.
/// </summary>
public class BossProgressReparent : MonoBehaviour
{
    [Header("Progresso")]
    [SerializeField] private BossProgressManager progress;

    [Tooltip("Se ligado, o limiar é o TOTAL de bosses do manager e 'Required Defeated Count' é IGNORADO. " +
             "Desligue para usar uma quantidade específica.")]
    [SerializeField] private bool requireAllBosses = true;

    [Tooltip("Quantidade de derrotados que forma o limiar. Só vale com 'Require All Bosses' DESLIGADO. Pode ser 0.")]
    [Min(0)]
    [SerializeField] private int requiredDefeatedCount = 1;

    [Tooltip("Ligado: o objeto fica VISÍVEL quando os derrotados são MENORES que o limiar.")]
    [SerializeField] private bool visibleAtLowerCounts = false;

    [Tooltip("Ligado: o objeto continua VISÍVEL quando os derrotados são MAIORES que o limiar.")]
    [SerializeField] private bool visibleAtGreaterCounts = false;

    [Header("Objeto")]
    [Tooltip("Objeto mostrado/ocultado. Só ele é afetado.")]
    [FormerlySerializedAs("objectToMove")]
    [SerializeField] private GameObject target;

    [Header("Debug")]
    [SerializeField] private bool logDecisions = false;

    private void Awake()
    {
        if (progress == null)
        {
            Debug.LogError($"[{nameof(BossProgressReparent)}] BossProgressManager não atribuído em '{name}'.", this);
            return;
        }

        if (target == null)
        {
            Debug.LogError($"[{nameof(BossProgressReparent)}] 'target' não atribuído em '{name}'.", this);
            return;
        }

        progress.DefeatedCountChanged -= HandleCountChanged;
        progress.DefeatedCountChanged += HandleCountChanged;

        Apply(progress.DefeatedCount, progress.TotalCount);
    }

    private void Apply(int defeated, int total)
    {
        if (target == null) return;

        int threshold = requireAllBosses ? total : requiredDefeatedCount;

        bool visible;
        if (defeated < threshold) visible = visibleAtLowerCounts;
        else if (defeated == threshold) visible = true;   // igual: sempre visível
        else visible = visibleAtGreaterCounts;

        if (logDecisions)
        {
            Debug.Log($"[{nameof(BossProgressReparent)}] '{name}': derrotados={defeated}, total={total}, " +
                      $"limiar={threshold}, visível={visible}", this);
        }

        if (target.activeSelf != visible)
        {
            target.SetActive(visible);
        }
    }

    private void OnDestroy()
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
}