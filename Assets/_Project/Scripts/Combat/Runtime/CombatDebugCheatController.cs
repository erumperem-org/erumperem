using System;
using Erumperem.Combat.HealthBars;
using Game.Core.Models;
using UnityEngine;

namespace Erumperem.Combat.Runtime
{
    /// <summary>
    /// Debug combat cheats toggled from <see cref="InputManager"/> during battle.
    /// </summary>
    public sealed class CombatDebugCheatController
    {
        public static event Action<string, bool> OnCheatToggled;
        public static event Action<string> OnCheatExecuted;

        private const string InfiniteAllyHealthCheatDisplayName = "Vida Infinita";
        private const string DoubleAllyDamageCheatDisplayName = "Dano Dobrado (x2)";
        private const string KillAllEnemiesCheatDisplayName = "Eliminar Todos os Inimigos";
        private const string KillAllAlliesCheatDisplayName = "Eliminar Todos os Aliados";
        private const string InstakillHoveredCheatDisplayName = "Instakill";

        private readonly CombatSessionRuntime _session;
        private readonly CombatUnitVisualSynchronizer _unitVisualSynchronizer;
        private readonly float _enemyDeathClipMarginSeconds;

        public CombatDebugCheatController(
            CombatSessionRuntime session,
            CombatUnitVisualSynchronizer unitVisualSynchronizer,
            float enemyDeathClipMarginSeconds)
        {
            _session = session;
            _unitVisualSynchronizer = unitVisualSynchronizer;
            _enemyDeathClipMarginSeconds = enemyDeathClipMarginSeconds;
        }

        public void ToggleInfiniteAllyHealthCheat()
        {
            if (_session.State == null)
            {
                Debug.LogWarning("Cheat F9 ignorado: combate ainda não está pronto.");
                return;
            }

            if (_session.BattleEnded)
            {
                Debug.Log("Cheat F9 ignorado: combate já terminou.");
                return;
            }

            if (_session.IsInfiniteAllyHealthCheatActive)
            {
                DisableInfiniteAllyHealthCheat(restoreSavedHealth: true);
                Debug.Log("Cheat F9: vida infinita dos aliados DESLIGADA — HP restaurado ao valor anterior.");
                return;
            }

            SnapshotAllyHealthForInfiniteHealthCheat();
            _session.IsInfiniteAllyHealthCheatActive = true;
            _session.State.AlliesHaveInfiniteHealth = true;
            Debug.Log("Cheat F9: vida infinita dos aliados LIGADA.");
            OnCheatToggled?.Invoke(InfiniteAllyHealthCheatDisplayName, true);
        }

        public void ToggleDoubleAllyDamageCheat()
        {
            if (_session.State == null)
            {
                Debug.LogWarning("Cheat F10 ignorado: combate ainda não está pronto.");
                return;
            }

            if (_session.BattleEnded)
            {
                Debug.Log("Cheat F10 ignorado: combate já terminou.");
                return;
            }

            if (_session.IsDoubleAllyDamageCheatActive)
            {
                DisableDoubleAllyDamageCheat();
                Debug.Log("Cheat F10: dano ×2 dos aliados DESLIGADO.");
                return;
            }

            _session.IsDoubleAllyDamageCheatActive = true;
            _session.State.AllyOutgoingDamageMultiplier = 2.0;
            Debug.Log("Cheat F10: dano ×2 dos aliados LIGADO.");
            OnCheatToggled?.Invoke(DoubleAllyDamageCheatDisplayName, true);
        }

        public void DebugKillAllEnemiesInstantly(Action clearSkillBarSelection)
        {
            if (_session.State == null)
            {
                Debug.LogWarning("Cheat F6 ignorado: combate ainda não está pronto.");
                return;
            }

            if (_session.BattleEnded)
            {
                Debug.Log("Cheat F6 ignorado: combate já terminou.");
                return;
            }

            var killedAtLeastOne = false;
            foreach (var enemy in _session.State.Enemies)
            {
                if (enemy.Health.IsDead)
                {
                    continue;
                }

                enemy.Health.CurrentHp = 0;
                enemy.Health.IsDead = true;
                killedAtLeastOne = true;
                _session.Simulator.EmitCombatantDied(_session.State, enemy.Identity.Id);

                if (_unitVisualSynchronizer.TryGetAnimationController(
                        enemy.Identity.Id,
                        out var enemyAnimationController))
                {
                    enemyAnimationController.EnsureDeathVisualSequenceStarted(_enemyDeathClipMarginSeconds);
                }
            }

            if (!killedAtLeastOne)
            {
                Debug.Log("Cheat F6 ignorado: todos os inimigos já estavam mortos.");
                return;
            }

            Debug.Log("Cheat F6 acionado: inimigos mortos instantaneamente para testar a tela de vitória.");
            OnCheatExecuted?.Invoke(KillAllEnemiesCheatDisplayName);
            _session.NeedsPlayerInput = false;
            _session.PendingPlayerActor = null;
            clearSkillBarSelection?.Invoke();
        }

