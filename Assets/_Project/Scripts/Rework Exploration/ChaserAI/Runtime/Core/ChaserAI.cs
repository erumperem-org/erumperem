using System;
using UnityEngine;

/// <summary>
/// Cérebro de um perseguidor: só a máquina de estados
/// (Wandering / Chasing / Investigating) e os comandos de movimento.
///
/// Tudo o que antes vivia aqui foi para componentes próprios:
/// <list type="bullet">
/// <item>montagem dos validadores de movimento → <see cref="ChaserMovementValidators"/></item>
/// <item>detecção de contato físico (qualquer collider) → <see cref="ChaserContactSensor"/>; a captura é decidida aqui</item>
/// <item>onde vagar → <see cref="IRoamStrategy"/></item>
/// <item>onde nascer / realocar → <see cref="ChaserPlacementRules"/> (usado por Spawner/Relocator)</item>
/// <item>qual é o alvo atual → <see cref="ChaserWorld"/></item>
/// <item>caçada periódica → <see cref="PeriodicHuntBehaviour"/></item>
/// <item>animação / áudio de proximidade → <see cref="ChaserAnimationDriver"/> / <see cref="ChaserProximityAudio"/></item>
/// </list>
///
/// Ciclo de vida de um chaser gerado pelo <see cref="ChaserSpawner"/>:
/// Instantiate → <see cref="Initialize"/> → (desativado) → ativado + <see cref="Begin"/>.
/// Um chaser posto à mão na cena pode apenas ter o campo <c>world</c> atribuído:
/// ele se inicializa sozinho no Start.
///
/// Desvio do Companheiro: o companheiro varia durante o jogo, então a referência é mantida
/// pelos eventos do <see cref="PlayableCharacterController"/>. O chaser contorna o companheiro
/// como um obstáculo móvel (ver <see cref="SteerAroundCompanion"/>), sem nunca capturá-lo.
///
/// Congelamento: <see cref="Freeze"/> / <see cref="Unfreeze"/> suspendem e retomam a IA
/// sem perder o estado atual (ver <see cref="IsFrozen"/>).
///
/// Contratos preservados (usados pelo EnemyHuntOrchestrator): <see cref="OnTargetCaught"/>
/// e <see cref="ResetCatchStateForCombatRetry"/>.
/// </summary>
[RequireComponent(typeof(PhysicsMovementService))]
[RequireComponent(typeof(ChaserContactSensor))]
public class ChaserAI : MonoBehaviour
{
    [Header("Referências")]
    [SerializeField] private ChaserSettings settings;
    [SerializeField] private PerceptionSensor perceptionSensor;

    [Tooltip("Opcional. Chasers criados pelo ChaserSpawner recebem o mundo via Initialize(). " +
             "Atribua aqui só para um chaser posto manualmente na cena (ele se inicializa no Start).")]
    [SerializeField] private ChaserWorld world;

    [Tooltip("Opcional. Fonte de quem é o Companheiro atual. Se vazio, procura o " +
             "PlayableCharacterController da cena.")]
    [SerializeField] public PlayableCharacterController characterController;

    [Header("Evitar Companheiro")]
    [SerializeField] private bool avoidCompanion = true;

    [Tooltip("Distância mínima do centro do companheiro que o chaser tenta manter ao passar.")]
    [SerializeField] private float companionAvoidRadius = 1.5f;

    [Tooltip("Até que distância à frente o chaser procura o companheiro no caminho.")]
    [SerializeField] private float companionLookAhead = 4f;

    [Tooltip("Ângulo máximo de desvio em graus, para cada lado.")]
    [SerializeField] private float companionMaxAvoidAngle = 90f;

    [Tooltip("Passo em graus ao testar direções alternativas.")]
    [SerializeField] private float companionAvoidAngleStep = 15f;

