using Topiaire.Core;
using UnityEngine;
using EdgeAnchor = Topiaire.Core.EdgeAnchor;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Foyer de repousse (CdC §4.1) : ancré sur le contour par <see cref="PlanetAnchor"/> (suit les forages, est détruit
    /// si son morceau est foré ou éjecté). Toutes les <c>interval</c> secondes, après une annonce visuelle de
    /// <c>growthAnnounceDelay</c>, il fait pousser un bourgeon via <see cref="Planet.TryGrowBud"/>.
    /// Suspendu quand la partie est en pause ou pendant une séquence de forage (Splitting / Closing).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlanetAnchor))]
    public sealed class GrowthSource : MonoBehaviour
    {
        private Planet _planet;
        private PlanetAnchor _anchor;
        private DrillSequence _drillSequence;
        private float _interval;
        private float _announceDelay;
        private float _timer;
        private Transform _bulb;
        private MeshRenderer _bulbRenderer;
        private MaterialPropertyBlock _block;

        private static readonly Color IdleColor = new Color(0.55f, 0.85f, 0.25f, 1f);
        private static readonly Color AnnounceColor = new Color(1.0f, 0.92f, 0.22f, 1f);

        public bool IsAnnouncing => _interval > 0f && _announceDelay > 0f && _timer >= _interval - _announceDelay;

        public void Setup(Planet target, EdgeAnchor edgeAnchor, float intervalOverride)
        {
            _planet = target;
            _drillSequence = target != null ? target.GetComponent<DrillSequence>() : null;
            _anchor = GetComponent<PlanetAnchor>();
            float baseInterval = target != null && target.Config != null ? target.Config.growthInterval : 8f;
            _interval = intervalOverride > 0f ? intervalOverride : baseInterval;
            _announceDelay = target != null && target.Config != null ? target.Config.growthAnnounceDelay : 1f;
            _timer = 0f;

            BuildVisual();
            _anchor.Attach(target, edgeAnchor);
        }

        private void BuildVisual()
        {
            if (_bulb != null) return;
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "BudBulb";
            Collider col = sphere.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            _bulb = sphere.transform;
            _bulb.SetParent(transform, false);
            _bulb.localPosition = new Vector3(0f, 0.08f, -0.12f);
            _bulb.localScale = Vector3.one * 0.24f;
            _bulbRenderer = sphere.GetComponent<MeshRenderer>();
            Shader unlit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            if (unlit != null)
                _bulbRenderer.sharedMaterial = new Material(unlit) { hideFlags = HideFlags.DontSave };
            _block = new MaterialPropertyBlock();
            ApplyVisual(0f);
        }

        private void Update()
        {
            if (_planet == null || _planet.Shape == null || _anchor == null || !_anchor.IsAttached) return;
            GameSession session = GameSession.Current;
            if (session != null && !session.IsPlaying) return;

            // CdC §4.1 : repousse suspendue pendant le forage / rassemblement (Splitting et Closing).
            if (_drillSequence != null && _drillSequence.IsBusy) return;

            _timer += Time.deltaTime;
            float announceProgress = 0f;
            if (_announceDelay > 0f && _timer >= _interval - _announceDelay)
                announceProgress = Mathf.Clamp01((_timer - (_interval - _announceDelay)) / _announceDelay);
            ApplyVisual(announceProgress);

            if (_timer >= _interval)
            {
                _timer = 0f;
                Sprout();
                ApplyVisual(0f);
            }
        }

        /// <summary>Déclenche immédiatement la poussée d'un bourgeon (utilisé par le cycle et par les tests).</summary>
        public bool Sprout()
        {
            if (_planet == null || _planet.Shape == null || _anchor == null || !_anchor.IsAttached) return false;
            Polygon c = _planet.Shape.Contour;
            EdgeAnchor ea = _anchor.Edge;
            Vector2d origin = ea.PointOn(c);
            Vector2d outward = -PolygonUtils.InwardNormal(c, ea.Edge);
            float size = _planet.Config != null ? _planet.Config.budSize : 0.4f;
            return _planet.TryGrowBud(origin, outward, size);
        }

        private void ApplyVisual(float announceProgress)
        {
            if (_bulb == null || _bulbRenderer == null) return;
            _block ??= new MaterialPropertyBlock();
            float pulse = announceProgress > 0f ? 1f + 0.35f * Mathf.Sin(announceProgress * Mathf.PI * 6f) : 1f;
            float scale = Mathf.Lerp(0.24f, 0.38f, announceProgress) * pulse;
            _bulb.localScale = new Vector3(scale, scale, 0.22f);
            Color col = Color.Lerp(IdleColor, AnnounceColor, announceProgress);
            _block.SetColor("_BaseColor", col);
            _block.SetColor("_Color", col);
            _bulbRenderer.SetPropertyBlock(_block);
        }
    }
}