        public void DebugKillAllAlliesInstantly(Action clearSkillBarSelection)
        {
            if (_session.State == null)
            {
                Debug.LogWarning("Cheat F7 ignorado: combate ainda não está pronto.");
                return;
            }

            if (_session.BattleEnded)
            {
                Debug.Log("Cheat F7 ignorado: combate já terminou.");
                return;
            }

            var killedAtLeastOne = false;
            foreach (var ally in _session.State.Allies)
            {
                if (ally.Health.IsDead)
                {
                    continue;
                }

                ally.Health.CurrentHp = 0;
                ally.Health.IsDead = true;
                killedAtLeastOne = true;
                _session.Simulator.EmitCombatantDied(_session.State, ally.Identity.Id);

                if (_unitVisualSynchronizer.TryGetAnimationController(
                        ally.Identity.Id,
                        out var allyAnimationController))
                {
                    allyAnimationController.EnsureDeathVisualSequenceStarted(_enemyDeathClipMarginSeconds);
                }
            }

            if (!killedAtLeastOne)
            {
                Debug.Log("Cheat F7 ignorado: todos os aliados já estavam mortos.");
                return;
            }

            Debug.Log("Cheat F7 acionado: aliados mortos instantaneamente para testar a tela de derrota.");
            OnCheatExecuted?.Invoke(KillAllAlliesCheatDisplayName);
            _session.NeedsPlayerInput = false;
            _session.PendingPlayerActor = null;
            clearSkillBarSelection?.Invoke();
        }

        /// <returns>true se o alvo foi morto.</returns>
        public bool DebugKillCombatantInstantly(Combatant target, Action clearSkillBarSelection)
        {
            if (_session.State == null)
            {
                Debug.LogWarning("Cheat I ignorado: combate ainda não está pronto.");
                return false;
            }

            if (_session.BattleEnded)
            {
                Debug.Log("Cheat I ignorado: combate já terminou.");
                return false;
            }

            if (target == null || target.Health.IsDead)
            {
                Debug.Log("Cheat I ignorado: nenhuma entidade viva sob o cursor.");
                return false;
            }

            target.Health.CurrentHp = 0;
            target.Health.IsDead = true;
            _session.Simulator.EmitCombatantDied(_session.State, target.Identity.Id);

            if (_unitVisualSynchronizer.TryGetAnimationController(target.Identity.Id, out var animationController))
            {
                animationController.EnsureDeathVisualSequenceStarted(_enemyDeathClipMarginSeconds);
            }

            Debug.Log($"Cheat I acionado: {target.Identity.Id} morto instantaneamente.");
            OnCheatExecuted?.Invoke(InstakillHoveredCheatDisplayName);

            if (_session.PendingPlayerActor == target)
            {
                _session.NeedsPlayerInput = false;
                _session.PendingPlayerActor = null;
            }

            clearSkillBarSelection?.Invoke();
            return true;
        }

        public void ClearAllCombatCheats()
        {
            DisableInfiniteAllyHealthCheat(restoreSavedHealth: true);
            DisableDoubleAllyDamageCheat();
        }

        private void SnapshotAllyHealthForInfiniteHealthCheat()
        {
            _session.AllyHealthBeforeInfiniteHealthCheat.Clear();
            foreach (var ally in _session.State.Allies)
            {
                _session.AllyHealthBeforeInfiniteHealthCheat[ally.Identity.Id] =
                    new CombatSessionRuntime.AllyHealthCheatSnapshot(ally.Health.CurrentHp, ally.Health.IsDead);
            }
        }

        private void DisableInfiniteAllyHealthCheat(bool restoreSavedHealth)
        {
            var wasActive = _session.IsInfiniteAllyHealthCheatActive;
            _session.IsInfiniteAllyHealthCheatActive = false;
            if (_session.State != null)
            {
                _session.State.AlliesHaveInfiniteHealth = false;
            }

            if (!restoreSavedHealth || _session.State == null)
            {
                _session.AllyHealthBeforeInfiniteHealthCheat.Clear();
                NotifyCheatDisabledIfWasActive(wasActive, InfiniteAllyHealthCheatDisplayName);
                return;
            }

            foreach (var ally in _session.State.Allies)
            {
                if (!_session.AllyHealthBeforeInfiniteHealthCheat.TryGetValue(ally.Identity.Id, out var snapshot))
                {
                    continue;
                }

                ally.Health.CurrentHp = Math.Max(0, Math.Min(snapshot.CurrentHp, ally.Health.MaxHp));
                ally.Health.IsDead = snapshot.IsDead;
                ally.Health.IsDeathblowPending = false;
            }

            _session.AllyHealthBeforeInfiniteHealthCheat.Clear();
            InvalidateAllyHealthBarDisplays();
            NotifyCheatDisabledIfWasActive(wasActive, InfiniteAllyHealthCheatDisplayName);
        }

        private void DisableDoubleAllyDamageCheat()
        {
            var wasActive = _session.IsDoubleAllyDamageCheatActive;
            _session.IsDoubleAllyDamageCheatActive = false;
            if (_session.State != null)
            {
                _session.State.AllyOutgoingDamageMultiplier = 1.0;
            }

            NotifyCheatDisabledIfWasActive(wasActive, DoubleAllyDamageCheatDisplayName);
        }

        private static void NotifyCheatDisabledIfWasActive(bool wasActive, string cheatDisplayName)
        {
            if (!wasActive)
            {
                return;
            }

            OnCheatToggled?.Invoke(cheatDisplayName, false);
        }

        private static void InvalidateAllyHealthBarDisplays()
        {
            foreach (var healthBarHudView in UnityEngine.Object.FindObjectsByType<HealthBarHudView>(FindObjectsSortMode.None))
            {
                healthBarHudView.InvalidateHealthDisplayCache();
            }
        }
    }
}