    [Header("Debug")]
    [Tooltip("Loga cada transição de estado no Console. Deixe desligado com muitos inimigos na cena.")]
    [SerializeField] private bool enableStateDebugLogs = false;

    private PhysicsMovementService movement;
    private Rigidbody body;
    private ChaserContactSensor contactSensor;
    private IRoamStrategy roam;

    private Vector3 currentWanderTarget;
    private Vector3 lastKnownTargetPosition;
    private float investigateTimer;
    private bool hasPlayedSpotSound;
    private bool hasCaughtTarget;
    private bool initialized;

    // Detecção de travamento (ver IsStuck).
    private Vector3 stuckSamplePosition;
    private float stuckSampleTimer;
    private float stuckSeconds;

    // Companheiro atual (atualizado pelos eventos do PlayableCharacterController).
    private Transform companion;
    private PlayableCharacterController boundController;

    // Lado preferido do desvio (+1 / -1), mantido para não alternar de lado a cada frame.
    private float avoidSide = 1f;

    public Transform Target { get; private set; }
    public ChaserWorld World => world;
    public ChaserState CurrentState { get; private set; }

    /// <summary>Companheiro que o chaser está evitando agora (pode ser null).</summary>
    public Transform Companion => companion;

    /// <summary>
    /// True se o <see cref="ChaserRelocator"/> pode teleportá-lo: só quem está vagando.
    /// Quem persegue ou investiga (inclusive a caçada periódica) não é interrompido.
    /// </summary>
    public bool CanBeRelocated => HasBegun && CurrentState == ChaserState.Wandering;

    /// <summary>True depois de <see cref="Begin"/>: o chaser está vivo no mundo e rodando a IA.</summary>
    public bool HasBegun { get; private set; }

    /// <summary>True enquanto o chaser está congelado: não se move, não decide e não captura.</summary>
    public bool IsFrozen { get; private set; }

    /// <summary>Disparado na captura do alvo. Contrato com o EnemyHuntOrchestrator.</summary>
    public event Action OnTargetCaught;

    /// <summary>Disparado quando <see cref="ResetCatchStateForCombatRetry"/> libera uma nova captura.</summary>
    public event Action OnCatchStateReset;

    /// <summary>Disparado depois de <see cref="Relocate"/> teleportar o chaser.</summary>
    public event Action OnRelocated;

    // ------------------------------------------------------------------
    // Ciclo de vida
    // ------------------------------------------------------------------

    private void Awake()
    {
        CacheComponents();
    }

    private void OnEnable()
    {
        hasPlayedSpotSound = false;
        contactSensor.Contact += HandleContact;
        SubscribeToWorld();
        BindCharacterController();

        // Reativado depois de já ter começado: o sensor foi parado no OnDisable.
        if (HasBegun)
        {
            perceptionSensor.Activate(Target, settings);
        }
    }

    private void OnDisable()
    {
        contactSensor.Contact -= HandleContact;
        UnsubscribeFromWorld();
        UnbindCharacterController();
    }

    private void Start()
    {
        if (HasBegun)
        {
            return;
        }

        // Chaser que não veio do ChaserSpawner (ex.: instância solta na cena): se não tem mundo,
        // adota o ChaserWorld da cena e se registra no ChaserPool para também ser realocado.
        if (!initialized)
        {
            if (world == null)
            {
                world = FindAnyObjectByType<ChaserWorld>();
            }

            if (world != null)
            {
                Initialize(world);
            }
        }

        if (!initialized)
        {
            Debug.LogWarning($"[ChaserAI] {name} não foi inicializado: sem ChaserWorld na cena (ou configuração " +
                             "inválida, veja os erros acima). Esta IA ficará parada.", this);
            return;
        }

        ChaserPool pool = FindAnyObjectByType<ChaserPool>();
        if (pool != null)
        {
            pool.Register(this);
        }

        Begin(transform.position);
    }

