using System;
using System.Collections.Generic;
using Erumperem.Combat.Tokens;
using UnityEngine;

namespace Erumperem.Combat
{
    public enum CombatSkillVfxTiming
    {
        /// <summary>Quando a apresentação da skill começa (junto com a animação de ataque).</summary>
        OnSkillStart = 0,
        /// <summary>No Animation Event <c>Impact</c> do clip de ataque (fallback: início, se não houver Animator).</summary>
        OnImpact = 1,
    }

    public enum CombatSkillVfxTarget
    {
        Caster = 0,
        Target = 1,
    }

    [Serializable]
    public sealed class CombatSkillVfxEntry
    {
        public GameObject vfxPrefab;
        public CombatSkillVfxTiming timing = CombatSkillVfxTiming.OnSkillStart;
        public CombatSkillVfxTarget spawnAt = CombatSkillVfxTarget.Caster;

        [Tooltip("Container do corpo (Head_1_VFX_Container etc.). Se não existir, usa a raiz da unidade.")]
        public TokenStatusVfxSocketSlot socket = TokenStatusVfxSocketSlot.Root;

        public Vector3 localOffset = Vector3.zero;

        [Tooltip("Se true, o VFX segue o socket (vira filho). Se false, fica parado no mundo.")]
        public bool attachToSocket;

        [Tooltip("Segundos até destruir a instância. 0 = não destruir.")]
        public float destroyAfterSeconds = 5f;
    }

    [Serializable]
    public sealed class CombatSkillVfxBinding
    {
        [Tooltip("Deve coincidir com SkillDefinition.Id (ex.: buck_innate_active2).")]
        public string skillId = "";

        [Tooltip("Se true, os VFX padrão da entidade NÃO tocam para esta skill (só os desta lista).")]
        public bool replaceDefaultVfx;

        public List<CombatSkillVfxEntry> vfx = new();
    }

    /// <summary>
    /// Spawna VFX quando a entidade usa uma skill: <see cref="defaultSkillVfx"/> em toda ação,
    /// mais VFX específicos por skill em <see cref="skillVfxBindings"/> (somam ou substituem os padrão).
    /// Colocar no prefab de batalha da entidade (mesma hierarquia do <see cref="CombatCapsuleTag"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatSkillVfxSpawner : MonoBehaviour
    {
        [SerializeField] private CombatSessionHub combatSessionHub;

        [Tooltip("Tocam em toda skill usada por esta entidade.")]
        [SerializeField] private List<CombatSkillVfxEntry> defaultSkillVfx = new();

        [Tooltip("VFX extras (ou substitutos) para skills específicas.")]
        [SerializeField] private List<CombatSkillVfxBinding> skillVfxBindings = new();

        private CombatCapsuleTag _capsuleTag;
        private CombatAttackImpactRelay _impactRelay;
        private readonly List<(CombatSkillVfxEntry entry, string targetId)> _pendingImpactVfx = new();

        private void Awake()
        {
            _capsuleTag = GetComponentInParent<CombatCapsuleTag>() ?? GetComponentInChildren<CombatCapsuleTag>(true);
            if (combatSessionHub == null)
            {
                combatSessionHub = FindFirstObjectByType<CombatSessionHub>();
            }

            var animator = GetComponentInChildren<Animator>(true);
            if (animator != null && !animator.TryGetComponent(out _impactRelay))
            {
                _impactRelay = animator.gameObject.AddComponent<CombatAttackImpactRelay>();
            }
        }

        private void OnEnable()
        {
            if (combatSessionHub != null)
            {
                combatSessionHub.OnCombatSkillExecutionPresentationStarted += HandleSkillStarted;
            }

            if (_impactRelay != null)
            {
                _impactRelay.Impacted += HandleImpact;
            }
        }

        private void OnDisable()
        {
            if (combatSessionHub != null)
            {
                combatSessionHub.OnCombatSkillExecutionPresentationStarted -= HandleSkillStarted;
            }

            if (_impactRelay != null)
            {
                _impactRelay.Impacted -= HandleImpact;
            }

            _pendingImpactVfx.Clear();
        }

        private void HandleSkillStarted(string actorCombatantId, string targetCombatantId, string skillId)
        {
            if (_capsuleTag == null || actorCombatantId != _capsuleTag.combatantId)
            {
                return;
            }

            _pendingImpactVfx.Clear();
            var binding = FindBinding(skillId);
            if (binding == null || !binding.replaceDefaultVfx)
            {
                QueueOrSpawn(defaultSkillVfx, targetCombatantId);
            }

            if (binding != null)
            {
                QueueOrSpawn(binding.vfx, targetCombatantId);
            }
        }

        private void HandleImpact()
        {
            foreach (var (entry, targetId) in _pendingImpactVfx)
            {
                Spawn(entry, targetId);
            }

            _pendingImpactVfx.Clear();
        }

        private void QueueOrSpawn(List<CombatSkillVfxEntry> entries, string targetCombatantId)
        {
            if (entries == null)
            {
                return;
            }

            foreach (var entry in entries)
            {
                if (entry == null || entry.vfxPrefab == null)
                {
                    continue;
                }

                if (entry.timing == CombatSkillVfxTiming.OnImpact && _impactRelay != null)
                {
                    _pendingImpactVfx.Add((entry, targetCombatantId));
                }
                else
                {
                    Spawn(entry, targetCombatantId);
                }
            }
        }

        private CombatSkillVfxBinding FindBinding(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId) || skillVfxBindings == null)
            {
                return null;
            }

            foreach (var binding in skillVfxBindings)
            {
                if (binding != null && string.Equals(binding.skillId?.Trim(), skillId, StringComparison.Ordinal))
                {
                    return binding;
                }
            }

            return null;
        }

        private void Spawn(CombatSkillVfxEntry entry, string targetCombatantId)
        {
            var unitRoot = entry.spawnAt == CombatSkillVfxTarget.Target
                ? FindUnitRoot(targetCombatantId)
                : (_capsuleTag != null ? _capsuleTag.transform : transform);
            if (unitRoot == null)
            {
                return;
            }

            var socket = FindDescendantNamed(unitRoot, TokenStatusVfxSocketNames.Resolve(entry.socket)) ?? unitRoot;
            var position = socket.position + unitRoot.rotation * entry.localOffset;
            var rotation = unitRoot.rotation * entry.vfxPrefab.transform.localRotation;

            var instance = entry.attachToSocket
                ? Instantiate(entry.vfxPrefab, position, rotation, socket)
                : Instantiate(entry.vfxPrefab, position, rotation);
            if (entry.destroyAfterSeconds > 0f)
            {
                Destroy(instance, entry.destroyAfterSeconds);
            }
        }

        private static Transform FindUnitRoot(string combatantId)
        {
            if (string.IsNullOrEmpty(combatantId))
            {
                return null;
            }

            foreach (var tag in FindObjectsByType<CombatCapsuleTag>(FindObjectsSortMode.None))
            {
                if (tag.combatantId == combatantId)
                {
                    return tag.transform;
                }
            }

            return null;
        }

        private static Transform FindDescendantNamed(Transform root, string targetName)
        {
            if (string.IsNullOrEmpty(targetName))
            {
                return null;
            }

            for (var childIndex = 0; childIndex < root.childCount; childIndex++)
            {
                var child = root.GetChild(childIndex);
                if (child.name == targetName)
                {
                    return child;
                }

                var nested = FindDescendantNamed(child, targetName);
                if (nested != null)
                {
                    return nested;
                }
            }

            return null;
        }
    }
}
