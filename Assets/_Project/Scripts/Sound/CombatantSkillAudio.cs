using System;
using Erumperem.Combat;
using UnityEngine;
using UnityEngine.Audio;

namespace Systems.Audio
{
    [Serializable]
    public class SkillAudioMapping
    {
        [Tooltip("A ID exata da skill (ex: 'Slash', 'Shoot', 'Fireball')")]
        public string skillId;
        
        [Tooltip("Variações do som. O sistema escolherá uma aleatoriamente para não ficar repetitivo.")]
        public AudioClip[] skillClips;
        
        [Range(0f, 2f)] public float volume = 1f;
        
        [Tooltip("Opcional: Arraste o osso ou a ponta da arma (ex: cano do revólver).")]
        public Transform emissionBone;
    }

    [Serializable]
    public class MuzzlePoint
    {
        [Tooltip("Valor do campo String do Animation Event PlayMuzzleFlash (ex.: Revolver, Shotgun, Rifle).")]
        public string id;

        [Tooltip("Empty na frente do cano. O flash nasce na posição dele e sai na direção do eixo azul (Z).")]
        public Transform point;
    }

    public class CombatantSkillAudio : MonoBehaviour
    {
        [Header("Mixer Routing")]
        [Tooltip("Arraste o grupo SFX do seu AudioMixer para respeitar as configurações de volume.")]
        public AudioMixerGroup sfxMixerGroup;

        [Header("Skill Sounds Dictionary")]
        [Tooltip("Mapeie as skills específicas DESTE personagem para os seus sons correspondentes.")]
        public SkillAudioMapping[] skillSounds;

        [Header("Auto (eventos de combate)")]
        [Tooltip("Toca sozinho, sem Animation Event: o som da skill usada (mapeado pelo skillId; skill sem mapeamento fica muda), \"HitTaken\" ao tomar dano e \"Death\" ao morrer.")]
        public bool autoPlayFromCombatEvents;

        [Header("Muzzle Flash (usado pelas skills com muzzleFlash marcado)")]
        [Tooltip("Um empty por arma. O Animation Event PlayMuzzleFlash usa o id para escolher qual.")]
        public MuzzlePoint[] muzzlePoints;
        [Tooltip("Material do clarão (alpha blend).")]
        public Material muzzleFlashMaterial;
        [Tooltip("Material macio para faíscas e fumaça.")]
        public Material muzzleSoftMaterial;
        public float muzzleFlashScale = 1f;

        [Header("3D Settings")]
        public float minDistance = 2f;
        public float maxDistance = 20f;
        [SerializeField, Range(0.1f, 3f)] private float _pitch = 1f;

        private AudioSource _audioSource;
        private Transform _emitterTransform;
        private CombatSessionHub _hub;
        private CombatCapsuleTag _capsuleTag;

        private void Awake()
        {
            // Cria um objeto filho dedicado apenas para o áudio. 
            // Assim podemos movê-lo para a arma sem mover o personagem inteiro.
            GameObject emitterGO = new GameObject("SkillAudioEmitter");
            _emitterTransform = emitterGO.transform;
            _emitterTransform.SetParent(transform);
            _emitterTransform.localPosition = Vector3.zero;

            _audioSource = emitterGO.AddComponent<AudioSource>();
            
            // Força a matemática do 3D Space
            _audioSource.spatialBlend = 1f;
            _audioSource.dopplerLevel = 0f;
            _audioSource.pitch = _pitch;
            _audioSource.rolloffMode = AudioRolloffMode.Linear;
            _audioSource.minDistance = minDistance;
            _audioSource.maxDistance = maxDistance;
            _audioSource.playOnAwake = false;
            _audioSource.outputAudioMixerGroup = sfxMixerGroup;
        }

        private void OnEnable()
        {
            if (!autoPlayFromCombatEvents) return;

            _capsuleTag = GetComponentInParent<CombatCapsuleTag>() ?? GetComponentInChildren<CombatCapsuleTag>(true);
            _hub = FindFirstObjectByType<CombatSessionHub>();
            if (_hub == null || _capsuleTag == null) return;

            _hub.OnCombatSkillExecutionPresentationStarted += HandleSkillStarted;
            _hub.OnCombatantPresentationHitTaken += HandleHitTaken;
            _hub.OnCombatantPresentationDeath += HandleDeath;
        }

        private void OnDisable()
        {
            if (_hub == null) return;

            _hub.OnCombatSkillExecutionPresentationStarted -= HandleSkillStarted;
            _hub.OnCombatantPresentationHitTaken -= HandleHitTaken;
            _hub.OnCombatantPresentationDeath -= HandleDeath;
            _hub = null;
        }

        private void HandleSkillStarted(string actorCombatantId, string targetCombatantId, string skillId)
        {
            if (actorCombatantId == _capsuleTag.combatantId) PlaySkillSound(skillId);
        }

        private void HandleHitTaken(string combatantId)
        {
            if (combatantId == _capsuleTag.combatantId) PlaySkillSound("HitTaken");
        }

        private void HandleDeath(string combatantId)
        {
            if (combatantId == _capsuleTag.combatantId) PlaySkillSound("Death");
        }

        /// <summary>
        /// Pode ser chamado via Animation Events ou por um script visual do personagem.
        /// Procura a skill na lista deste personagem e toca o som se existir.
        /// </summary>
        public void PlaySkillSound(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return;

            SkillAudioMapping mapping = Array.Find(skillSounds, x => x.skillId == skillId);
            
            if (mapping != null && mapping.skillClips != null && mapping.skillClips.Length > 0)
            {
                // Move o emissor dinamicamente para o cano da arma (se definido)
                if (mapping.emissionBone != null)
                {
                    _emitterTransform.position = mapping.emissionBone.position;
                }
                else
                {
                    _emitterTransform.localPosition = Vector3.zero;
                }

                // Sorteia matematicamente uma variação da lista de sons desta skill
                AudioClip clipToPlay = mapping.skillClips[UnityEngine.Random.Range(0, mapping.skillClips.Length)];

                _audioSource.PlayOneShot(clipToPlay, mapping.volume);
            }
        }

        /// <summary>
        /// Animation Event no frame exato do disparo (string = id de um item de <see cref="muzzlePoints"/>).
        /// Independente do som, pra o clarão acompanhar o frame do tiro.
        /// </summary>
        public void PlayMuzzleFlash(string muzzleId)
        {
            if (string.IsNullOrEmpty(muzzleId) || muzzlePoints == null) return;

            var muzzle = Array.Find(muzzlePoints, x => x != null && x.point != null && x.id == muzzleId);
            if (muzzle == null) return;

            MuzzleFlashVfx.Spawn(
                muzzle.point.position,
                muzzle.point.forward,
                muzzleFlashMaterial,
                muzzleSoftMaterial,
                muzzleFlashScale);
        }
    }
}