    private void CacheComponents()
    {
        if (movement != null)
        {
            return;
        }

        movement = GetComponent<PhysicsMovementService>();
        body = GetComponent<Rigidbody>();

        contactSensor = GetComponent<ChaserContactSensor>();
        if (contactSensor == null)
        {
            // Prefabs antigos não têm o componente; RequireComponent só age no editor.
            contactSensor = gameObject.AddComponent<ChaserContactSensor>();
        }

        if (perceptionSensor == null)
        {
            perceptionSensor = GetComponent<PerceptionSensor>();
        }
    }

    /// <summary>
    /// Injeta as dependências de cena e monta os validadores de movimento.
    /// Pode ser chamado com o objeto ainda desativado.
    /// </summary>
    public void Initialize(ChaserWorld newWorld)
    {
        if (newWorld == null)
        {
            Debug.LogError($"[ChaserAI] {name}: Initialize chamado sem ChaserWorld.", this);
            return;
        }

        CacheComponents();

        if (settings == null || perceptionSensor == null)
        {
            Debug.LogError($"[ChaserAI] {name}: falta ChaserSettings ou PerceptionSensor no prefab.", this);
            return;
        }

        if (newWorld.WanderArea == null)
        {
            Debug.LogError($"[ChaserAI] {name}: o ChaserWorld não tem a WanderArea atribuída. " +
                           "Sem ela o chaser não tem para onde ir.", this);
            return;
        }

        UnsubscribeFromWorld();
        world = newWorld;
        SubscribeToWorld();

        movement.SetValidator(ChaserMovementValidators.Create(settings, world.SafeArea, world.SafeAreaMargin));

        if (roam == null)
        {
            roam = new WanderAreaRoam(world.WanderArea);
        }

        initialized = true;
    }

    /// <summary>
    /// Coloca o chaser no mundo (posição inicial válida escolhida por quem chama)
    /// e inicia a IA em Wandering. O objeto precisa estar ativo.
    /// </summary>
    public void Begin(Vector3 position)
    {
        if (!initialized)
        {
            Debug.LogError($"[ChaserAI] {name}: Begin chamado antes de Initialize.", this);
            return;
        }

        TeleportTo(position);
        hasCaughtTarget = false;
        HasBegun = true;

        // Garante a referência mesmo se o controller só existiu depois do OnEnable.
        BindCharacterController();

        SetTarget(world.Target);
        EnterWandering();
    }

    /// <summary>Troca a estratégia de "para onde ir quando não há alvo" (padrão: WanderArea).</summary>
    public void SetRoamStrategy(IRoamStrategy strategy)
    {
        roam = strategy ?? (world != null ? new WanderAreaRoam(world.WanderArea) : null);

        if (HasBegun && CurrentState == ChaserState.Wandering)
        {
            PickNewWanderTarget();
        }
    }

    private void SubscribeToWorld()
    {
        if (world != null && isActiveAndEnabled)
        {
            world.TargetChanged += SetTarget;
        }
    }

    private void UnsubscribeFromWorld()
    {
        if (world != null)
        {
            world.TargetChanged -= SetTarget;
        }
    }

    private void FixedUpdate()
    {
        if (!HasBegun || IsFrozen)
        {
            return;
        }

        switch (CurrentState)
        {
            case ChaserState.Wandering:
                TickWandering();
                break;
            case ChaserState.Chasing:
                TickChasing();
                break;
            case ChaserState.Investigating:
                TickInvestigating();
                break;
        }
    }

    // ------------------------------------------------------------------
    // Companheiro (referência dinâmica via PlayableCharacterController)
    // ------------------------------------------------------------------

