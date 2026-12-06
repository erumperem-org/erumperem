using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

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
///
/// No Editor, o Inspector mostra a contagem e o estado de cada boss, e permite SIMULAR outra
/// quantidade de derrotados em Play Mode (ver <see cref="BossProgressManagerEditor"/>, no fim deste arquivo).
/// A simulação só altera o que o manager informa: não mexe nos bosses nem nos saves.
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

#if UNITY_EDITOR
    // Simulação do Inspector: quando ativa, substitui a contagem de derrotados (sem tocar em bosses/saves).
    private bool debugOverrideActive;
    private int debugOverrideValue;

    public bool DebugOverrideActive => debugOverrideActive;

    /// <summary>Simula a quantidade de derrotados (limitada ao total). Dispara o evento se a contagem mudar.</summary>
    public void DebugSetDefeatedOverride(int value)
    {
        debugOverrideActive = true;
        debugOverrideValue = value;
        CountFromMemory();
    }

    /// <summary>Desliga a simulação e volta à contagem real dos bosses.</summary>
    public void DebugClearOverride()
    {
        debugOverrideActive = false;
        CountFromMemory();
    }
#endif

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
#if UNITY_EDITOR
        if (debugOverrideActive)
        {
            defeated = Mathf.Clamp(debugOverrideValue, 0, total);
        }
#endif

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

    /// <summary>
    /// Inspector do <see cref="BossProgressManager"/>: mostra a contagem e o estado de cada boss,
    /// e permite simular a quantidade de derrotados em Play Mode.
    /// Nada disto entra no build: o bloco inteiro é compilado só no Editor.
    /// </summary>
    [CustomEditor(typeof(BossProgressManager))]
    public class BossProgressManagerEditor : Editor
    {
        private static readonly Color DefeatedColor = new Color(0.45f, 0.85f, 0.45f);
        private static readonly Color NotDefeatedColor = new Color(0.95f, 0.5f, 0.5f);

        // Mantém os números atualizados na tela enquanto o jogo roda.
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Progresso (Play Mode)", EditorStyles.boldLabel);

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Entre em Play Mode para ver a contagem e simular a quantidade de derrotados.",
                    MessageType.Info);
                return;
            }

            var manager = (BossProgressManager)target;

            EditorGUILayout.LabelField("Derrotados / Total", $"{manager.DefeatedCount} / {manager.TotalCount}");

            DrawBossStates();
            EditorGUILayout.Space(4f);
            DrawSimulation(manager);
        }

        /// <summary>Uma linha por boss da lista: id e se está derrotado (estado real, não o simulado).</summary>
        private void DrawBossStates()
        {
            SerializedProperty list = serializedObject.FindProperty("bosses");

            EditorGUI.indentLevel++;
            for (int i = 0; i < list.arraySize; i++)
            {
                var boss = list.GetArrayElementAtIndex(i).objectReferenceValue as BossInteractable;
                if (boss == null)
                {
                    continue;
                }

                string label = string.IsNullOrEmpty(boss.BossId) ? boss.name : $"{boss.name} ({boss.BossId})";

                Color previous = GUI.contentColor;
                GUI.contentColor = boss.IsDefeated ? DefeatedColor : NotDefeatedColor;
                EditorGUILayout.LabelField(label, boss.IsDefeated ? "Derrotado" : "Não derrotado");
                GUI.contentColor = previous;
            }
            EditorGUI.indentLevel--;
        }

        private void DrawSimulation(BossProgressManager manager)
        {
            if (manager.TotalCount <= 0)
            {
                EditorGUILayout.HelpBox("Nenhum boss válido na lista: nada para simular.", MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField("Simulação", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            int newValue = EditorGUILayout.IntSlider("Derrotados (simulado)", manager.DefeatedCount, 0, manager.TotalCount);
            if (EditorGUI.EndChangeCheck())
            {
                manager.DebugSetDefeatedOverride(newValue);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("-1"))
                {
                    manager.DebugSetDefeatedOverride(Mathf.Max(0, manager.DefeatedCount - 1));
                }

                if (GUILayout.Button("+1"))
                {
                    manager.DebugSetDefeatedOverride(Mathf.Min(manager.TotalCount, manager.DefeatedCount + 1));
                }

                using (new EditorGUI.DisabledScope(!manager.DebugOverrideActive))
                {
                    if (GUILayout.Button("Limpar simulação"))
                    {
                        manager.DebugClearOverride();
                    }
                }
            }

            if (manager.DebugOverrideActive)
            {
                EditorGUILayout.HelpBox(
                    "Simulação ativa: a contagem acima é fictícia. Os bosses e os saves não foram alterados " +
                    "(a lista mostra o estado real), e só quem escuta o BossProgressManager reage.",
                    MessageType.Warning);
            }
        }
    }
#endif
}