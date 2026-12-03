using UnityEngine;

namespace Topiaire.Gameplay.Enemies
{
    /// <summary>
    /// Fouisseur (CdC §6, niveau 1-2 : « ennemis sur et sous la surface »). Il suit le robot sous la surface, invisible
    /// et inoffensif, trahi par une bosse de terre. Arrivé près de lui, la bosse tremble (alerte), puis il surgit et le
    /// poursuit un moment en surface avant de replonger. Sous terre, seul un forage peut l'atteindre (le point intérieur
    /// décide).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BurrowerEnemy : EnemyBase
    {
        private enum Phase { Underground, Alert, Emerged }

        [SerializeField] private float depth = 0.7f;
        [Tooltip("Temps minimal passé sous terre avant de pouvoir surgir (s).")]
        [SerializeField] private float undergroundDuration = 3f;
        [SerializeField] private float alertDuration = 0.8f;
        [SerializeField] private float emergedDuration = 1.6f;
        [Tooltip("Bosse de terre visible quand il est sous la surface.")]
        [SerializeField] private Transform mound;

        private Phase _phase = Phase.Underground;
        /// <summary>Durée de la plongée, gardée en réserve même s'il est sonné (s).</summary>
        public const float SinkDuration = 0.3f;

        // Décompte (et non une date) : il se fige avec le jeu, pendant un forage ou une pause.
        private float _phaseLeft;

        protected override bool IsDangerous => _phase == Phase.Emerged;
        protected override bool TakesSpace => _phase == Phase.Emerged;

        public bool IsAlerting => _phase == Phase.Alert;
        public bool IsEmerged => _phase == Phase.Emerged;

        /// <summary>Secondes restantes dans la phase courante.</summary>
        public float PhaseRemaining => _phaseLeft;

        /// <summary>Bosse de terre visible sous la surface.</summary>
        public Transform Mound => mound;

        protected override void Start()
        {
            base.Start();
            Enter(Phase.Underground);
            _phaseLeft = undergroundDuration * Random.Range(0.5f, 1f);
        }

        protected override void Move(float dt, PlayerController player)
        {
            double distance = Track(player);
            _phaseLeft -= dt;
            if (_phaseLeft <= 0f)
            {
                switch (_phase)
                {
                    case Phase.Underground:
                        // Ne surgit qu'à côté du robot : sinon il continue de le suivre sous terre.
                        if (System.Math.Abs(distance) <= Config.burrowerEmergeDistance) Enter(Phase.Alert);
                        break;
                    case Phase.Alert: Enter(Phase.Emerged); break;
                    default: Enter(Phase.Underground); break;
                }
            }

            switch (_phase)
            {
                case Phase.Underground:
                    if (System.Math.Abs(distance) > Config.enemyTurnDeadZone) Walk(dt, Config.enemyRushFactor);
                    Height = -depth;
                    break;
                case Phase.Alert:
                    Height = -depth;
                    break;
                default:
                    // Sort, puis poursuit le robot juste au-dessus de la surface.
                    Height = Mathf.MoveTowards(Height, 0f, 6f * dt);
                    if (Height >= -0.01f) Walk(dt, Config.enemyRushFactor);
                    break;
            }
        }

        private void Enter(Phase phase)
        {
            _phase = phase;
            float d = phase == Phase.Underground ? undergroundDuration : phase == Phase.Alert ? alertDuration : emergedDuration;
            _phaseLeft = d;
            if (visual != null) visual.gameObject.SetActive(phase == Phase.Emerged);
            if (mound != null) mound.gameObject.SetActive(phase != Phase.Emerged);
        }

        protected override void Animate(bool walking)
        {
            base.Animate(walking);
            // Sonné, il ne bouge plus mais le temps passe : il ne lui restera qu'à replonger.
            if (IsStunned) _phaseLeft = Mathf.Max(Mathf.Min(_phaseLeft, SinkDuration), _phaseLeft - Time.deltaTime);
            if (mound == null) return;
            // La bosse reste sur la surface, au-dessus de l'ennemi ; elle tremble en alerte.
            float shake = _phase == Phase.Alert ? Mathf.Sin(Time.time * 50f) * 0.06f : 0f;
            mound.localPosition = new Vector3(shake, depth + 0.05f, -0.3f);
        }
    }
}
