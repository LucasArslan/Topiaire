using Topiaire.Core;
using UnityEngine;

namespace Topiaire.Gameplay.Enemies
{
    /// <summary>
    /// Base des ennemis (CdC §2) : déplacement sur le contour, contact latéral = 1 vie (le saut-fusée passe
    /// au-dessus), destruction par le forage (combo + effet), animation de marche procédurale (greybox).
    /// Les sous-classes décident du déplacement (<see cref="Move"/>) et du danger (<see cref="IsDangerous"/>).
    /// </summary>
    public abstract class EnemyBase : ContourBody
    {
        [SerializeField] protected float speed = 1f;
        [SerializeField] protected float contactRadius = 0.55f;
        [SerializeField] protected Color color = new Color(0.9f, 0.2f, 0.2f);
        [SerializeField] protected double startArcLength;

        [Tooltip("Enfant animé (rebond, orientation selon le sens de marche).")]
        [SerializeField] protected Transform visual;

        /// <summary>+1 : sens anti-horaire (s croissante), −1 : sens horaire.</summary>
        protected float Direction = 1f;
        private float _walkPhase;
        private Vector3 _visualBase;

        public float Speed => speed;

        /// <summary>Sens de marche courant (+1 anti-horaire, −1 horaire), pour l'habillage 3D.</summary>
        public float Facing => Direction;

        /// <summary>Enfant animé (rebond, retournement) qui porte le modèle.</summary>
        public Transform Visual => visual;

        /// <summary>Peut-il blesser le robot en ce moment ? (lecture publique pour l'habillage).</summary>
        public bool IsDangerousNow => IsDangerous;

        /// <summary>Peut-il blesser le robot en ce moment ?</summary>
        protected virtual bool IsDangerous => true;

        public virtual void Setup(Planet target, double arcLength, float walkSpeed)
        {
            speed = walkSpeed;
            startArcLength = arcLength;
            Place(target, arcLength);
        }

        protected virtual void Awake()
        {
            if (visual == null && transform.childCount > 0) visual = transform.GetChild(0);
            if (visual != null) _visualBase = visual.localPosition;
            _walkPhase = Random.value * 10f;
        }

        protected virtual void Start()
        {
            if (planet != null && planet.Shape != null) Place(planet, startArcLength);
        }

        private void Update()
        {
            GameSession session = GameSession.Current;
            if (planet == null || planet.Shape == null || (session != null && !session.IsPlaying)) return;
            if (planet.GetComponent<DrillSequence>() is DrillSequence seq && seq.IsBusy) return;

            float before = (float)ArcLength;
            Move(Time.deltaTime, Player);
            UpdateTransform();
            Animate(Mathf.Abs((float)ArcLength - before) > 1e-5f);

            PlayerController p = Player;
            if (p != null && session != null && IsDangerous && !p.IsDrilling && p.Height < 0.5f &&
                Vector3.Distance(p.transform.position, transform.position) < contactRadius)
            {
                if (session.Damage()) p.Knockback(transform.position);
            }
        }

        /// <summary>Déplacement d'une frame (modifie ArcLength, Height, Direction).</summary>
        protected abstract void Move(float dt, PlayerController player);

        /// <summary>Avance le long du contour dans le sens courant.</summary>
        protected void Walk(float dt, float speedFactor = 1f)
        {
            ArcLength = ContourPath.Wrap(ArcLength + Direction * speed * speedFactor * dt, ContourLength);
        }

        /// <summary>Distance signée le long du contour vers le robot (sens anti-horaire positif), le plus court chemin.</summary>
        protected double SignedDistanceTo(PlayerController player)
        {
            double l = ContourLength;
            double d = ContourPath.Wrap(player.ArcLength - ArcLength, l);
            return d > l * 0.5 ? d - l : d;
        }

        protected virtual void Animate(bool walking)
        {
            if (visual == null) return;
            if (walking) _walkPhase += Time.deltaTime * (6f + 4f * speed);
            float bob = walking ? Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.08f : 0f;
            visual.localPosition = _visualBase + new Vector3(0f, bob, 0f);
            // Regarde dans le sens de marche : sens horaire = vers la droite du corps (axe X local).
            Vector3 s = visual.localScale;
            s.x = Mathf.Abs(s.x) * (Direction < 0 ? 1f : -1f);
            visual.localScale = s;
        }

        protected override void OnSwallowed()
        {
            GameSession.Current?.EnemySwallowed(transform.position);
            PopEffect.Spawn(transform.position, color);
            Destroy(gameObject);
        }

        private static PlayerController _player;

        protected static PlayerController Player
        {
            get
            {
                if (_player == null) _player = FindAnyObjectByType<PlayerController>();
                return _player;
            }
        }
    }
}