    /// <summary>
    /// Liga os eventos do controller e lê o companheiro atual. Seguro de chamar várias vezes:
    /// se o controller já está ligado, só relê o estado.
    /// </summary>
    private void BindCharacterController()
    {
        if (!avoidCompanion)
        {
            return;
        }

        if (characterController == null)
        {
            characterController = FindAnyObjectByType<PlayableCharacterController>();
        }

        if (characterController == null)
        {
            return;
        }

        if (boundController != characterController)
        {
            UnbindCharacterController();

            boundController = characterController;
            boundController.OnCharacterEnteredCompanion += HandleCompanionEntered;
            boundController.OnCharacterEnteredInGame += HandleCharacterLeftCompanionRole;
            boundController.OnCharacterEnteredResting += HandleCharacterLeftCompanionRole;
            boundController.OnStateRestored += RefreshCompanionFromController;
        }

        // Os eventos podem ter disparado antes deste chaser existir (ex.: load do save no Start).
        RefreshCompanionFromController();
    }

    private void UnbindCharacterController()
    {
        if (boundController == null)
        {
            return;
        }

        boundController.OnCharacterEnteredCompanion -= HandleCompanionEntered;
        boundController.OnCharacterEnteredInGame -= HandleCharacterLeftCompanionRole;
        boundController.OnCharacterEnteredResting -= HandleCharacterLeftCompanionRole;
        boundController.OnStateRestored -= RefreshCompanionFromController;
        boundController = null;
    }

    private void HandleCompanionEntered(PlayableCharacters character)
    {
        companion = character != null ? character.transform : null;
    }

    /// <summary>
    /// Um personagem virou Em Jogo ou Resting. Se era o companheiro que estávamos evitando,
    /// solta a referência (o novo companheiro, se houver, chega pelo evento de Companion).
    /// </summary>
    private void HandleCharacterLeftCompanionRole(PlayableCharacters character)
    {
        if (character != null && companion != null && character.transform == companion)
        {
            companion = null;
        }
    }

    private void RefreshCompanionFromController()
    {
        if (boundController == null)
        {
            return;
        }

        PlayableCharacters current = boundController.CompanionCharacter;
        companion = current != null ? current.transform : null;
    }

    // ------------------------------------------------------------------
    // Transições de estado
    // ------------------------------------------------------------------

    private void EnterWandering()
    {
        CurrentState = ChaserState.Wandering;
        LogStateChange("Wandering");
        ResetStuckDetection();
        movement.SetSprinting(false);
        PickNewWanderTarget();
    }

    private void EnterChasing()
    {
        if (!hasPlayedSpotSound)
        {
            hasPlayedSpotSound = true;
            AudioManager.instance?.PlaySFXAtPosition("EnemySpot", transform.position);
        }

        CurrentState = ChaserState.Chasing;
        LogStateChange("Chasing");
        movement.SetSprinting(settings.sprintWhileChasing);
    }

    private void EnterInvestigating()
    {
        CurrentState = ChaserState.Investigating;
        LogStateChange("Investigating");
        investigateTimer = 0f;
        ResetStuckDetection();
        movement.SetSprinting(false);
    }

    // ------------------------------------------------------------------
    // Lógica de cada estado
    // ------------------------------------------------------------------

    private void TickWandering()
    {
        movement.SetMoveDirection(MoveDirectionTo(currentWanderTarget));

        if (HasArrivedAt(currentWanderTarget) || IsStuck())
        {
            PickNewWanderTarget();
            ResetStuckDetection();
        }

        if (perceptionSensor.CanSeeTarget)
        {
            EnterChasing();
        }
    }

    private void TickChasing()
    {
        if (Target == null)
        {
            EnterWandering();
            return;
        }

        movement.SetMoveDirection(MoveDirectionTo(Target.position));

        float distance = Vector3.Distance(transform.position, Target.position);
        if (distance <= settings.catchDistance)
        {
            HandleTargetCaught();
            return;
        }

        if (!perceptionSensor.CanSeeTarget)
        {
            lastKnownTargetPosition = KeepOutsideSafeArea(Target.position);
            EnterInvestigating();
        }
    }

