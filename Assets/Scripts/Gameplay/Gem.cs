using System.Collections.Generic;
using Topiaire.Core;
using UnityEngine;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Gemme posée sur le contour (<c>LevelData.gems</c>) : elle flotte au-dessus de la surface, plus haut que la tête
    /// du robot (il faut un saut-fusée pour l'attraper), et suit le contour après chaque forage (<see cref="ContourBody"/>) ;
    /// un forage qui l'emporte la ramasse aussi. Modèle procédural : pierre taillée qui tourne, halo de lumière.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Gem : ContourBody
    {
        /// <summary>Hauteur du corps du robot (des pieds au haut du casque), pour le ramassage.</summary>
        private const float PlayerBodyHeight = 0.95f;
        private const float FlyDuration = 0.25f;

        private static Mesh _sharedMesh;

        private Transform _model;
        private Light _light;
        private PlayerController _player;
        private float _phase;
        private float _radius = 0.45f;
        private bool _collected;
        private float _flyTime;
        private Vector3 _flyFrom;

        public bool IsCollected => _collected;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _sharedMesh = null;

        /// <summary>Pose la gemme à l'abscisse curviligne donnée et construit son modèle.</summary>
        public void Setup(Planet target, double arcLength, float hoverHeight, float collectRadius, Material material)
        {
            Height = hoverHeight;
            _radius = collectRadius;
            _phase = Random.value * 10f;
            BuildModel(material);
            Place(target, arcLength);
        }

        private void BuildModel(Material material)
        {
            var model = new GameObject("Model");
            model.transform.SetParent(transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = SharedMesh;
            var r = model.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            model.transform.localScale = Vector3.one * 1.35f;
            _model = model.transform;

            var glow = new GameObject("Glow");
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(0f, 0f, -0.6f);
            _light = glow.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(0.35f, 0.9f, 1f);
            _light.range = 2.4f;
            _light.intensity = 1.5f;
            _light.shadows = LightShadows.None;
        }

        private void Update()
        {
            if (_collected)
            {
                Fly();
                return;
            }
            _phase += Time.deltaTime;
            if (_model != null)
            {
                _model.localRotation = Quaternion.Euler(0f, _phase * 120f, 0f);
                _model.localPosition = new Vector3(0f, Mathf.Sin(_phase * 2.4f) * 0.08f, 0f);
            }
            if (_light != null) _light.intensity = 1.3f + 0.4f * Mathf.Sin(_phase * 5f);

            GameSession session = GameSession.Current;
            if (session == null || !session.IsPlaying) return;
            if (_player == null) _player = FindAnyObjectByType<PlayerController>();
            if (_player == null || _player.IsDrilling) return;
            Vector3 feet = _player.transform.position;
            Vector3 head = feet + _player.transform.up * PlayerBodyHeight;
            if (DistanceToSegment(transform.position, feet, head) <= _radius) Collect();
        }

        private void Collect()
        {
            if (_collected) return;
            _collected = true;
            _flyFrom = transform.position;
            _flyTime = 0f;
            GameSession.Current?.GemCollected(transform.position);
        }

        /// <summary>Ramassée : la gemme file vers le robot en rétrécissant, puis disparaît.</summary>
        private void Fly()
        {
            _flyTime += Time.deltaTime;
            float k = Mathf.Clamp01(_flyTime / FlyDuration);
            if (_player == null) _player = FindAnyObjectByType<PlayerController>();
            Vector3 target = _player != null ? _player.transform.position + _player.transform.up * 0.6f : _flyFrom;
            transform.position = Vector3.Lerp(_flyFrom, target, k * k);
            transform.localScale = Vector3.one * Mathf.Max(0.01f, 1f - k);
            if (_light != null) _light.intensity = 3f * (1f - k);
            if (k >= 1f) Destroy(gameObject);
        }

        protected override bool OnDrilledOverride(DrillPlan plan) => !_collected;

        /// <summary>Le forage emporte la gemme : elle est ramassée.</summary>
        protected override void OnSwallowed() => Collect();

        private static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float len2 = ab.sqrMagnitude;
            float t = len2 > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }

        /// <summary>Pierre taillée à facettes (table, couronne, pavillon), partagée par toutes les gemmes.</summary>
        private static Mesh SharedMesh
        {
            get
            {
                if (_sharedMesh != null && _sharedMesh.vertexCount > 0) return _sharedMesh;
                const int sides = 8;
                const float tableY = 0.17f, tableR = 0.12f, girdleY = 0.05f, girdleR = 0.23f, tipY = -0.3f;
                var v = new List<Vector3>(sides * 12);
                var tri = new List<int>(sides * 12);

                void Face(Vector3 a, Vector3 b, Vector3 c)
                {
                    // Facette tournée vers l'extérieur (pierre convexe autour de l'origine).
                    Vector3 n = Vector3.Cross(b - a, c - a);
                    if (Vector3.Dot(n, (a + b + c) / 3f) < 0f) (b, c) = (c, b);
                    int i = v.Count;
                    v.Add(a);
                    v.Add(b);
                    v.Add(c);
                    tri.Add(i);
                    tri.Add(i + 1);
                    tri.Add(i + 2);
                }

                Vector3 Ring(float r, float y, float k)
                {
                    float a = k * Mathf.PI * 2f / sides;
                    return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                }

                var tableCentre = new Vector3(0f, tableY, 0f);
                var tip = new Vector3(0f, tipY, 0f);
                for (int k = 0; k < sides; k++)
                {
                    Vector3 t0 = Ring(tableR, tableY, k + 0.5f), t1 = Ring(tableR, tableY, k + 1.5f);
                    Vector3 g0 = Ring(girdleR, girdleY, k), g1 = Ring(girdleR, girdleY, k + 1);
                    Face(tableCentre, t0, t1);   // table
                    Face(t0, g1, t1);            // couronne : facette en étoile
                    Face(t0, g0, g1);            // couronne : facette de bord
                    Face(g0, g1, tip);           // pavillon
                }

                _sharedMesh = new Mesh { name = "Gem", hideFlags = HideFlags.DontSave };
                _sharedMesh.SetVertices(v);
                _sharedMesh.SetTriangles(tri, 0);
                _sharedMesh.RecalculateNormals();
                _sharedMesh.RecalculateBounds();
                return _sharedMesh;
            }
        }
    }
}
