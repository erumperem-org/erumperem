using UnityEngine;
using BarSystem.Core;
using BarSystem.Config;
using BarSystem.Behaviors;
using BarSystem.View;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace BarSystem.Bars.Health
{
    /// <summary>
    /// Variante de HealthBarInstaller usada pelo PlayableCharacters: monta a
    /// mesma composição de BarModel + RegenBehavior opcional + View, mas NÃO
    /// persiste o próprio estado via IBarStateRepository. A vida faz parte
    /// dos dados salvos do personagem (junto com posição/rotação/etc.),
    /// gerenciada por um sistema externo - ver LoadState/GetSaveState
    /// abaixo, que esse sistema deve usar (a ser discutido depois).
    ///
    /// Sempre inicia nos valores padrão do BarConfigSO. Se houver estado
    /// salvo para restaurar, o sistema externo deve chamar LoadState()
    /// logo após este componente inicializar.
    ///
    /// No Editor, o Inspector ganha uma seção para simular dano e cura em Play Mode
    /// (ver <see cref="PlayableCharacterHealthBarInstallerEditor"/>, no fim deste arquivo).
    /// </summary>
    public class PlayableCharacterHealthBarInstaller : MonoBehaviour
    {
        [SerializeField] private BarConfigSO _config;
        [SerializeField] private UISliderBarView _sliderView;

        [Header("Regeneration (Optional)")]
        [SerializeField] private bool _useRegen = false;
        [SerializeField] private float _regenPerSecond = 2f;

        [Header("Smoothing (Optional)")]
        [SerializeField] private bool _useSmoothing = true;
        [SerializeField] private float _smoothingSpeed = 6f;

        private BarController _controller;
        private SmoothedBarView _smoothedView;

        public BarModel Model { get; private set; }

        private void Awake()
        {
            // Sem IBarStateRepository aqui: sempre começa nos valores
            // padrão do BarConfigSO. Restaurar um estado salvo é
            // responsabilidade do sistema externo, via LoadState().
            Model = new BarModel(_config.Id, _config.MinDefault, _config.MaxDefault, _config.CurrentDefault);
            _controller = new BarController(Model);

            if (_useRegen)
                _controller.AddBehavior(new RegenBehavior(_regenPerSecond));

            IBarView view = _sliderView;
            if (_useSmoothing)
            {
                _smoothedView = new SmoothedBarView(_sliderView, _smoothingSpeed);
                view = _smoothedView;
            }

            _controller.AddView(view);
        }

        private void Update()
        {
            _controller.Tick(Time.deltaTime);
            _smoothedView?.Tick(Time.deltaTime);
        }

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
            // Sem repository.Save() aqui - o sistema externo decide quando
            // e onde persistir, chamando GetSaveState() no momento certo.
            _controller.Dispose();
        }
    }

#if UNITY_EDITOR
    /// <summary>
    /// Inspector do <see cref="PlayableCharacterHealthBarInstaller"/> com uma seção de teste:
    /// mostra a vida atual e permite aplicar dano e cura com um valor configurável.
    /// Os botões só funcionam em Play Mode (o BarModel é criado no Awake).
    /// Nada disto entra no build: o bloco inteiro é compilado só no Editor.
    /// </summary>
    [CustomEditor(typeof(PlayableCharacterHealthBarInstaller))]
    [CanEditMultipleObjects]
    public class PlayableCharacterHealthBarInstallerEditor : Editor
    {
        private const string AmountSessionKey = "PlayableCharacterHealthBarInstaller.SimulationAmount";
        private const float DefaultAmount = 10f;

        // Mantém a vida atualizada na tela enquanto o jogo roda.
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Simulação (Play Mode)", EditorStyles.boldLabel);

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Entre em Play Mode para simular dano e cura.", MessageType.Info);
                return;
            }

            var installer = (PlayableCharacterHealthBarInstaller)target;
            if (installer.Model == null)
            {
                EditorGUILayout.HelpBox("O BarModel ainda não foi criado (Awake não rodou neste objeto).", MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField("Vida", $"{(float)installer.Model.Current:0.##} / {(float)installer.Model.Max:0.##}");

            float amount = SessionState.GetFloat(AmountSessionKey, DefaultAmount);
            float newAmount = Mathf.Max(0f, EditorGUILayout.FloatField("Quantidade", amount));
            if (!Mathf.Approximately(newAmount, amount))
            {
                SessionState.SetFloat(AmountSessionKey, newAmount);
                amount = newAmount;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.backgroundColor = new Color(1f, 0.55f, 0.55f);
                if (GUILayout.Button("Dano"))
                {
                    ForEachTarget(t => t.ApplyDamage(amount));
                }

                GUI.backgroundColor = new Color(0.55f, 1f, 0.55f);
                if (GUILayout.Button("Cura"))
                {
                    ForEachTarget(t => t.ApplyHeal(amount));
                }

                GUI.backgroundColor = Color.white;
            }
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