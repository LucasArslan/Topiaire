using UnityEngine;

namespace Topiaire.Gameplay.Enemies
{
    /// <summary>
    /// Fouisseur (CdC §6, niveau 1-2 : « ennemis sur et sous la surface »). Il circule sous la surface, invisible et
    /// inoffensif, trahi par une bosse de terre ; il s'arrête, la bosse tremble (alerte), puis il surgit et devient
    /// dangereux un moment avant de replonger. Sous terre, seul un forage peut l'atteindre (le point intérieur décide).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BurrowerEnemy : EnemyBase
    {
        private enum Phase { Underground, Alert, Emerged }

        [SerializeField] private float depth = 0.7f;
        [SerializeField] private float undergroundDuration = 3f;
        [SerializeField] private float alertDuration = 0.8f;
        [SerializeField] private float emergedDuration = 1.6f;
        [Tooltip("Bosse de terre visible quand il est sous la surface.")]
        [SerializeField] private Transform mound;

        private Phase _phase = Phase.Underground;
        private float _phaseEnd;

        protected override bool IsDangerous => _phase == Phase.Emerged;

        public bool IsAlerting => _phase == Phase.Alert;
        public bool IsEmerged => _phase == Phase.Emerged;

        /// <summary>Secondes restantes dans la phase courante.</summary>
        public float PhaseRemaining => _phaseEnd - Time.time;

        /// <summary>Bosse de terre visible sous la surface.</summary>
        public Transform Mound => mound;

        protected override void Start()
        {
            base.Start();
            Enter(Phase.Underground);
            _phaseEnd = Time.time + undergroundDuration * Random.Range(0.5f, 1f);
        }

        protected override void Move(float dt, PlayerController player)
        {
            if (Time.time >= _phaseEnd)
            {
                switch (_phase)
                {
                    case Phase.Underground: Enter(Phase.Alert); break;
                    case Phase.Alert: Enter(Phase.Emerged); break;
                    default: Enter(Phase.Underground); break;
                }
            }

            switch (_phase)
            {
                case Phase.Underground:
                    // Se dirige vers le robot, lentement, sous la surface.
                    if (player != null) Direction = SignedDistanceTo(player) >= 0 ? 1f : -1f;
                    Walk(dt);
                    Height = -depth;
                    break;
                case Phase.Alert:
                    Height = -depth;
                    break;
                default:
                    // Sort puis reste juste au-dessus de la surface.
                    Height = Mathf.MoveTowards(Height, 0f, 6f * dt);
                    break;
            }
        }

        private void Enter(Phase phase)
        {
            _phase = phase;
            float d = phase == Phase.Underground ? undergroundDuration : phase == Phase.Alert ? alertDuration : emergedDuration;
            _phaseEnd = Time.time + d;
            if (visual != null) visual.gameObject.SetActive(phase == Phase.Emerged);
            if (mound != null) mound.gameObject.SetActive(phase != Phase.Emerged);
        }

        protected override void Animate(bool walking)
        {
            base.Animate(walking);
            if (mound == null) return;
            // La bosse reste sur la surface, au-dessus de l'ennemi ; elle tremble en alerte.
            float shake = _phase == Phase.Alert ? Mathf.Sin(Time.time * 50f) * 0.06f : 0f;
            mound.localPosition = new Vector3(shake, depth + 0.05f, -0.3f);
        }
    }
}
