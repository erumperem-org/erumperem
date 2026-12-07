using UnityEngine;
using BarSystem.Core;
using BarSystem.Config;
using BarSystem.View;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace BarSystem.Bars.Health
{
    /// <summary>
    /// Variante de HealthBarInstaller usada pelo PlayableCharacters: monta a
    /// mesma composição de BarModel + View, mas NÃO persiste o próprio
    /// estado via IBarStateRepository. A vida faz parte dos dados salvos do
    /// personagem (junto com posição/rotação/etc.), gerenciada por um
    /// sistema externo - ver LoadState/GetSaveState abaixo, que esse
    /// sistema deve usar (a ser discutido depois).
    ///
    /// Regeneração: quando "Use Regen" está marcado e um Hub está
    /// atribuído, este componente escuta os eventos do Hub e regenera
    /// enquanto o jogador estiver dentro da área segura, parando ao sair.
    ///
    /// Sempre inicia nos valores padrão do BarConfigSO. Se houver estado
    /// salvo para restaurar, o sistema externo deve chamar LoadState()
    /// logo após este componente inicializar.
    ///
    /// No Editor, o Inspector ganha uma seção para simular dano, cura e regen em Play Mode
    /// (ver <see cref="PlayableCharacterHealthBarInstallerEditor"/>, no fim deste arquivo).
    /// </summary>
    public class PlayableCharacterHealthBarInstaller : MonoBehaviour
    {
        [SerializeField] private BarConfigSO _config;
        [SerializeField] private UISliderBarView _sliderView;

        [Header("Regeneration (Optional)")]
        [SerializeField] private bool _useRegen = false;
        [SerializeField] private float _regenPerSecond = 2f;
        [Tooltip("Hub cujos eventos ligam/desligam a regeneração. Obrigatório para o regen funcionar.")]
        [SerializeField] private Hub _hub;

        [Header("Smoothing (Optional)")]
        [SerializeField] private bool _useSmoothing = true;
        [SerializeField] private float _smoothingSpeed = 6f;

        private BarController _controller;
        private SmoothedBarView _smoothedView;
        private bool _regenActive;

        public BarModel Model { get; private set; }

        /// <summary>Indica se a regeneração está ativada no momento (independente de "Use Regen").</summary>
        public bool IsRegenActive => _regenActive;

        /// <summary>Hub atribuído (pode ser nulo). Exposto para consulta, ex: pelo Inspector de teste.</summary>
        public Hub Hub => _hub;

        private void Awake()
        {
            // Sem IBarStateRepository aqui: sempre começa nos valores
            // padrão do BarConfigSO. Restaurar um estado salvo é
            // responsabilidade do sistema externo, via LoadState().
            Model = new BarModel(_config.Id, _config.MinDefault, _config.MaxDefault, _config.CurrentDefault);
            _controller = new BarController(Model);

            IBarView view = _sliderView;
            if (_useSmoothing)
            {
                _smoothedView = new SmoothedBarView(_sliderView, _smoothingSpeed);
                view = _smoothedView;
            }

            _controller.AddView(view);
        }

        private void OnEnable()
        {
            if (_hub == null)
            {
                return;
            }

            _hub.OnPlayerEnteredSafeArea += HandleHubEntered;
            _hub.OnPlayerExitedSafeArea += HandleHubExited;

            // Sincroniza com o estado atual do Hub, caso o jogador já
            // esteja dentro quando este componente é habilitado.
            _regenActive = _hub.IsTargetInside;
        }

        private void Update()
        {
            _controller.Tick(Time.deltaTime);
            _smoothedView?.Tick(Time.deltaTime);

            if (_useRegen && _regenActive && _regenPerSecond > 0f)
            {
                Model.ApplyDelta(_regenPerSecond * Time.deltaTime);
            }
        }

        private void HandleHubEntered() => _regenActive = true;
        private void HandleHubExited() => _regenActive = false;

        /// <summary>
        /// Liga/desliga a regeneração manualmente (útil para testes no Inspector).
        /// Os eventos do Hub voltam a sobrescrever este estado quando disparam.
        /// </summary>
        public void SetRegenActive(bool active) => _regenActive = active;

        public void ApplyDamage(float amount) => Model.ApplyDelta(-amount);
        public void ApplyHeal(float amount) => Model.ApplyDelta(amount);

        /// <summary>
        /// Ponto de entrada para o sistema externo de save/load restaurar o
        /// estado de vida deste personagem. Max é aplicado antes de Current,
        /// para o clamping respeitar corretamente um Max diferente do
        /// configurado no BarConfigSO no momento do save.
        /// </summary>
        public void LoadState(float max, float current)
        {
            Model.SetMax(max);
            Model.SetCurrent(current);
        }

        /// <summary>
        /// Ponto de saída para o sistema externo de save/load obter o
        /// estado atual a persistir.
        /// </summary>
        public BarSaveData GetSaveState()
        {
            return new BarSaveData(Model.Id, Model.Current, Model.Max);
        }

        private void OnDisable()
        {
            if (_hub != null)
            {
                _hub.OnPlayerEnteredSafeArea -= HandleHubEntered;
                _hub.OnPlayerExitedSafeArea -= HandleHubExited;
            }

            _regenActive = false;

            // Sem repository.Save() aqui - o sistema externo decide quando
            // e onde persistir, chamando GetSaveState() no momento certo.
            _controller.Dispose();
        }
    }

#if UNITY_EDITOR
    /// <summary>
    /// Inspector do <see cref="PlayableCharacterHealthBarInstaller"/>.
    ///
    /// Fora do Play Mode: avisos de configuração (referências faltando, regen sem Hub).
    /// Em Play Mode: barra de vida, status do regen/Hub, dano/cura com quantidade
    /// configurável, atalhos de porcentagem e controle manual do regen.
    /// Nada disto entra no build: o bloco inteiro é compilado só no Editor.
    /// </summary>
    [CustomEditor(typeof(PlayableCharacterHealthBarInstaller))]
    [CanEditMultipleObjects]
    public class PlayableCharacterHealthBarInstallerEditor : Editor
    {
        private const string AmountSessionKey = "PlayableCharacterHealthBarInstaller.SimulationAmount";
        private const float DefaultAmount = 10f;

        private static readonly float[] QuickAmounts = { 5f, 10f, 25f, 50f };
        private static readonly float[] QuickPercents = { 0.25f, 0.5f, 0.75f };

        private static readonly Color DamageColor = new Color(1f, 0.55f, 0.55f);
        private static readonly Color HealColor = new Color(0.55f, 1f, 0.55f);
        private static readonly Color NeutralColor = new Color(0.75f, 0.85f, 1f);

        private SerializedProperty _config;
        private SerializedProperty _sliderView;
        private SerializedProperty _useRegen;
        private SerializedProperty _hub;

        private void OnEnable()
        {
            _config = serializedObject.FindProperty("_config");
            _sliderView = serializedObject.FindProperty("_sliderView");
            _useRegen = serializedObject.FindProperty("_useRegen");
            _hub = serializedObject.FindProperty("_hub");
        }

        // Mantém a vida atualizada na tela enquanto o jogo roda.
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            serializedObject.Update();
            DrawConfigurationWarnings();

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Simulação (Play Mode)", EditorStyles.boldLabel);

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Entre em Play Mode para simular dano, cura e regeneração.", MessageType.Info);
                return;
            }

            var installer = (PlayableCharacterHealthBarInstaller)target;
            if (installer.Model == null)
            {
                EditorGUILayout.HelpBox("O BarModel ainda não foi criado (Awake não rodou neste objeto).", MessageType.Warning);
                return;
            }

            if (targets.Length > 1)
            {
                EditorGUILayout.HelpBox(
                    $"{targets.Length} objetos selecionados: os valores abaixo são do objeto ativo, " +
                    "mas as ações são aplicadas a todos.", MessageType.None);
            }

            DrawHealthBar(installer);
            DrawRegenStatus(installer);

            EditorGUILayout.Space(4f);
            float amount = DrawAmountField();
            DrawDamageHealButtons(amount);

            EditorGUILayout.Space(2f);
            DrawQuickActions();

            EditorGUILayout.Space(4f);
            DrawRegenControls();
        }

        // ---------- Avisos de configuração (valem também fora do Play Mode) ----------

        private void DrawConfigurationWarnings()
        {
            if (_config != null && _config.objectReferenceValue == null && !_config.hasMultipleDifferentValues)
            {
                EditorGUILayout.HelpBox("Config (BarConfigSO) não atribuído: o Awake vai falhar.", MessageType.Error);
            }

            if (_sliderView != null && _sliderView.objectReferenceValue == null && !_sliderView.hasMultipleDifferentValues)
            {
                EditorGUILayout.HelpBox("Slider View não atribuído: a barra não será exibida.", MessageType.Error);
            }

            bool useRegen = _useRegen != null && _useRegen.boolValue;
            bool hasHub = _hub != null && _hub.objectReferenceValue != null;

            if (useRegen && !hasHub)
            {
                EditorGUILayout.HelpBox("Use Regen está marcado, mas nenhum Hub foi atribuído: a regeneração nunca será ativada.", MessageType.Warning);
            }
            else if (!useRegen && hasHub)
            {
                EditorGUILayout.HelpBox("Um Hub está atribuído, mas Use Regen está desmarcado: o personagem não vai regenerar.", MessageType.Info);
            }
        }

        // ---------- Informação em Play Mode ----------

        private static void DrawHealthBar(PlayableCharacterHealthBarInstaller installer)
        {
            float current = (float)installer.Model.Current;
            float max = (float)installer.Model.Max;
            float fraction = max > 0f ? Mathf.Clamp01(current / max) : 0f;

            Rect rect = EditorGUILayout.GetControlRect(false, 20f);
            EditorGUI.ProgressBar(rect, fraction, $"{current:0.##} / {max:0.##}  ({fraction * 100f:0}%)");
        }

        private void DrawRegenStatus(PlayableCharacterHealthBarInstaller installer)
        {
            bool useRegen = _useRegen != null && _useRegen.boolValue;

            string regenText;
            if (!useRegen)
            {
                regenText = "Desabilitada (Use Regen desmarcado)";
            }
            else
            {
                regenText = installer.IsRegenActive ? "Ativa" : "Inativa";
            }

            EditorGUILayout.LabelField("Regeneração", regenText);

            if (installer.Hub != null)
            {
                EditorGUILayout.LabelField("Jogador no Hub", installer.Hub.IsTargetInside ? "Sim" : "Não");
            }
        }

        // ---------- Controles ----------

        private static float DrawAmountField()
        {
            float amount = SessionState.GetFloat(AmountSessionKey, DefaultAmount);

            using (new EditorGUILayout.HorizontalScope())
            {
                float newAmount = Mathf.Max(0f, EditorGUILayout.FloatField("Quantidade", amount));

                foreach (float preset in QuickAmounts)
                {
                    if (GUILayout.Button(preset.ToString("0"), GUILayout.Width(32f)))
                    {
                        newAmount = preset;
                    }
                }

                if (!Mathf.Approximately(newAmount, amount))
                {
                    SessionState.SetFloat(AmountSessionKey, newAmount);
                    amount = newAmount;
                    GUI.FocusControl(null);
                }
            }

            return amount;
        }

        private void DrawDamageHealButtons(float amount)
        {
            Color previous = GUI.backgroundColor;

            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.backgroundColor = DamageColor;
                if (GUILayout.Button("Dano", GUILayout.Height(24f)))
                {
                    ForEachTarget(t => t.ApplyDamage(amount));
                }

                GUI.backgroundColor = HealColor;
                if (GUILayout.Button("Cura", GUILayout.Height(24f)))
                {
                    ForEachTarget(t => t.ApplyHeal(amount));
                }
            }

            GUI.backgroundColor = previous;
        }

        private void DrawQuickActions()
        {
            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = NeutralColor;

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Zerar"))
                {
                    ForEachTarget(t => SetHealthPercent(t, 0f));
                }

                foreach (float percent in QuickPercents)
                {
                    float p = percent;
                    if (GUILayout.Button($"{p * 100f:0}%"))
                    {
                        ForEachTarget(t => SetHealthPercent(t, p));
                    }
                }

                if (GUILayout.Button("Encher"))
                {
                    ForEachTarget(t => SetHealthPercent(t, 1f));
                }
            }

            GUI.backgroundColor = previous;
        }

        private void DrawRegenControls()
        {
            EditorGUILayout.LabelField("Regen manual (teste)", EditorStyles.miniBoldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Forçar regen ON"))
                {
                    ForEachTarget(t => t.SetRegenActive(true));
                }

                if (GUILayout.Button("Forçar regen OFF"))
                {
                    ForEachTarget(t => t.SetRegenActive(false));
                }
            }

            EditorGUILayout.HelpBox(
                "Só tem efeito com Use Regen marcado. Os eventos do Hub sobrescrevem este estado quando disparam.",
                MessageType.None);
        }

        // ---------- Helpers ----------

        /// <summary>
        /// Leva a vida para uma fração do Max (0 a 1) via ApplyDelta,
        /// que já respeita o clamping do BarModel.
        /// </summary>
        private static void SetHealthPercent(PlayableCharacterHealthBarInstaller installer, float percent)
        {
            float current = (float)installer.Model.Current;
            float max = (float)installer.Model.Max;
            installer.Model.ApplyDelta(max * Mathf.Clamp01(percent) - current);
        }

        /// <summary>Aplica a ação a todos os objetos selecionados (suporta seleção múltipla).</summary>
        private void ForEachTarget(System.Action<PlayableCharacterHealthBarInstaller> action)
        {
            foreach (Object selected in targets)
            {
                var installer = selected as PlayableCharacterHealthBarInstaller;
                if (installer != null && installer.Model != null)
                {
                    action(installer);
                }
            }
        }
    }
#endif
}