    private void TickInvestigating()
    {
        if (perceptionSensor.CanSeeTarget)
        {
            EnterChasing();
            return;
        }

        if (!HasArrivedAt(lastKnownTargetPosition))
        {
            movement.SetMoveDirection(MoveDirectionTo(lastKnownTargetPosition));

            // Destino inalcançável (obstáculo, quina): desiste e passa a esperar onde está,
            // em vez de empurrar para sempre sem nunca disparar o timer de espera.
            if (IsStuck())
            {
                lastKnownTargetPosition = transform.position;
            }

            return;
        }

        movement.SetMoveDirection(Vector3.zero);
        investigateTimer += Time.fixedDeltaTime;

        if (investigateTimer >= settings.investigateWaitTime)
        {
            EnterWandering();
        }
    }

    private void PickNewWanderTarget()
    {
        currentWanderTarget = roam.GetNextDestination(transform.position);
    }

    // ------------------------------------------------------------------
    // Captura
    // ------------------------------------------------------------------

    /// <summary>
    /// Contato físico captura em qualquer estado (exceto congelado), mas só se o collider for
    /// do alvo atual (o personagem Em Jogo). Companheiro e Resting também são PlayableCharacters,
    /// porém nunca são o alvo do ChaserWorld.
    /// </summary>
    private void HandleContact(Collider other)
    {
        if (!HasBegun || IsFrozen || Target == null || other == null)
        {
            return;
        }

        Transform otherTransform = other.transform;
        if (otherTransform == Target || otherTransform.IsChildOf(Target))
        {
            HandleTargetCaught();
        }
    }

    private void HandleTargetCaught()
    {
        if (hasCaughtTarget)
        {
            return;
        }

        hasCaughtTarget = true;
        movement.SetMoveDirection(Vector3.zero);
        CombatOverworldFlowDiagnostics.LogPhase("ChaserAI", $"captura — {name}", this);
        OnTargetCaught?.Invoke();
    }

    /// <summary>Permite nova captura se a entrada em combate falhou (ex.: load bloqueado).</summary>
    public void ResetCatchStateForCombatRetry()
    {
        hasCaughtTarget = false;
        OnCatchStateReset?.Invoke();
    }

    // ------------------------------------------------------------------
    // API para sistemas externos
    // ------------------------------------------------------------------

    /// <summary>
    /// Troca o alvo perseguido (chamado pelo ChaserWorld quando o personagem Em Jogo muda).
    /// </summary>
    public void SetTarget(Transform newTarget)
    {
        Target = newTarget;

        if (isActiveAndEnabled)
        {
            perceptionSensor.Activate(Target, settings);
        }
    }

    /// <summary>
    /// Teleporta o chaser e o devolve a Wandering (nunca direto a Chasing).
    /// </summary>
    public void Relocate(Vector3 newPosition)
    {
        TeleportTo(newPosition);
        EnterWandering();
        perceptionSensor.ClearResult();
        OnRelocated?.Invoke();
    }

    /// <summary>
    /// Força o chaser a ir até <paramref name="position"/> como se fosse a última posição
    /// vista do alvo (estado Investigating). Ignorado se já estiver perseguindo ou congelado.
    /// Se enxergar o alvo no caminho, vira Chasing normalmente.
    /// </summary>
    public bool ForceInvestigate(Vector3 position)
    {
        if (!HasBegun || IsFrozen || hasCaughtTarget || CurrentState == ChaserState.Chasing)
        {
            return false;
        }

        lastKnownTargetPosition = KeepOutsideSafeArea(position);
        EnterInvestigating();
        return true;
    }

    /// <summary>
    /// Congela o chaser: para o movimento e suspende a máquina de estados (timers de
    /// investigação e detecção de travamento também pausam). Mantém o estado atual,
    /// então <see cref="Unfreeze"/> retoma exatamente de onde parou. Idempotente.
    /// </summary>
    public void Freeze()
    {
        if (IsFrozen)
        {
            return;
        }

        IsFrozen = true;

        if (movement != null)
        {
            movement.SetMoveDirection(Vector3.zero);
            movement.SetSprinting(false);
        }

        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
    }

