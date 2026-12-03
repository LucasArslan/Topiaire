using System.Collections.Generic;
using Topiaire.Core;
using Topiaire.Rendering;
using UnityEngine;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Couronne 3D de feuilles qui dépassent de la silhouette de la planète (bonus visuel 3D) : génère deux rangées
    /// de feuilles 3D pliées en V le long du contour et du biseau, animées au vent par le shader <c>Topiaire/Leaf3D</c>.
    /// Purement visuel : n'affecte ni <see cref="PlanetShape"/> ni le collider ni le test de performance sans couronne.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class FoliageCrownRenderer : MonoBehaviour
    {
        [SerializeField] private Planet planet;
        [SerializeField] private float spacing = 0.24f;
        [SerializeField] private float leafLength = 0.38f;
        [SerializeField] private float leafWidth = 0.24f;

        private Mesh _mesh;
        private MeshRenderer _myRenderer;
        private MeshRenderer _planetRenderer;
        private Polygon _builtContour;

        private readonly List<Vector3> _vertices = new List<Vector3>(4096);
        private readonly List<Vector3> _normals = new List<Vector3>(4096);
        private readonly List<Vector2> _uvs = new List<Vector2>(4096);
        private readonly List<Color32> _colors = new List<Color32>(4096);
        private readonly List<int> _indices = new List<int>(8192);

        private static readonly Color32[] DefaultPalette =
        {
            new Color32(195, 245, 165, 255),
            new Color32(160, 230, 140, 255),
            new Color32(225, 250, 155, 255),
            new Color32(140, 210, 130, 255),
        };

        private Color32[] _palette = DefaultPalette;

        private void OnEnable()
        {
            if (planet == null) planet = GetComponentInParent<Planet>();
            _myRenderer = GetComponent<MeshRenderer>();
            if (planet != null)
            {
                _planetRenderer = planet.GetComponent<MeshRenderer>();
                planet.Rebuilt += RebuildCrown;
                planet.Drilled += OnDrilled;
            }
            EnsureMesh();
            RebuildCrown();
        }

        private void OnDisable()
        {
            if (planet != null)
            {
                planet.Rebuilt -= RebuildCrown;
                planet.Drilled -= OnDrilled;
            }
            if (_mesh != null)
            {
                if (Application.isPlaying) Destroy(_mesh);
                else DestroyImmediate(_mesh);
                _mesh = null;
            }
            _builtContour = null;
        }

        private void LateUpdate()
        {
            if (planet == null || planet.Shape == null) return;
            if (_planetRenderer != null && _myRenderer != null && _myRenderer.enabled != _planetRenderer.enabled)
                _myRenderer.enabled = _planetRenderer.enabled;
            if (!ReferenceEquals(_builtContour, planet.Shape.Contour))
                RebuildCrown();
        }

        private void OnDrilled(DrillPlan plan)
        {
            if (!Application.isPlaying || plan == null || plan.Cut == null) return;
            LeafCutBurstEffect.Spawn(planet.transform, plan.Cut, _myRenderer != null ? _myRenderer.sharedMaterial : null, PaletteOf(planet));
        }

        /// <summary>Variantes de couleur des feuilles du niveau (LevelTheme), ou celles d'origine.</summary>
        private static Color32[] PaletteOf(Planet planet)
        {
            Color[] tints = planet.Level != null && planet.Level.theme != null ? planet.Level.theme.leafTints : null;
            if (tints == null || tints.Length == 0) return DefaultPalette;
            var palette = new Color32[tints.Length];
            for (int i = 0; i < tints.Length; i++) palette[i] = tints[i];
            return palette;
        }

        private void EnsureMesh()
        {
            if (_mesh != null) return;
            _mesh = new Mesh { name = "FoliageCrown3D", hideFlags = HideFlags.DontSave };
            _mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
        }

        public void RebuildCrown()
        {
            if (planet == null || planet.Shape == null) return;
            EnsureMesh();
            Polygon contour = planet.Shape.Contour;
            _builtContour = contour;
            _palette = PaletteOf(planet);

            _vertices.Clear();
            _normals.Clear();
            _uvs.Clear();
            _colors.Clear();
            _indices.Clear();

            int n = contour.Count;
            float step = Mathf.Max(0.14f, spacing);
            for (int e = 0; e < n; e++)
            {
                Vector2d a = contour[e], b = contour[(e + 1) % n];
                Vector2d ab = b - a;
                double edgeLen = ab.Length;
                if (edgeLen < 1e-4) continue;
                Vector2 out2D = PlanetMeshBuilder.ToVector2(-PolygonUtils.InwardNormal(contour, e));
                Vector2 tan2D = new Vector2(-out2D.y, out2D.x);

                int count = Mathf.Max(1, Mathf.RoundToInt((float)edgeLen / step));
                for (int k = 0; k < count; k++)
                {
                    float t = (k + 0.5f) / count;
                    Vector2 base2D = PlanetMeshBuilder.ToVector2(a + ab * t);
                    uint seed = HashPosition(base2D);

                    // Rangée 0 : touffes de transition ancrées sur le bord interne de la face (fusionne face et couronne).
                    AddLeafCluster(base2D - out2D * 0.16f, out2D, tan2D, seed ^ 0x9E3779B9u,
                                   zBase: -0.012f, lengthScale: 0.95f, pitchDeg: -26f);
                    // Rangée 1 : feuilles de couronne qui dépassent franchement de la silhouette.
                    AddLeafCluster(base2D, out2D, tan2D, seed, zBase: 0.04f, lengthScale: 1.15f, pitchDeg: -10f);
                    // Rangée 2 : feuilles plus profondes sur le flanc biseauté (épaisseur 3D latérale).
                    AddLeafCluster(base2D + out2D * 0.14f, out2D, tan2D, seed * 747796405u + 2891336453u,
                                   zBase: 0.32f, lengthScale: 1.0f, pitchDeg: 24f);
                }
            }

            AddInteriorSurfaceTufts(contour);

            _mesh.Clear();
            if (_vertices.Count == 0) return;
            _mesh.indexFormat = _vertices.Count > 65535
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            _mesh.SetVertices(_vertices);
            _mesh.SetNormals(_normals);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_indices, 0, false);
            _mesh.RecalculateBounds();
        }

        private void AddLeafCluster(Vector2 pos2D, Vector2 out2D, Vector2 tan2D, uint seed, float zBase, float lengthScale, float pitchDeg)
        {
            float r0 = Rand01(ref seed);
            float r1 = Rand01(ref seed);
            float r2 = Rand01(ref seed);
            float r3 = Rand01(ref seed);

            float yaw = (r0 - 0.5f) * 56f * Mathf.Deg2Rad;
            Vector2 dir2D = out2D * Mathf.Cos(yaw) + tan2D * Mathf.Sin(yaw);
            float pitch = (pitchDeg + (r1 - 0.5f) * 28f) * Mathf.Deg2Rad;

            Vector3 forward = new Vector3(dir2D.x * Mathf.Cos(pitch), dir2D.y * Mathf.Cos(pitch), Mathf.Sin(pitch)).normalized;
            Vector3 side2D = new Vector3(-dir2D.y, dir2D.x, 0f);
            float roll = (r2 - 0.5f) * 38f * Mathf.Deg2Rad;
            Vector3 up = Vector3.Cross(forward, side2D).normalized;
            Vector3 right = (side2D * Mathf.Cos(roll) + up * Mathf.Sin(roll)).normalized;
            Vector3 leafUp = Vector3.Cross(right, forward).normalized;

            float len = leafLength * lengthScale * (0.82f + 0.42f * r3);
            float wid = leafWidth * (0.80f + 0.40f * r1);
            // Légèrement enracinée sous la surface (−0.07) pour ne jamais flotter hors du buisson.
            Vector3 stem = new Vector3(pos2D.x - out2D.x * 0.07f, pos2D.y - out2D.y * 0.07f, zBase + (r2 - 0.5f) * 0.08f);
            Color32 col = _palette[seed % (uint)_palette.Length];

            AddFoldedLeaf3D(stem, forward, right, leafUp, len, wid, col);
        }

        /// <summary>Feuille 3D pliée en V (5 sommets, 4 triangles) : deux pans inclinés qui accrochent différemment la lumière.</summary>
        public static void AddFoldedLeaf3D(Vector3 stem, Vector3 forward, Vector3 right, Vector3 up,
                                           float len, float width, Color32 color,
                                           List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs,
                                           List<Color32> cols, List<int> tris)
        {
            int b = verts.Count;
            float halfW = width * 0.5f;
            float fold = width * 0.22f;
            float arch = len * 0.12f;

            Vector3 pStem = stem;
            Vector3 pMid = stem + forward * (len * 0.45f) + up * arch;
            Vector3 pLeft = stem + forward * (len * 0.42f) - right * halfW + up * (arch - fold);
            Vector3 pRight = stem + forward * (len * 0.42f) + right * halfW + up * (arch - fold);
            Vector3 pTip = stem + forward * len - up * (len * 0.06f);

            Vector3 nLeft = Vector3.Normalize(up + right * 0.48f);
            Vector3 nRight = Vector3.Normalize(up - right * 0.48f);
            Vector3 nCenter = up;

            verts.Add(pStem);  norms.Add(nCenter); uvs.Add(new Vector2(0.5f, 0.0f)); cols.Add(color);
            verts.Add(pLeft);  norms.Add(nLeft);   uvs.Add(new Vector2(0.0f, 0.45f)); cols.Add(color);
            verts.Add(pMid);   norms.Add(nCenter); uvs.Add(new Vector2(0.5f, 0.48f)); cols.Add(color);
            verts.Add(pRight); norms.Add(nRight);  uvs.Add(new Vector2(1.0f, 0.45f)); cols.Add(color);
            verts.Add(pTip);   norms.Add(nCenter); uvs.Add(new Vector2(0.5f, 1.0f)); cols.Add(color);

            tris.Add(b + 0); tris.Add(b + 1); tris.Add(b + 2);
            tris.Add(b + 0); tris.Add(b + 2); tris.Add(b + 3);
            tris.Add(b + 1); tris.Add(b + 4); tris.Add(b + 2);
            tris.Add(b + 2); tris.Add(b + 4); tris.Add(b + 3);
        }

        private void AddFoldedLeaf3D(Vector3 stem, Vector3 forward, Vector3 right, Vector3 up,
                                     float len, float width, Color32 color) =>
            AddFoldedLeaf3D(stem, forward, right, up, len, width, color, _vertices, _normals, _uvs, _colors, _indices);

        /// <summary>Touffes de feuilles 3D émergeant de la face avant pour casser la planéité et projeter des micro-ombres.</summary>
        private void AddInteriorSurfaceTufts(Polygon contour)
        {
            double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
            for (int i = 0; i < contour.Count; i++)
            {
                Vector2d v = contour[i];
                if (v.X < minX) minX = v.X; if (v.X > maxX) maxX = v.X;
                if (v.Y < minY) minY = v.Y; if (v.Y > maxY) maxY = v.Y;
            }
            const float cell = 1.05f;
            int gx0 = Mathf.FloorToInt((float)minX / cell), gx1 = Mathf.CeilToInt((float)maxX / cell);
            int gy0 = Mathf.FloorToInt((float)minY / cell), gy1 = Mathf.CeilToInt((float)maxY / cell);
            Vector2 center = new Vector2((float)(minX + maxX) * 0.5f, (float)(minY + maxY) * 0.5f);
            float radius = Mathf.Max(1f, Mathf.Max((float)(maxX - minX), (float)(maxY - minY)) * 0.5f);

            for (int gx = gx0; gx <= gx1; gx++)
            for (int gy = gy0; gy <= gy1; gy++)
            {
                uint seed = (uint)(gx * 73856093 ^ gy * 19349663);
                float jx = (Rand01(ref seed) - 0.5f) * cell * 0.75f;
                float jy = (Rand01(ref seed) - 0.5f) * cell * 0.75f;
                var pt = new Vector2d(gx * cell + jx, gy * cell + jy);
                if (!Predicates.PointInPolygon(pt, contour)) continue;
                Vector2d closest = PolygonUtils.ClosestPointOnContour(contour, pt, out _, out _);
                if ((closest - pt).LengthSquared < 0.20) continue; // pas trop près d'une couture de bord

                Vector2 pos = PlanetMeshBuilder.ToVector2(pt);
                Vector2 radial = (pos - center) / radius;
                Vector2 radialDir = radial.sqrMagnitude > 1e-4f ? radial.normalized : Vector2.up;

                // 2 feuilles croisées orientées en dôme vers la caméra (−Z) et vers l'extérieur.
                for (int leaf = 0; leaf < 2; leaf++)
                {
                    float angle = Rand01(ref seed) * Mathf.PI * 2f;
                    Vector2 d2 = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.65f + radialDir * 0.35f;
                    d2.Normalize();
                    Vector3 fwd = new Vector3(d2.x * 0.72f, d2.y * 0.72f, -0.68f).normalized;
                    Vector3 right = new Vector3(-d2.y, d2.x, 0f);
                    Vector3 up = Vector3.Cross(right, fwd).normalized;
                    float len = leafLength * (0.68f + 0.36f * Rand01(ref seed));
                    float wid = leafWidth * (0.72f + 0.30f * Rand01(ref seed));
                    Color32 col = _palette[seed % (uint)_palette.Length];
                    AddFoldedLeaf3D(new Vector3(pos.x, pos.y, 0.01f), fwd, right, up, len, wid, col);
                }
            }
        }

        private static uint HashPosition(Vector2 p)
        {
            uint x = (uint)(Mathf.RoundToInt(p.x * 20f) + 32768);
            uint y = (uint)(Mathf.RoundToInt(p.y * 20f) + 32768);
            uint h = x * 374761393u + y * 668265263u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }

        private static float Rand01(ref uint state)
        {
            state = state * 1664525u + 1013904223u;
            return ((state >> 8) & 0x00FFFFFFu) / 16777216f;
        }
    }
}
