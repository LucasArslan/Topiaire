using UnityEngine;

namespace Topiaire.Gameplay.Enemies
{
    /// <summary>
    /// Crabe lent (niveau 1-1) : erre en changeant de sens de temps en temps ; quand le robot est proche le long
    /// du contour, il se tourne vers lui et accélère un peu (lisible et évitable au saut-fusée).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CrabEnemy : EnemyBase
    {
        [SerializeField] private float turnInterval = 4f;
        [SerializeField] private float noticeDistance = 3.5f;
        [SerializeField] private float chaseFactor = 1.6f;
        [Tooltip("Petite pause au moment de remarquer le robot (télégraphie).")]
        [SerializeField] private float noticePause = 0.35f;

        private float _nextTurn;
        private bool _chasing;
        private float _pauseUntil;

        /// <summary>Pause d'alerte en cours (pinces levées).</summary>
        public bool IsAlerted => Time.time < _pauseUntil;

        /// <summary>Poursuit le robot.</summary>
        public bool IsChasing => _chasing;

        protected override void Start()
        {
            base.Start();
            _nextTurn = Time.time + turnInterval * Random.Range(0.5f, 1.5f);
            Direction = Random.value < 0.5f ? -1f : 1f;
        }

        protected override void Move(float dt, PlayerController player)
        {
            bool near = player != null && !player.IsDrilling &&
                        System.Math.Abs(SignedDistanceTo(player)) < noticeDistance;
            if (near && !_chasing) _pauseUntil = Time.time + noticePause;
            _chasing = near;
            if (Time.time < _pauseUntil) return;

            if (_chasing)
            {
                Direction = SignedDistanceTo(player) >= 0 ? 1f : -1f;
                Walk(dt, chaseFactor);
                return;
            }
            if (Time.time >= _nextTurn)
            {
                Direction = -Direction;
                _nextTurn = Time.time + turnInterval * Random.Range(0.5f, 1.5f);
            }
            Walk(dt);
        }

        protected override void Animate(bool walking)
        {
            base.Animate(walking);
            // Pince levée pendant la pause d'alerte.
            if (visual != null)
                visual.localRotation = Quaternion.Euler(0f, 0f, Time.time < _pauseUntil ? 12f * Mathf.Sin(Time.time * 40f) : 0f);
        }
    }
}