    /// <summary>Descongela o chaser e retoma o estado em que estava. Idempotente.</summary>
    public void Unfreeze()
    {
        if (!IsFrozen)
        {
            return;
        }

        IsFrozen = false;

        // O tempo parado não pode contar como "sem progresso".
        ResetStuckDetection();

        if (HasBegun && movement != null)
        {
            movement.SetSprinting(CurrentState == ChaserState.Chasing && settings.sprintWhileChasing);
        }
    }

    // ------------------------------------------------------------------
    // Utilitários
    // ------------------------------------------------------------------

    /// <summary>
    /// Move o chaser instantaneamente de forma coerente com a física: posiciona o Rigidbody
    /// (evita glitch de interpolação), zera a velocidade herdada e para o comando de movimento.
    /// </summary>
    private void TeleportTo(Vector3 position)
    {
        transform.position = position;

        if (body != null)
        {
            body.position = position;
            body.linearVelocity = Vector3.zero;
        }

        movement.SetMoveDirection(Vector3.zero);
        ResetStuckDetection();
    }

    /// <summary>
    /// Se o destino cai dentro da área segura (+ margem), leva-o para a borda externa.
    /// O validador impede de entrar lá, então um destino dentro dela nunca seria alcançado.
    /// </summary>
    private Vector3 KeepOutsideSafeArea(Vector3 position)
    {
        CircularZone area = world != null ? world.SafeArea : null;
        if (area == null)
        {
            return position;
        }

        // Folga para que "chegou" (arrivalThreshold) aconteça fora do alcance do validador.
        float minRadius = area.Radius + world.SafeAreaMargin + settings.arrivalThreshold + 0.5f;

        Vector3 delta = position - area.Center;
        delta.y = 0f;

        if (delta.sqrMagnitude >= minRadius * minRadius)
        {
            return position;
        }

        Vector3 outward = delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector3.right;
        Vector3 result = area.Center + outward * minRadius;
        result.y = position.y;
        return result;
    }

    private void ResetStuckDetection()
    {
        stuckSamplePosition = transform.position;
        stuckSampleTimer = 0f;
        stuckSeconds = 0f;
    }

    /// <summary>
    /// Chamar a cada FixedUpdate enquanto o chaser DEVERIA estar se movendo. Mede o deslocamento a cada
    /// <see cref="ChaserSettings.stuckCheckInterval"/>; devolve true quando ficou
    /// <see cref="ChaserSettings.stuckGiveUpTime"/> segundos sem progresso.
    /// </summary>
    private bool IsStuck()
    {
        stuckSampleTimer += Time.fixedDeltaTime;
        if (stuckSampleTimer < settings.stuckCheckInterval)
        {
            return false;
        }

        stuckSampleTimer = 0f;

        Vector3 delta = transform.position - stuckSamplePosition;
        delta.y = 0f;
        stuckSamplePosition = transform.position;

        if (delta.magnitude >= settings.stuckMinProgress)
        {
            stuckSeconds = 0f;
            return false;
        }

        stuckSeconds += settings.stuckCheckInterval;
        if (stuckSeconds < settings.stuckGiveUpTime)
        {
            return false;
        }

        stuckSeconds = 0f;
        return true;
    }

    private Vector3 DirectionTo(Vector3 worldPosition)
    {
        Vector3 flatDelta = worldPosition - transform.position;
        flatDelta.y = 0f;
        return flatDelta.sqrMagnitude > 0.0001f ? flatDelta.normalized : Vector3.zero;
    }

    /// <summary>Direção até o destino já desviada do companheiro (se houver um no caminho).</summary>
    private Vector3 MoveDirectionTo(Vector3 destination)
    {
        Vector3 desired = DirectionTo(destination);
        return SteerAroundCompanion(desired, destination);
    }

