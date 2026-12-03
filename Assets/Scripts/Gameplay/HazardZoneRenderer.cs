using System.Collections.Generic;
using Topiaire.Core;
using Topiaire.Rendering;
using UnityEngine;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Rendu procédural 3D éclairé en un seul Mesh dynamique des zones mortelles (pyramides d'épines 3D Dormant → Alerte
    /// → Actif, CdC §4.2), des plaques blindées 3D (CdC §4.3) et du cristal octaédrique rotatif du noyau (CdC §3.2).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class HazardZoneRenderer : MonoBehaviour
    {
        private const float Z = -0.05f;
        private Planet _planet;
        private Mesh _mesh;
        private Material _material;
        private readonly List<Vector3> _vertices = new List<Vector3>(1024);
        private readonly List<Vector3> _normals = new List<Vector3>(1024);
        private readonly List<Color32> _colors = new List<Color32>(1024);
        private readonly List<int> _indices = new List<int>(2048);

        public void Attach(Planet target)
        {
            _planet = target;
            transform.SetParent(target.transform, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
            EnsureMesh();
            RebuildMesh();
        }

        private void EnsureMesh()
        {
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "HazardZones3DMesh", hideFlags = HideFlags.DontSave };
                _mesh.MarkDynamic();
                GetComponent<MeshFilter>().sharedMesh = _mesh;
            }
            if (_material == null)
            {
                Shader shader = Shader.Find("Topiaire/VertexLit3D") ?? Shader.Find("Sprites/Default");
                _material = new Material(shader) { hideFlags = HideFlags.DontSave };
                var mr = GetComponent<MeshRenderer>();
                mr.sharedMaterial = _material;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }

        private void LateUpdate()
        {
            if (_planet == null || _planet.Shape == null) return;
            EnsureMesh();
            RebuildMesh();
        }

        private void RebuildMesh()
        {
            _vertices.Clear();
            _normals.Clear();
            _colors.Clear();
            _indices.Clear();

            Polygon contour = _planet.Shape.Contour;
            foreach (ContourArcZone armored in _planet.ArmoredZones)
                AddBand3D(contour, armored, 0.16f, 0.22f, new Color32(150, 168, 190, 255), false, 0f);

            foreach (Planet.HazardZoneTrack z in _planet.HazardZones)
            {
                if (!z.Alive || z.Arc.Span <= 0) continue;
                switch (z.State)
                {
                    case HazardState.Dormant:
                        AddBand3D(contour, z.Arc, 0.10f, 0.14f, new Color32(96, 66, 58, 235), true, 0.08f);
                        break;
                    case HazardState.Alert:
                    {
                        float blink = 0.55f + 0.45f * Mathf.Sin((float)z.PhaseProgress * Mathf.PI * 6f);
                        byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(110f, 200f, blink));
                        AddBand3D(contour, z.Arc, 0.15f, 0.20f, new Color32(214, g, 48, 250), true, 0.20f * blink);
                        break;
                    }
                    case HazardState.Active:
                        AddBand3D(contour, z.Arc, 0.18f, 0.26f, new Color32(186, 44, 30, 255), true, 0.42f);
                        break;
                }
            }

            if (_planet.CorePoint.HasValue)
            {
                Vector2 center = PlanetMeshBuilder.ToVector2(_planet.CorePoint.Value);
                float margin = _planet.Config != null ? _planet.Config.coreMargin : 0.6f;
                AddCrystalOctahedron3D(new Vector3(center.x, center.y, Z - 0.18f), 0.28f, Time.time * 55f,
                                       new Color32(224, 186, 104, 255));
                if (margin > 0.05f) AddRing(center, margin, 0.05f, new Color32(226, 206, 150, 125), Z - 0.02f);
            }

            _mesh.Clear();
            if (_vertices.Count == 0) return;
            _mesh.SetVertices(_vertices);
            _mesh.SetNormals(_normals);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_indices, 0);
            _mesh.RecalculateBounds();
        }

        private void AddBand3D(Polygon contour, ContourArcZone arc, float thickness, float depthZ,
                               Color32 color, bool spikes, float spikeHeight)
        {
            int steps = Mathf.Max(4, Mathf.CeilToInt((float)arc.Span / 0.26f));
            float zFront = Z - depthZ * 0.5f;
            float zBack = Z + depthZ;
            Vector3 frontN = new Vector3(0f, 0f, -1f);

            int start = _vertices.Count;
            for (int i = 0; i <= steps; i++)
            {
                double s = arc.StartArc + arc.Span * i / steps;
                Vector2d p = ContourPath.PointAt(contour, s, out int edge, out _);
                Vector2 n = PlanetMeshBuilder.ToVector2(-PolygonUtils.InwardNormal(contour, edge));
                Vector2 inner = PlanetMeshBuilder.ToVector2(p) - n * (thickness * 0.4f);
                Vector2 outer = PlanetMeshBuilder.ToVector2(p) + n * (thickness * 0.6f);

                _vertices.Add(new Vector3(inner.x, inner.y, zFront));
                _vertices.Add(new Vector3(outer.x, outer.y, zFront));
                _vertices.Add(new Vector3(outer.x, outer.y, zBack));
                _normals.Add(frontN);
                _normals.Add(Vector3.Normalize(new Vector3(n.x, n.y, -0.8f)));
                _normals.Add(new Vector3(n.x, n.y, 0.2f));
                _colors.Add(color); _colors.Add(color); _colors.Add(color);
            }

            for (int i = 0; i < steps; i++)
            {
                int a = start + 3 * i, b = a + 3;
                AddQuad(a, b, b + 1, a + 1);
                AddQuad(a + 1, b + 1, b + 2, a + 2);

                if (spikes && spikeHeight > 0.01f)
                {
                    double sMid = arc.StartArc + arc.Span * (i + 0.5) / steps;
                    Vector2d pMid = ContourPath.PointAt(contour, sMid, out int eMid, out _);
                    Vector2 nMid = PlanetMeshBuilder.ToVector2(-PolygonUtils.InwardNormal(contour, eMid));
                    Vector2 baseCenter = PlanetMeshBuilder.ToVector2(pMid) + nMid * (thickness * 0.5f);
                    Vector3 apex = new Vector3(baseCenter.x + nMid.x * spikeHeight,
                                               baseCenter.y + nMid.y * spikeHeight,
                                               Z - spikeHeight * 0.35f);
                    Vector2 tan = new Vector2(-nMid.y, nMid.x) * 0.10f;
                    Vector3 b0 = new Vector3(baseCenter.x - tan.x, baseCenter.y - tan.y, zFront);
                    Vector3 b1 = new Vector3(baseCenter.x + tan.x, baseCenter.y + tan.y, zFront);
                    Vector3 b2 = new Vector3(baseCenter.x + tan.x, baseCenter.y + tan.y, zBack);
                    Vector3 b3 = new Vector3(baseCenter.x - tan.x, baseCenter.y - tan.y, zBack);
                    AddTri(b0, b1, apex, color);
                    AddTri(b1, b2, apex, color);
                    AddTri(b2, b3, apex, color);
                    AddTri(b3, b0, apex, color);
                }
            }
        }

        private void AddCrystalOctahedron3D(Vector3 center, float r, float angleDeg, Color32 color)
        {
            Quaternion rot = Quaternion.Euler(22f, angleDeg, 18f);
            Vector3 top = center + rot * new Vector3(0f, r * 1.25f, 0f);
            Vector3 bot = center + rot * new Vector3(0f, -r * 1.25f, 0f);
            Vector3 e0 = center + rot * new Vector3(r, 0f, 0f);
            Vector3 e1 = center + rot * new Vector3(0f, 0f, r);
            Vector3 e2 = center + rot * new Vector3(-r, 0f, 0f);
            Vector3 e3 = center + rot * new Vector3(0f, 0f, -r);

            AddTri(e0, e1, top, color); AddTri(e1, e2, top, color);
            AddTri(e2, e3, top, color); AddTri(e3, e0, top, color);
            AddTri(e1, e0, bot, color); AddTri(e2, e1, bot, color);
            AddTri(e3, e2, bot, color); AddTri(e0, e3, bot, color);
        }

        private void AddTri(Vector3 p0, Vector3 p1, Vector3 p2, Color32 color)
        {
            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0).normalized;
            int idx = _vertices.Count;
            _vertices.Add(p0); _vertices.Add(p1); _vertices.Add(p2);
            _normals.Add(n); _normals.Add(n); _normals.Add(n);
            _colors.Add(color); _colors.Add(color); _colors.Add(color);
            _indices.Add(idx); _indices.Add(idx + 1); _indices.Add(idx + 2);
        }

        private void AddQuad(int i0, int i1, int i2, int i3)
        {
            _indices.Add(i0); _indices.Add(i1); _indices.Add(i2);
            _indices.Add(i0); _indices.Add(i2); _indices.Add(i3);
        }

        private void AddRing(Vector2 center, float radius, float thickness, Color32 color, float z)
        {
            const int segs = 28;
            float rIn = Mathf.Max(0.01f, radius - thickness * 0.5f), rOut = radius + thickness * 0.5f;
            int start = _vertices.Count;
            Vector3 nrm = new Vector3(0f, 0f, -1f);
            for (int i = 0; i <= segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                _vertices.Add(new Vector3(center.x + d.x * rIn, center.y + d.y * rIn, z));
                _vertices.Add(new Vector3(center.x + d.x * rOut, center.y + d.y * rOut, z));
                _normals.Add(nrm); _normals.Add(nrm);
                _colors.Add(color); _colors.Add(color);
            }
            for (int i = 0; i < segs; i++)
            {
                int b0 = start + 2 * i, b1 = b0 + 2;
                AddQuad(b0, b1, b1 + 1, b0 + 1);
            }
        }
    }
}
