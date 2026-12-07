using UnityEngine;

/// <summary>
/// Passos dos personagens jogáveis guiados pela própria animação: toca o SFX quando o ciclo dos estados
/// Walk/Run do Animator passa por uma fase de passo. Não depende de Animation Events nos clips (que se perdem
/// quando o clip é reexportado), nem de um AnimationSoundEmitter no modelo.
/// Adicionado sozinho pelo <see cref="PlayableCharacterAnimation"/>.
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayableCharacterFootsteps : MonoBehaviour
{
    private static readonly int WalkState = Animator.StringToHash("Walk");
    private static readonly int RunState = Animator.StringToHash("Run");

    [Tooltip("Fases (0-1) do ciclo de Walk/Run em que cai um passo. Padrão: um passo a cada metade do ciclo.")]
    [SerializeField] private float[] stepPhases = { 0.25f, 0.75f };

    [Range(0f, 1f)] [SerializeField] private float mainVolume = 0.25f;
    [Range(0f, 1f)] [SerializeField] private float companionVolume = 0.08f;

    private Animator _animator;
    private CharacterStateExposed _characterState;
    private PlayableCharacters _character;
    private int _lastStateHash;
    private float _lastPhase;

    public void Initialize(Animator animator, CharacterStateExposed characterState)
    {
        _animator = animator;
        _characterState = characterState;
        _character = GetComponentInParent<PlayableCharacters>();
    }

    private void Update()
    {
        if (_animator == null || AudioManager.instance == null) return;

        for (var layer = 0; layer < _animator.layerCount; layer++)
        {
            if (layer > 0 && _animator.GetLayerWeight(layer) <= 0f) continue;

            var info = _animator.GetCurrentAnimatorStateInfo(layer);
            var hash = info.shortNameHash;
            if (hash != WalkState && hash != RunState) continue;

            var phase = info.normalizedTime - Mathf.Floor(info.normalizedTime);
            if (hash == _lastStateHash)
            {
                foreach (var step in stepPhases)
                {
                    if (Crossed(_lastPhase, phase, step))
                    {
                        PlayStep();
                        break;
                    }
                }
            }

            _lastStateHash = hash;
            _lastPhase = phase;
            return;
        }

        _lastStateHash = 0;
    }

    private static bool Crossed(float previous, float current, float step)
    {
        if (current >= previous) return previous < step && step <= current;
        return step > previous || step <= current; // ciclo deu a volta
    }

    private void PlayStep()
    {
        var id = _character != null ? _character.CharacterId : string.Empty;
        // Matsuda ainda não tem SFX próprio de passo: usa o do Wulfric.
        var soundName = string.Equals(id, "Matsuda", System.StringComparison.OrdinalIgnoreCase)
            ? "FootstepWulfric"
            : "Footstep" + id;

        var isMain = _character == null || _character.CurrentState == CharacterState.InGame;
        AudioManager.instance.PlaySFX(soundName, isMain ? mainVolume : companionVolume);
    }
}
