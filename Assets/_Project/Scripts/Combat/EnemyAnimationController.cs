using System;
using System.Collections;
using DG.Tweening;
using Game.Core.Domain;
using UnityEngine;

namespace Erumperem.Combat
{
    [Serializable]
    public sealed class NamedEnemySfx
    {
        [Tooltip("Nome usado no Animation Event EnemySfx (string). Ex.: Heal.")]
        public string name;
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("Fade-in em segundos (0 = sem fade).")]
        public float fadeInSeconds;
    }

    [DisallowMultipleComponent]
    public sealed class EnemyAnimationController : MonoBehaviour
    {
        [SerializeField] private Animator unitAnimator;

        [Header("Animator state names (Base Layer)")]
        [SerializeField] private string idleStateName = "Idle";
        [SerializeField] private string attackStateName = "Attack";
        [Tooltip("Usado para Strong e Strong Special quando o controller tem este estado; senão toca Attack.")]
        [SerializeField] private string hardAttackStateName = "HardAttack";
        [SerializeField] private string hitTakenStateName = "HitTaken";
        [SerializeField] private string deathStateName = "Death";

        [SerializeField] private float crossFadeSeconds = 0.08f;

        [Header("Duração quando o clip não é encontrado pelo nome")]
        [SerializeField] private float attackClipLengthFallbackSeconds = 2f;
        [SerializeField] private float hitTakenClipLengthFallbackSeconds = 0.5f;
        [SerializeField] private float deathClipLengthFallbackSeconds = 2f;

        [Header("Mortes: encolher após o clip")]
        [SerializeField] private float deathDespawnPunchDurationSeconds = 0.12f;
        [SerializeField] private Vector3 deathDespawnPunchScale = new(0.12f, 0.18f, 0.12f);
        [SerializeField] private int deathDespawnPunchVibrato = 6;
        [SerializeField] private float deathDespawnPunchElasticity = 0.45f;
        [SerializeField] private float deathDespawnScaleDownDurationSeconds = 0.35f;

        [Header("Hit Taken VFX")]
        [SerializeField] private GameObject hitTakenVfxPrefab;
        [SerializeField] private Vector3 hitTakenVfxOffset = Vector3.zero;
        [SerializeField] private bool destroySpawnedHitVfx = true;
        [SerializeField] private float destroyHitVfxAfterSeconds = 5f;

        [Header("SFX (opcional; vazio = silêncio)")]
[Tooltip("Toca no início do turno do inimigo, antes do ataque.")]
[SerializeField] private AudioClip[] idleSfx;
[SerializeField] private AudioClip[] attackSfx;
[Tooltip("Strong / Strong Special. Vazio = usa attackSfx.")]
[SerializeField] private AudioClip[] hardAttackSfx;
[SerializeField] private AudioClip[] hitTakenSfx;
[SerializeField] private AudioClip[] deathSfx;
[Range(0f, 1f)] [SerializeField] private float sfxVolume = 1f;
[Tooltip("Tempo máximo entre o idle e o som de ataque (usa o tamanho do idle se for menor).")]
[SerializeField] private float maxIdleToAttackSfxDelaySeconds = 0.8f;
[Tooltip("Fade-in do som de ataque forte, em segundos (0 = sem fade).")]
[SerializeField] private float hardAttackSfxFadeInSeconds = 0.3f;
[Tooltip("Fade-in do som de ataque normal, em segundos (0 = sem fade).")]
[SerializeField] private float attackSfxFadeInSeconds = 0.15f;
[Tooltip("Pitch dos SFX do inimigo (<1 = mais grave).")]
[Range(0.5f, 1.5f)] [SerializeField] private float sfxPitch = 0.6f;
[Tooltip("Variação de pitch: cada play usa sfxPitch × (1 − x) ou × (1 + x). O mesmo clip+variação não repete em seguida.")]
[Range(0f, 0.2f)] [SerializeField] private float sfxPitchVariation = 0.04f;
[Header("SFX por Animation Event (EnemySfx)")]
[Tooltip("Se ligado, idle/ataque/ataque forte NÃO tocam sozinhos no início do ataque: só quando o Animation Event EnemySfx (idle, attack, hardattack) disparar.")]
[SerializeField] private bool attackSfxFromAnimationEvents;
[Tooltip("Sons extras chamados pelo nome no Animation Event EnemySfx (ex.: Heal da fada).")]
[SerializeField] private NamedEnemySfx[] customSfx = Array.Empty<NamedEnemySfx>();
[Header("Passos (Animation Event \"Footstep\")")]
[Tooltip("Um por passo; o evento Footstep nas animações toca um destes. Vazio = sem som de passo.")]
[SerializeField] private AudioClip[] footstepSfx;
[Range(0f, 1f)] [SerializeField] private float footstepVolume = 0.3f;
[Tooltip("Pitch de cada passo, em ordem e repetindo: sfxPitch × (1 + valor). Padrão: um mais agudo, o normal e três mais graves seguidos.")]
[SerializeField] private float[] footstepPitchPattern = { 0.1f, 0f, -0.08f, -0.16f, -0.24f };
[Tooltip("Variação aleatória pequena somada a cada passo, pra não soar mecânico.")]
[Range(0f, 0.1f)] [SerializeField] private float footstepPitchJitter = 0.015f;
[Tooltip("Passos usam um alcance 3D mais curto que os outros SFX: o volume cai mais rápido com a distância da câmera.")]
[SerializeField] private float footstepMinDistance = 1f;
[SerializeField] private float footstepMaxDistance = 12f;
[Header("SFX 3D")]
[Range(0f, 1f)] [SerializeField] private float sfxSpatialBlend = 1f;
[SerializeField] private float sfxMinDistance = 1f;
[SerializeField] private float sfxMaxDistance = 25f;

private readonly System.Collections.Generic.Dictionary<AudioClip[], AudioSource> _sfxSources = new();
private readonly System.Collections.Generic.Dictionary<AudioClip[], int> _lastSfxPick = new();
private int _footstepIndex;
private Coroutine _attackSfxRoutine;
private Coroutine _attackReturnToIdleRoutine;
        private Coroutine _deathVisualRoutine;
        private Coroutine _hitTakenReturnToIdleRoutine;
        private bool _deathVisualSequenceStarted;
        private bool _deathVisualSequenceFinished;

        public bool IsDeathVisualSequenceFinished => _deathVisualSequenceFinished;

        private void Awake()
        {
            if (unitAnimator == null)
            {
                unitAnimator = GetComponentInChildren<Animator>(true);
            }

            if (unitAnimator != null && !unitAnimator.TryGetComponent<EnemyAnimationEventRelay>(out _))
            {
                unitAnimator.gameObject.AddComponent<EnemyAnimationEventRelay>();
            }
        }

        /// <summary>
        /// Animation Event <c>EnemySfx</c> (string): idle, attack, hardattack, hit, death, footstep
        /// ou o nome de um item de <see cref="customSfx"/>.
        /// </summary>
        public void PlaySfxEvent(string sfxName)
        {
            if (string.IsNullOrEmpty(sfxName)) return;

            switch (sfxName.Trim().ToLowerInvariant())
            {
                case "idle": PlaySfx(idleSfx); return;
                case "attack": PlaySfx(attackSfx, attackSfxFadeInSeconds); return;
                case "hardattack":
                    var hasHard = hardAttackSfx != null && hardAttackSfx.Length > 0;
                    PlaySfx(hasHard ? hardAttackSfx : attackSfx, hasHard ? hardAttackSfxFadeInSeconds : attackSfxFadeInSeconds);
                    return;
                case "hit":
                case "hittaken": PlaySfx(hitTakenSfx); return;
                case "death": PlaySfx(deathSfx); return;
                case "footstep": PlayFootstep(); return;
            }

            if (customSfx == null) return;
            foreach (var named in customSfx)
            {
                if (named != null && string.Equals(named.name, sfxName, StringComparison.OrdinalIgnoreCase))
                {
                    PlaySfx(named.clips, named.fadeInSeconds, named.volume);
                    return;
                }
            }
        }

        /// <summary>Chamado pelo EnemyAnimationEventRelay (Animation Event Footstep): um passo, pitch sempre diferente do anterior.</summary>
        public void PlayFootstep()
        {
            if (footstepSfx == null || footstepSfx.Length == 0) return;

            var clip = footstepSfx[UnityEngine.Random.Range(0, footstepSfx.Length)];
            if (clip == null) return;

            if (!_sfxSources.TryGetValue(footstepSfx, out var source) || source == null)
            {
                source = CreateSfxSource();
                source.minDistance = footstepMinDistance;
                source.maxDistance = footstepMaxDistance;
                _sfxSources[footstepSfx] = source;
            }

            var pattern = footstepPitchPattern;
            var offset = pattern != null && pattern.Length > 0 ? pattern[_footstepIndex++ % pattern.Length] : 0f;
            offset += UnityEngine.Random.Range(-footstepPitchJitter, footstepPitchJitter);
            source.pitch = sfxPitch * (1f + offset);
            source.PlayOneShot(clip, footstepVolume);
        }

        private void OnDisable()
        {
            StopPresentationCoroutines();
            transform.DOKill(false);
            foreach (var src in _sfxSources.Values) if (src != null) DOTween.Kill(src);
            if (unitAnimator != null)
            {
                unitAnimator.speed = 1f;
            }
        }

        public void SetPlaybackSpeed(float speedMultiplier)
        {
            if (unitAnimator != null)
            {
                unitAnimator.speed = Mathf.Max(0.1f, speedMultiplier);
            }
        }

        public void ResetPlaybackSpeed()
        {
            if (unitAnimator != null)
            {
                unitAnimator.speed = 1f;
            }
        }

        public float ComputeAttackPresentationDurationSeconds(float marginSeconds, SkillRole skillRole = SkillRole.None)
        {
            return Mathf.Max(
                0.05f,
                TryResolveClipLengthSeconds(ResolveAttackStateName(skillRole), attackClipLengthFallbackSeconds) + marginSeconds);
        }

        /// <summary>
        /// Strong e Strong Special tocam HardAttack quando o Animator tem esse estado; o resto toca Attack.
        /// </summary>
        public string ResolveAttackStateName(SkillRole skillRole)
        {
            var isHeavyRole = skillRole == SkillRole.Strong || skillRole == SkillRole.StrongSpecial;
            if (isHeavyRole &&
                unitAnimator != null &&
                !string.IsNullOrEmpty(hardAttackStateName) &&
                unitAnimator.HasState(0, Animator.StringToHash(hardAttackStateName)))
            {
                return hardAttackStateName;
            }

            return attackStateName;
        }

        public float ComputeHitTakenPresentationDurationSeconds(float marginSeconds)
        {
            return Mathf.Max(0.05f, TryResolveClipLengthSeconds(hitTakenStateName, hitTakenClipLengthFallbackSeconds) + marginSeconds);
        }

        public float ComputeDeathPresentationWaitSeconds(float marginAfterClipSeconds)
        {
            return Mathf.Max(0.05f, TryResolveClipLengthSeconds(deathStateName, deathClipLengthFallbackSeconds) + marginAfterClipSeconds);
        }

        /// <summary>Clip de morte + margem + punch + encolher, em segundos de velocidade 1x.</summary>
        public float ComputeDeathVisualSequenceTotalSeconds(float marginAfterClipSeconds)
        {
            return ComputeDeathPresentationWaitSeconds(marginAfterClipSeconds) +
                   deathDespawnPunchDurationSeconds +
                   deathDespawnScaleDownDurationSeconds;
        }

        public void NotifyAttackPresentationBegin(
            float holdAttackStateSeconds,
            float speedMultiplier = 1f,
            SkillRole skillRole = SkillRole.None)
        {
            if (_deathVisualSequenceStarted || unitAnimator == null)
            {
                return;
            }

            StopAttackReturnRoutine();
            if (!attackSfxFromAnimationEvents)
            {
                StartAttackSfx(skillRole, speedMultiplier);
            }

            SetPlaybackSpeed(speedMultiplier);
            unitAnimator.CrossFade(
                ResolveAttackStateName(skillRole),
                crossFadeSeconds / Mathf.Max(0.1f, speedMultiplier),
                0,
                0f);
            _attackReturnToIdleRoutine = StartCoroutine(AttackHoldThenIdleRoutine(holdAttackStateSeconds));
        }

        public void NotifyHitTakenPresentationBegin(float holdHitTakenStateSeconds, float speedMultiplier = 1f)
        {
            if (_deathVisualSequenceStarted || unitAnimator == null)
            {
                return;
            }

            StopHitTakenReturnRoutine();
            PlaySfx(hitTakenSfx);
            SpawnHitTakenVfx();
            SetPlaybackSpeed(speedMultiplier);
            unitAnimator.CrossFade(hitTakenStateName, crossFadeSeconds / Mathf.Max(0.1f, speedMultiplier), 0, 0f);
            _hitTakenReturnToIdleRoutine = StartCoroutine(HitTakenHoldThenIdleRoutine(holdHitTakenStateSeconds));
        }

        private void SpawnHitTakenVfx()
        {
            if (hitTakenVfxPrefab == null) return;

            var spawnedVfx = Instantiate(hitTakenVfxPrefab, transform.position + hitTakenVfxOffset, Quaternion.identity);
            if (destroySpawnedHitVfx)
            {
                Destroy(spawnedVfx, destroyHitVfxAfterSeconds);
            }
        }

        public void EnsureDeathVisualSequenceStarted(float marginAfterClipSeconds, float speedMultiplier = 1f)
        {
            if (_deathVisualSequenceStarted || unitAnimator == null) return;

            _deathVisualSequenceStarted = true;
            StopAttackReturnRoutine();
            PlaySfx(deathSfx);
            SetPlaybackSpeed(speedMultiplier);
            unitAnimator.CrossFade(deathStateName, crossFadeSeconds / Mathf.Max(0.1f, speedMultiplier), 0, 0f);
            var waitSeconds = (ComputeDeathPresentationWaitSeconds(marginAfterClipSeconds)) / Mathf.Max(0.1f, speedMultiplier);
            _deathVisualRoutine = StartCoroutine(DeathWaitThenDespawnRoutine(waitSeconds, speedMultiplier));
        }

        private void StopPresentationCoroutines()
        {
            StopAttackReturnRoutine();
            if (_attackSfxRoutine != null)
            {
                StopCoroutine(_attackSfxRoutine);
                _attackSfxRoutine = null;
            }
            if (_deathVisualRoutine != null)
            {
                StopCoroutine(_deathVisualRoutine);
                _deathVisualRoutine = null;
            }
        }

        private void StartAttackSfx(SkillRole skillRole, float speedMultiplier)
        {
            if (_attackSfxRoutine != null)
            {
                StopCoroutine(_attackSfxRoutine);
            }

            _attackSfxRoutine = StartCoroutine(AttackSfxRoutine(skillRole, speedMultiplier));
        }

        private IEnumerator AttackSfxRoutine(SkillRole skillRole, float speedMultiplier)
        {
            var idleClip = PlaySfx(idleSfx);
            if (idleClip != null)
            {
                var delay = Mathf.Min(idleClip.length, maxIdleToAttackSfxDelaySeconds);
                yield return new WaitForSeconds(delay / Mathf.Max(0.1f, speedMultiplier));
            }

            var heavy = ResolveAttackStateName(skillRole) == hardAttackStateName &&
                        hardAttackSfx != null && hardAttackSfx.Length > 0;
            PlaySfx(heavy ? hardAttackSfx : attackSfx, heavy ? hardAttackSfxFadeInSeconds : attackSfxFadeInSeconds);
            _attackSfxRoutine = null;
        }

        private AudioClip PlaySfx(AudioClip[] clips, float fadeInSeconds = 0f, float volumeScale = 1f)
        {
            if (clips == null || clips.Length == 0) return null;

            // Escolhe (clip, variação baixa/alta) sem repetir a combinação anterior desta lista.
            var last = _lastSfxPick.TryGetValue(clips, out var previous) ? previous : -1;
            int pick;
            var guard = 0;
            do
            {
                pick = UnityEngine.Random.Range(0, clips.Length * 2);
            } while ((pick == last || clips[pick / 2] == null) && ++guard < 32);

            var clip = clips[pick / 2];
            if (clip == null) return null;
            _lastSfxPick[clips] = pick;

            if (!_sfxSources.TryGetValue(clips, out var source) || source == null)
            {
                source = CreateSfxSource();
                _sfxSources[clips] = source;
            }

            source.pitch = sfxPitch * (pick % 2 == 0 ? 1f - sfxPitchVariation : 1f + sfxPitchVariation);

            if (fadeInSeconds <= 0f)
            {
                source.PlayOneShot(clip, sfxVolume * volumeScale);
                return clip;
            }

            DOTween.Kill(source);
            source.clip = clip;
            source.volume = 0f;
            source.Play();
            DOTween.To(() => source.volume, v => source.volume = v, sfxVolume * volumeScale, fadeInSeconds)
                .SetTarget(source);
            return clip;
        }

        private AudioSource CreateSfxSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.pitch = sfxPitch;
            source.spatialBlend = sfxSpatialBlend;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = sfxMinDistance;
            source.maxDistance = sfxMaxDistance;
            if (AudioManager.instance != null && AudioManager.instance.sfxSource != null)
            {
                source.outputAudioMixerGroup = AudioManager.instance.sfxSource.outputAudioMixerGroup;
            }

            return source;
        }

        private void StopAttackReturnRoutine()
        {
            if (_attackReturnToIdleRoutine != null)
            {
                StopCoroutine(_attackReturnToIdleRoutine);
                _attackReturnToIdleRoutine = null;
            }
        }

        private void StopHitTakenReturnRoutine()
        {
            if (_hitTakenReturnToIdleRoutine != null)
            {
                StopCoroutine(_hitTakenReturnToIdleRoutine);
                _hitTakenReturnToIdleRoutine = null;
            }
        }

        private IEnumerator AttackHoldThenIdleRoutine(float holdAttackStateSeconds)
        {
            yield return new WaitForSeconds(holdAttackStateSeconds);
            _attackReturnToIdleRoutine = null;
            ResetPlaybackSpeed();
            if (!_deathVisualSequenceStarted && unitAnimator != null)
            {
                unitAnimator.CrossFade(idleStateName, crossFadeSeconds, 0, 0f);
            }
        }

        private IEnumerator HitTakenHoldThenIdleRoutine(float holdHitTakenStateSeconds)
        {
            yield return new WaitForSeconds(holdHitTakenStateSeconds);
            _hitTakenReturnToIdleRoutine = null;
            ResetPlaybackSpeed();
            if (!_deathVisualSequenceStarted && unitAnimator != null)
            {
                unitAnimator.CrossFade(idleStateName, crossFadeSeconds, 0, 0f);
            }
        }

        private IEnumerator DeathWaitThenDespawnRoutine(float waitBeforeShrinkSeconds, float speedMultiplier)
        {
            yield return new WaitForSeconds(waitBeforeShrinkSeconds);
            var despawnTweenId = GetInstanceID();
            transform.DOKill(false);
            float punchDur = deathDespawnPunchDurationSeconds / Mathf.Max(0.1f, speedMultiplier);
            transform.DOPunchScale(
                    deathDespawnPunchScale,
                    punchDur,
                    deathDespawnPunchVibrato,
                    deathDespawnPunchElasticity)
                .SetId(despawnTweenId)
                .SetLink(gameObject)
                .OnComplete(() => PlayDeathScaleDownTween(speedMultiplier));
            _deathVisualRoutine = null;
        }

        private void PlayDeathScaleDownTween(float speedMultiplier)
        {
            var despawnTweenId = GetInstanceID();
            transform.DOKill(false);
            float scaleDownDur = deathDespawnScaleDownDurationSeconds / Mathf.Max(0.1f, speedMultiplier);
            transform.DOScale(Vector3.zero, scaleDownDur)
                .SetEase(Ease.InCubic)
                .SetId(despawnTweenId)
                .SetLink(gameObject)
                .OnComplete(FinishDeathVisualSequence);
        }

        private void FinishDeathVisualSequence()
        {
            _deathVisualSequenceFinished = true;
            gameObject.SetActive(false);
        }

        private float TryResolveClipLengthSeconds(string stateOrClipName, float fallbackDurationSeconds)
        {
            if (unitAnimator == null || unitAnimator.runtimeAnimatorController == null)
            {
                return fallbackDurationSeconds;
            }

            var animationClips = unitAnimator.runtimeAnimatorController.animationClips;
            if (animationClips == null || animationClips.Length == 0)
            {
                return fallbackDurationSeconds;
            }

            foreach (var animationClip in animationClips)
            {
                if (animationClip != null &&
                    string.Equals(animationClip.name, stateOrClipName, StringComparison.OrdinalIgnoreCase))
                {
                    return animationClip.length;
                }
            }

            foreach (var animationClip in animationClips)
            {
                if (animationClip != null &&
                    animationClip.name.IndexOf(stateOrClipName, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return animationClip.length;
                }
            }

            return fallbackDurationSeconds;
        }
    }
}