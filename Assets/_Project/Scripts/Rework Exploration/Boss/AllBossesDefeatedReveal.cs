using UnityEngine;

/// <summary>
/// Exibe um GameObject quando TODOS os bosses do <see cref="BossProgressManager"/> foram derrotados
/// e o oculta caso contrário. Se o manager não tiver nenhum boss válido (total = 0), o objeto fica
/// oculto: não existe "todos derrotados" sem bosses.
///
/// Reage ao evento <see cref="BossProgressManager.DefeatedCountChanged"/>, então atualiza sozinho
/// depois da contagem inicial do manager, quando um boss é derrotado e também com a simulação do
/// Inspector do manager (Play Mode). Toda a leitura de save fica a cargo do manager.
///
/// A assinatura é feita no Awake e só removida no OnDestroy (não no OnDisable) de propósito: o script
/// pode ficar no próprio objeto controlado e, mesmo oculto, ainda recebe o evento para reaparecer.
/// Em compensação, o Awake não roda em objetos inativos: o script precisa estar em um objeto ATIVO
/// quando a cena carrega. O mais seguro é colocá-lo em um objeto sempre ativo e apontar o objeto
/// controlado em <c>target</c>.
/// </summary>
public class AllBossesDefeatedReveal : MonoBehaviour
{
    [Header("Progresso")]
    [Tooltip("Manager que informa a contagem de bosses. Se vazio, procura um na cena.")]
    [SerializeField] private BossProgressManager progress;

    [Header("Objeto")]
    [Tooltip("Objeto exibido quando todos os bosses foram derrotados e ocultado caso contrário.")]
    [SerializeField] private GameObject target;

    [Header("Debug")]
    [SerializeField] private bool logDecisions = false;

    private bool subscribed;

    private void Awake()
    {
        if (target == null)
        {
            Debug.LogError($"[{nameof(AllBossesDefeatedReveal)}] 'target' não atribuído em '{name}'.", this);
            return;
        }

        if (progress == null)
        {
            progress = FindFirstObjectByType<BossProgressManager>(FindObjectsInactive.Include);
        }

        if (progress == null)
        {
            Debug.LogError($"[{nameof(AllBossesDefeatedReveal)}] Nenhum BossProgressManager atribuído ou " +
                           $"encontrado na cena para '{name}'.", this);
            return;
        }

        progress.DefeatedCountChanged += HandleCountChanged;
        subscribed = true;

        // Estado atual do manager (se ele ainda não contou, será 0/0 e o evento corrige depois).
        Apply(progress.DefeatedCount, progress.TotalCount);
    }

    private void OnDestroy()
    {
        if (subscribed && progress != null)
        {
            progress.DefeatedCountChanged -= HandleCountChanged;
        }

        subscribed = false;
    }

    private void HandleCountChanged(int defeated, int total)
    {
        Apply(defeated, total);
    }

    private void Apply(int defeated, int total)
    {
        if (target == null) return;

        bool allDefeated = total > 0 && defeated >= total;

        if (logDecisions)
        {
            Debug.Log($"[{nameof(AllBossesDefeatedReveal)}] '{name}': derrotados={defeated}, total={total}, " +
                      $"visível={allDefeated}", this);
        }

        if (target.activeSelf != allDefeated)
        {
            target.SetActive(allDefeated);
        }
    }
}