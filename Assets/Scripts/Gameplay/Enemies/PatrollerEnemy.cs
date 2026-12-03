using Topiaire.Core;
using UnityEngine;

namespace Topiaire.Gameplay.Enemies
{
    /// <summary>
    /// Rouleur rapide (cloporte en boule) : roule vers le robot avec de l'inertie. Il ne peut pas tourner sur place :
    /// si on le saute, il dépasse sa cible, freine, puis revient. C'est le moment de forer ou de filer.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PatrollerEnemy : EnemyBase
    {
        /// <summary>Vitesse (unités/s) sous laquelle il est considéré à l'arrêt (demi-tour).</summary>
        private const float StillSpeed = 0.25f;

        private double _velocity;

        /// <summary>Presque à l'arrêt : il freine pour faire demi-tour.</summary>
        public bool IsPaused => Mathf.Abs((float)_velocity) < StillSpeed;

        protected override void Move(float dt, PlayerController player)
        {
            Track(player);
            float factor = IsChasing ? Config.rollerRushFactor : 1f;
            double target = IsAlerted || IsBlockedAhead() ? 0 : Direction * speed * factor;
            _velocity = ContourChase.Approach(_velocity, target, Config.rollerAcceleration * dt);
            ArcLength = ContourPath.Wrap(ArcLength + _velocity * dt, ContourLength);
        }

        protected override void Animate(bool walking)
        {
            base.Animate(walking);
            if (IsStunned) _velocity = 0;
            if (visual != null) visual.Rotate(0f, 0f, -(float)_velocity * 180f * Time.deltaTime, Space.Self);
        }
    }
}