    // ------------------------------------------------------------------
    // Desvio do Companheiro
    // ------------------------------------------------------------------

    /// <summary>
    /// Se o companheiro está no caminho (a até <see cref="companionLookAhead"/> metros),
    /// gira a direção em passos até achar uma livre, preferindo o lado já escolhido para
    /// não alternar de lado a cada frame. Se nenhum ângulo é livre, mantém a direção original.
    ///
    /// Se o próprio destino está dentro do raio do companheiro, não desvia: senão o chaser
    /// nunca chegaria nele (a colisão física do companheiro continua valendo).
    /// </summary>
    private Vector3 SteerAroundCompanion(Vector3 desired, Vector3 destination)
    {
        if (!avoidCompanion || companion == null || desired == Vector3.zero)
        {
            return desired;
        }

        Vector3 companionPos = companion.position;

        Vector3 destToCompanion = companionPos - destination;
        destToCompanion.y = 0f;
        if (destToCompanion.sqrMagnitude <= companionAvoidRadius * companionAvoidRadius)
        {
            return desired;
        }

        Vector3 delta = destination - transform.position;
        delta.y = 0f;
        float distanceToDestination = delta.magnitude;

        if (!IsBlockedByCompanion(desired, companionPos, distanceToDestination))
        {
            return desired;
        }

        float step = Mathf.Max(1f, companionAvoidAngleStep);

        for (float angle = step; angle <= companionMaxAvoidAngle; angle += step)
        {
            // Primeiro o lado preferido, depois o oposto.
            Vector3 preferred = Quaternion.AngleAxis(angle * avoidSide, Vector3.up) * desired;
            if (!IsBlockedByCompanion(preferred, companionPos, distanceToDestination))
            {
                return preferred;
            }

            Vector3 opposite = Quaternion.AngleAxis(-angle * avoidSide, Vector3.up) * desired;
            if (!IsBlockedByCompanion(opposite, companionPos, distanceToDestination))
            {
                avoidSide = -avoidSide;
                return opposite;
            }
        }

        return desired;
    }

    /// <summary>
    /// True se andar na direção <paramref name="direction"/> passa a menos de
    /// <see cref="companionAvoidRadius"/> do companheiro, dentro do alcance de checagem.
    /// Companheiro atrás do chaser nunca bloqueia.
    /// </summary>
    private bool IsBlockedByCompanion(Vector3 direction, Vector3 companionPos, float distanceToDestination)
    {
        Vector3 toCompanion = companionPos - transform.position;
        toCompanion.y = 0f;

        float along = Vector3.Dot(toCompanion, direction);
        if (along <= 0f)
        {
            return false;
        }

        float reach = Mathf.Min(companionLookAhead, distanceToDestination);
        float t = Mathf.Min(along, reach);

        Vector3 closestPoint = direction * t;
        return (toCompanion - closestPoint).sqrMagnitude < companionAvoidRadius * companionAvoidRadius;
    }

    private bool HasArrivedAt(Vector3 worldPosition)
    {
        Vector3 flatDelta = worldPosition - transform.position;
        flatDelta.y = 0f;
        return flatDelta.sqrMagnitude <= settings.arrivalThreshold * settings.arrivalThreshold;
    }

    private void LogStateChange(string stateName)
    {
        if (enableStateDebugLogs)
        {
            Debug.Log($"[ChaserAI] {name} -> {stateName}", this);
        }
    }

    // Se o jogo congelar o tempo (Time.timeScale = 0), FixedUpdate para e nenhum chaser se move.
    [ContextMenu("Debug/Forçar Unfreeze")]
    private void DebugForceUnfreeze()
    {
        Time.timeScale = 1f;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (!avoidCompanion || companion == null)
        {
            return;
        }

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(companion.position, companionAvoidRadius);
    }
#endif
}