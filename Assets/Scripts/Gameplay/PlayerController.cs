using Topiaire.Core;
using Topiaire.Rendering;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Robot-jardinier (CdC §2) : marche sur le contour en abscisse curviligne (droite = sens horaire, vu du robot),
    /// fore selon la normale entrante sous ses pieds, saut-fusée vertical (retour sur la même planète, V1).
    /// Pendant le forage, il plonge dans la galerie jusqu'à la sortie X, puis il est reprojeté au point du nouveau
    /// contour le plus proche de X.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerController : ContourBody
    {
        [SerializeField] private DrillSequence sequence;
        [SerializeField] private DrillPreview preview;
        [SerializeField] private InputActionAsset actions;
        [SerializeField] private double startArcLength;

        [Header("Saut-fusée")]
        [SerializeField] private float jumpHeight = 2.2f;
        [SerializeField] private float jumpDuration = 0.9f;

        private InputAction _move, _drill, _jump, _pause;
        private float _jumpTime = -1f;
        private DrillPlan _myPlan;
        private DrillPlan _cachedPlan;
        private double _cachedArc = double.NaN;
        private Polygon _cachedContour;
        private int _cachedVersion = -1;

        public bool IsJumping => _jumpTime >= 0f;
        public double StartArcLength => startArcLength;
        public bool IsDrilling => sequence != null && sequence.IsBusy;

        /// <summary>Forage qui serait déclenché maintenant (aperçu), recalculé seulement si le robot ou l'état de la planète a changé.</summary>
        public DrillPlan CurrentPlan
        {
            get
            {
                if (planet == null || planet.Shape == null || IsJumping) return null;
                Polygon c = planet.Shape.Contour;
                if (_cachedPlan != null && ReferenceEquals(c, _cachedContour) &&
                    _cachedArc == ArcLength && _cachedVersion == planet.StateVersion) return _cachedPlan;
                Vector2d e = ContourPath.PointAt(c, ArcLength, out int edge, out _);
                _cachedPlan = planet.PlanDrill(e, PolygonUtils.InwardNormal(c, edge), planet.Level.drillWidth);
                _cachedContour = c;
                _cachedArc = ArcLength;
                _cachedVersion = planet.StateVersion;
                return _cachedPlan;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (actions == null)
            {
                Debug.LogError("[Player] Aucune InputActionAsset assignée : les commandes ne répondront pas.", this);
                return;
            }
            InputActionMap map = actions.FindActionMap("Gameplay", true);
            _move = map.FindAction("Move", true);
            _drill = map.FindAction("Drill", true);
            _jump = map.FindAction("RocketJump", true);
            _pause = map.FindAction("Pause", true);
            map.Enable();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            actions?.FindActionMap("Gameplay")?.Disable();
        }

        private void Start()
        {
            Place(planet, startArcLength);
        }

        private void Update()
        {
            GameSession session = GameSession.Current;
            if (_pause != null && _pause.WasPressedThisFrame()) session?.TogglePause();
            if (session != null && !session.IsPlaying)
            {
                if (preview != null) preview.Hide();
                return;
            }
            if (planet == null || planet.Shape == null) return;

            if (IsDrilling)
            {
                FollowDrill();
                if (preview != null) preview.Hide();
                return;
            }

            float x = _move != null ? _move.ReadValue<float>() : 0f;
            if (Mathf.Abs(x) > 0.1f)
            {
                // Droite = sens horaire (s décroissante) : sur le dessus de la planète, c'est la droite de l'écran.
                ArcLength = ContourPath.Wrap(ArcLength - x * planet.Config.walkSpeed * Time.deltaTime, ContourLength);
            }

            if (Mathf.Abs(_knockSpeed) > 0.01f)
            {
                ArcLength = ContourPath.Wrap(ArcLength + _knockSpeed * Time.deltaTime, ContourLength);
                _knockSpeed = Mathf.MoveTowards(_knockSpeed, 0f, 30f * Time.deltaTime);
            }
            Blink(session != null && session.IsInvulnerable);

            if (_jump != null && _jump.WasPressedThisFrame() && !IsJumping)
            {
                _jumpTime = 0f;
                SfxPlayer.Play(SfxId.Jump);
            }
            if (IsJumping)
            {
                _jumpTime += Time.deltaTime;
                float p = _jumpTime / jumpDuration;
                Height = p >= 1f ? 0f : jumpHeight * 4f * p * (1f - p);
                if (p >= 1f) _jumpTime = -1f;
            }
            UpdateTransform();

            if (!IsJumping && session != null && planet.IsInActiveHazard(ArcLength))
            {
                if (session.Damage()) Knockback(transform.position - transform.right * 0.2f);
            }

            DrillPlan plan = CurrentPlan;
            if (preview != null)
            {
                if (plan != null) preview.Show(plan);
                else preview.Hide();
            }
            if (_drill != null && _drill.WasPressedThisFrame() && plan != null && sequence != null)
            {
                if (plan.IsAccepted)
                {
                    _myPlan = plan;
                    if (!sequence.Run(plan)) _myPlan = null;
                }
                else if (session != null) session.ReportRefusal(plan.Refusal, transform.position + transform.up * 1.4f);
            }
        }

        private float _knockSpeed;
        private Renderer[] _renderers;

        /// <summary>Dégât : le robot est repoussé le long du contour, à l'opposé de l'ennemi, avec un petit bond.</summary>
        public void Knockback(Vector3 from)
        {
            // Droite du robot = sens horaire = s décroissante.
            float side = Vector3.Dot(transform.right, transform.position - from) >= 0f ? 1f : -1f;
            _knockSpeed = -side * 8f;
            if (!IsJumping) _jumpTime = jumpDuration * 0.85f; // fin de saut : petit bond
        }

        /// <summary>Clignotement pendant l'invulnérabilité (10 Hz).</summary>
        private void Blink(bool on)
        {
            _renderers ??= GetComponentsInChildren<Renderer>(true);
            bool visible = !on || Mathf.Repeat(Time.time * 10f, 1f) < 0.5f;
            foreach (Renderer r in _renderers) r.enabled = visible;
        }

        /// <summary>Plongée : de E à X pendant Drilling, puis immobile en X.</summary>
        private void FollowDrill()
        {
            DrillPlan plan = sequence.Machine.Plan;
            if (plan == null || plan != _myPlan) return;
            float p = sequence.State == DrillState.Drilling ? sequence.Machine.Progress : 1f;
            CutResult c = plan.Cut;
            Vector2d at = c.Frame.Origin + c.Frame.S * (c.SExit * p);
            transform.position = planet.transform.TransformPoint(PlanetMeshBuilder.ToVector2(at));
            Vector3 down = planet.transform.TransformDirection(PlanetMeshBuilder.ToVector2(c.Frame.S));
            transform.rotation = Quaternion.LookRotation(Vector3.forward, -down);
        }

        protected override bool OnDrilledOverride(DrillPlan plan)
        {
            if (plan != _myPlan) return true;
            _myPlan = null;
            // Sortie : point du nouveau contour le plus proche de X (les deux bords de la galerie s'y sont rejoints).
            Polygon c = planet.Shape.Contour;
            PolygonUtils.ClosestPointOnContour(c, plan.Cut.Frame.ToWorld(new Vector2d(plan.Cut.SExit, 0)), out int edge, out double t);
            ArcLength = ContourPath.ArcLengthOf(c, edge, t);
            Height = 0f;
            UpdateTransform();
            return false;
        }

        protected override void OnSwallowed()
        {
            // Le robot ne peut être pris que par son propre forage, géré ci-dessus.
        }
    }
}
