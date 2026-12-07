using UnityEngine;

namespace Erumperem.Combat
{
    /// <summary>
    /// Recebe Animation Events dos clips do inimigo e repassa ao <see cref="EnemyAnimationController"/>.
    /// Precisa estar no mesmo GameObject do Animator (o controller adiciona sozinho em runtime).
    /// Eventos: <c>Footstep</c> (sem parâmetro) e <c>EnemySfx</c> (string: idle, attack, hardattack, hit, death,
    /// footstep ou o nome de um customSfx).
    /// </summary>
    public sealed class EnemyAnimationEventRelay : MonoBehaviour
    {
        private EnemyAnimationController _controller;

        private EnemyAnimationController Controller =>
            _controller != null ? _controller : _controller = GetComponentInParent<EnemyAnimationController>();

        public void Footstep() => Controller?.PlayFootstep();

        public void EnemySfx(string sfxName) => Controller?.PlaySfxEvent(sfxName);
    }
}
