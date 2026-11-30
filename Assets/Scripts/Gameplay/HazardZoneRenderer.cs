using System.Collections.Generic;
using Topiaire.Core;
using Topiaire.Rendering;
using UnityEngine;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Rendu procédural en un seul Mesh dynamique des zones mortelles (Dormant → Alerte → Actif, CdC §4.2) et des
    /// zones blindées (CdC §4.3) le long du contour de la planète.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class HazardZoneRenderer : MonoBehaviour
    {
        private const float Z = -0.04f;
        private Planet _planet;
        private Mesh _mesh;
        private Material _material;
        private readonly List<Vector3> _vertices = new List<Vector3>(512);
        private readonly List<Color32> _colors = new List<Color32>(512);
        private readonly List<int> _indices = new List<int>(1024);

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
                _mesh = new Mesh { name = "HazardZonesMesh", hideFlags = HideFlags.DontSave };
                _mesh.MarkDynamic();
                GetComponent<MeshFilter>().sharedMesh = _mesh;
            }
            if (_material == null)
            {
                Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                _material = new Material(shader) { hideFlags = HideFlags.DontSave };
                GetComponent<MeshRenderer>().sharedMaterial = _material;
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
            _colors.Clear();
            _indices.Clear();

            Polygon contour = _planet.Shape.Contour;
            foreach (ContourArcZone armored in _planet.ArmoredZones)
                AddBand(contour, armored, 0.14f, new Color32(130, 145, 165, 235), false);

            foreach (Planet.HazardZoneTrack z in _planet.HazardZones)
            {
                if (!z.Alive || z.Arc.Span <= 0) continue;
                switch (z.State)
                {
                    case HazardState.Dormant:
                        AddBand(contour, z.Arc, 0.09f, new Color32(115, 55, 70, 170), false);
                        break;
                    case HazardState.Alert:
                    {
                        float blink = 0.55f + 0.45f * Mathf.Sin((float)z.PhaseProgress * Mathf.PI * 6f);
                        byte a = (byte)Mathf.RoundToInt(235f * blink);
                        AddBand(contour, z.Arc, 0.16f, new Color32(255, 165, 30, a), true, 0.14f);
                        break;
                    }
                    case HazardState.Active:
                        AddBand(contour, z.Arc, 0.18f, new Color32(245, 35, 45, 245), true, 0.34f);
                        break;
                }
            }

            if (_planet.CorePoint.HasValue)
            {
                Vector2 center = PlanetMeshBuilder.ToVector2(_planet.CorePoint.Value);
                float margin = _planet.Config != null ? _planet.Config.coreMargin : 0.6f;
                AddDisc(center, 0.22f, new Color32(255, 215, 70, 250), Z - 0.005f);
                if (margin > 0.05f) AddRing(center, margin, 0.05f, new Color32(255, 220, 100, 110), Z - 0.004f);
            }

            _mesh.Clear();
            if (_vertices.Count == 0) return;
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_indices, 0);
            _mesh.RecalculateBounds();
        }

        private void AddBand(Polygon contour, ContourArcZone arc, float thickness, Color32 color, bool spikes, float spikeHeight = 0f)
        {
            int steps = Mathf.Max(4, Mathf.CeilToInt((float)arc.Span / 0.22f));
            int start = _vertices.Count;
            for (int i = 0; i <= steps; i++)
            {
                double s = arc.StartArc + arc.Span * i / steps;
                Vector2d p = ContourPath.PointAt(contour, s, out int edge, out _);
                Vector2d n = -PolygonUtils.InwardNormal(contour, edge);
                Vector2 inner = PlanetMeshBuilder.ToVector2(p - n * (thickness * 0.35f));
                Vector2 outer = PlanetMeshBuilder.ToVector2(p + n * (thickness * 0.65f));
                _vertices.Add(new Vector3(inner.x, inner.y, Z));
                _vertices.Add(new Vector3(outer.x, outer.y, Z));
                _colors.Add(color);
                _colors.Add(color);
            }
            for (int i = 0; i < steps; i++)
            {
                int a = start + 2 * i, b = a + 2;
                AddDoubleSidedQuad(a, b, b + 1, a + 1);
                if (spikes)
                {
                    double sMid = arc.StartArc + arc.Span * (i + 0.5) / steps;
                    Vector2d pMid = ContourPath.PointAt(contour, sMid, out int eMid, out _);
                    Vector2d nMid = -PolygonUtils.InwardNormal(contour, eMid);
                    Vector2 tip = PlanetMeshBuilder.ToVector2(pMid + nMid * (thickness * 0.65f + spikeHeight));
                    int tipIdx = _vertices.Count;
                    _vertices.Add(new Vector3(tip.x, tip.y, Z));
                    _colors.Add(color);
                    _indices.Add(a + 1); _indices.Add(b + 1); _indices.Add(tipIdx);
                    _indices.Add(a + 1); _indices.Add(tipIdx); _indices.Add(b + 1);
                }
            }
        }

        private void AddDoubleSidedQuad(int i0, int i1, int i2, int i3)
        {
            _indices.Add(i0); _indices.Add(i1); _indices.Add(i2);
            _indices.Add(i0); _indices.Add(i2); _indices.Add(i3);
            _indices.Add(i0); _indices.Add(i2); _indices.Add(i1);
            _indices.Add(i0); _indices.Add(i3); _indices.Add(i2);
        }

        private void AddDisc(Vector2 center, float radius, Color32 color, float z)
        {
            const int segs = 16;
            int cIdx = _vertices.Count;
            _vertices.Add(new Vector3(center.x, center.y, z));
            _colors.Add(color);
            for (int i = 0; i < segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                _vertices.Add(new Vector3(center.x + Mathf.Cos(a) * radius, center.y + Mathf.Sin(a) * radius, z));
                _colors.Add(color);
            }
            for (int i = 0; i < segs; i++)
            {
                int i1 = cIdx + 1 + i, i2 = cIdx + 1 + (i + 1) % segs;
                _indices.Add(cIdx); _indices.Add(i2); _indices.Add(i1);
                _indices.Add(cIdx); _indices.Add(i1); _indices.Add(i2);
            }
        }

        private void AddRing(Vector2 center, float radius, float thickness, Color32 color, float z)
        {
            const int segs = 28;
            float rIn = Mathf.Max(0.01f, radius - thickness * 0.5f), rOut = radius + thickness * 0.5f;
            int start = _vertices.Count;
            for (int i = 0; i <= segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                _vertices.Add(new Vector3(center.x + d.x * rIn, center.y + d.y * rIn, z));
                _vertices.Add(new Vector3(center.x + d.x * rOut, center.y + d.y * rOut, z));
                _colors.Add(color);
                _colors.Add(color);
            }
            for (int i = 0; i < segs; i++)
            {
                int b0 = start + 2 * i, b1 = b0 + 2;
                AddDoubleSidedQuad(b0, b1, b1 + 1, b0 + 1);
            }
        }
    }
}
