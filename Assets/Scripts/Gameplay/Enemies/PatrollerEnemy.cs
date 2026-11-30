using Topiaire.Core;
using UnityEngine;

namespace Topiaire.Gameplay.Enemies
{
    /// <summary>
    /// Patrouilleur rapide (CdC §6, monde 3) : fait l'aller-retour sur un tronçon du contour autour de son point de
    /// départ, à vitesse constante, avec un court arrêt à chaque bout. Prévisible : on passe en sautant au bon moment.
    /// Le tronçon suit la planète : il est mesuré depuis le centre, qui est réancré à chaque forage avec l'ennemi.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PatrollerEnemy : EnemyBase
    {
        [Tooltip("Demi-longueur du tronçon patrouillé (unités de contour).")]
        [SerializeField] private float halfRange = 3f;
        [SerializeField] private float endPause = 0.4f;

        private double _travelled;
        private float _pauseUntil;

        /// <summary>Arrêt en bout de tronçon.</summary>
        public bool IsPaused => Time.time < _pauseUntil;

        protected override void Start()
        {
            base.Start();
            Direction = 1f;
            _travelled = 0;
        }

        protected override void Move(float dt, PlayerController player)
        {
            if (Time.time < _pauseUntil) return;
            double step = Direction * speed * dt;
            _travelled += step;
            ArcLength = ContourPath.Wrap(ArcLength + step, ContourLength);
            if (System.Math.Abs(_travelled) >= halfRange)
            {
                _travelled = System.Math.Sign(_travelled) * halfRange;
                Direction = -Direction;
                _pauseUntil = Time.time + endPause;
            }
        }

        protected override void Animate(bool walking)
        {
            base.Animate(walking);
            if (visual != null) visual.Rotate(0f, 0f, -Direction * speed * 180f * Time.deltaTime, Space.Self);
        }
    }
}
