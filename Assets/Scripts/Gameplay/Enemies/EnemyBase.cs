using System.Collections.Generic;
using Topiaire.Core;
using Topiaire.Gameplay.Config;
using UnityEngine;

namespace Topiaire.Gameplay.Enemies
{
    /// <summary>
    /// Base des ennemis (CdC §2) : déplacement sur le contour, contact latéral = 1 vie (le saut-fusée passe
    /// au-dessus), destruction par le forage (combo + effet), animation de marche procédurale (greybox).
    /// Tous poursuivent le robot par le chemin le plus court (<see cref="ContourChase"/>) ; les sous-classes décident
    /// de la manière (<see cref="Move"/>) et du danger (<see cref="IsDangerous"/>).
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
        private bool _noticed;
        private float _alertUntil = -1f;
        private float _stunnedUntil = -1f;

        private static readonly List<EnemyBase> Active = new List<EnemyBase>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Active.Clear();

        public float Speed => speed;

        /// <summary>Sens de marche courant (+1 anti-horaire, −1 horaire), pour l'habillage 3D.</summary>
        public float Facing => Direction;

        /// <summary>Enfant animé (rebond, retournement) qui porte le modèle.</summary>
        public Transform Visual => visual;

        /// <summary>Peut-il blesser le robot en ce moment ? (lecture publique pour l'habillage).</summary>
        public bool IsDangerousNow => IsDangerous;

        /// <summary>Vient de repérer le robot : courte pause qui prévient le joueur.</summary>
        public bool IsAlerted => Time.time < _alertUntil;

        /// <summary>Assez près du robot pour charger.</summary>
        public bool IsChasing => _noticed && !IsAlerted;

        /// <summary>Sonné après un contact avec le robot (le sien ou celui d'un autre) : il ne bouge plus, le joueur peut s'éloigner.</summary>
        public bool IsStunned => Time.time < _stunnedUntil;

        /// <summary>Peut-il blesser le robot en ce moment ?</summary>
        protected virtual bool IsDangerous => true;

        /// <summary>Occupe-t-il la surface (les autres ennemis gardent leurs distances) ?</summary>
        protected virtual bool TakesSpace => true;

        /// <summary>Réglages communs (GameConfig) ; null tant que l'ennemi n'est pas posé.</summary>
        protected GameConfig Config => planet != null ? planet.Config : null;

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

        protected override void OnEnable()
        {
            base.OnEnable();
            Active.Add(this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Active.Remove(this);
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
            PlayerController p = Player;
            if (!IsStunned && p != null && Config != null) Move(Time.deltaTime, p);
            UpdateTransform();
            Animate(Mathf.Abs((float)ArcLength - before) > 1e-5f);

            if (p != null && session != null && IsDangerous && !IsStunned && !p.IsDrilling && p.Height < 0.5f &&
                Vector3.Distance(p.transform.position, transform.position) < contactRadius)
            {
                if (session.Damage())
                {
                    p.Knockback(transform.position);
                    StunAll();
                }
            }
        }

        /// <summary>Après un contact, tous les ennemis de la planète marquent une pause : le joueur peut se dégager.</summary>
        private void StunAll()
        {
            if (Config == null) return;
            float until = Time.time + Config.enemyHitStun;
            for (int i = 0; i < Active.Count; i++)
                if (Active[i].planet == planet) Active[i]._stunnedUntil = until;
        }

        /// <summary>Déplacement d'une frame (modifie ArcLength, Height, Direction). Le robot est toujours présent.</summary>
        protected abstract void Move(float dt, PlayerController player);

        /// <summary>
        /// Met à jour le cap vers le robot et le repérage. Renvoie la distance signée (anti-horaire positif) jusqu'à lui.
        /// </summary>
        protected double Track(PlayerController player)
        {
            GameConfig c = Config;
            double d = ContourChase.SignedDistance(ArcLength, player.ArcLength, ContourLength);
            bool noticed = ContourChase.Notices(_noticed, d, c.enemyNoticeDistance, c.enemyLoseFactor);
            if (noticed && !_noticed) _alertUntil = Time.time + c.enemyNoticePause;
            _noticed = noticed;
            Direction = ContourChase.Steer(d, Direction >= 0f ? 1 : -1, c.enemyTurnDeadZone, ContourLength);
            return d;
        }

        /// <summary>Un autre ennemi, juste devant et dans le même sens, barre le passage : ils ne s'empilent pas.</summary>
        protected bool IsBlockedAhead()
        {
            if (Config == null) return false;
            int heading = Direction >= 0f ? 1 : -1;
            for (int i = 0; i < Active.Count; i++)
            {
                EnemyBase other = Active[i];
                if (other == this || other.planet != planet || !other.TakesSpace || other.Direction * heading < 0f) continue;
                double to = ContourChase.SignedDistance(ArcLength, other.ArcLength, ContourLength);
                if (ContourChase.IsBlocked(to, heading, Config.enemySpacing)) return true;
            }
            return false;
        }

        /// <summary>Avance le long du contour dans le sens courant, sauf si la place est prise.</summary>
        protected void Walk(float dt, float speedFactor = 1f)
        {
            if (TakesSpace && IsBlockedAhead()) return;
            ArcLength = ContourPath.Wrap(ArcLength + Direction * speed * speedFactor * dt, ContourLength);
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
