using System.Collections.Generic;
using Topiaire.Core;
using UnityEngine;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Aperçu de la galerie en pointillé (CdC §2) : contour du rectangle de forage, blanc si le forage est accepté,
    /// rouge s'il est refusé. Mesh de tirets reconstruit seulement quand le plan change ; enfant de la planète.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class DrillPreview : MonoBehaviour
    {
        [SerializeField] private float dash = 0.18f;
        [SerializeField] private float gap = 0.12f;
        [SerializeField] private float thickness = 0.05f;
        [SerializeField] private Color accepted = new Color(1f, 1f, 1f, 0.9f);
        [SerializeField] private Color refused = new Color(1f, 0.2f, 0.15f, 0.9f);

        private const float Z = -0.05f;
        private Mesh _mesh;
        private MeshRenderer _renderer;
        private MaterialPropertyBlock _block;
        private DrillPlan _shown;
        private readonly List<Vector3> _v = new List<Vector3>(512);
        private readonly List<int> _i = new List<int>(768);

        private void Awake() => EnsureInitialized();

        // Les champs non sérialisés sont perdus après un rechargement de domaine en Play : on les recrée à la demande.
        private void EnsureInitialized()
        {
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "DrillPreview", hideFlags = HideFlags.DontSave };
                _mesh.MarkDynamic();
                GetComponent<MeshFilter>().sharedMesh = _mesh;
            }
            if (_renderer == null) _renderer = GetComponent<MeshRenderer>();
            if (_block == null) _block = new MaterialPropertyBlock();
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }

        public void Hide()
        {
            EnsureInitialized();
            _renderer.enabled = false;
            _shown = null;
        }

        public void Show(DrillPlan plan)
        {
            EnsureInitialized();
            _renderer.enabled = true;
            if (ReferenceEquals(plan, _shown)) return;
            _shown = plan;

            CutResult c = plan.Cut;
            double length = c != null && c.SExit > 0 ? c.SExit : 2 * plan.Width;
            double h = plan.Width * 0.5;
            Vector2d e = plan.Entry, s = plan.Direction, t = s.PerpendicularCcw;
            Vector2d p0 = e - t * h, p1 = e + s * length - t * h, p2 = e + s * length + t * h, p3 = e + t * h;

            _v.Clear();
            _i.Clear();
            Dashed(p0, p1);
            Dashed(p3, p2);
            Dashed(p1, p2);
            Dashed(p0, p3);
            _mesh.Clear();
            _mesh.SetVertices(_v);
            _mesh.SetTriangles(_i, 0);
            _mesh.RecalculateBounds();

            _block.SetColor("_BaseColor", plan.IsAccepted ? accepted : refused);
            _block.SetColor("_Color", plan.IsAccepted ? accepted : refused);
            _renderer.SetPropertyBlock(_block);
        }

        private void Dashed(Vector2d a, Vector2d b)
        {
            Vector2 pa = new Vector2((float)a.X, (float)a.Y), pb = new Vector2((float)b.X, (float)b.Y);
            float len = Vector2.Distance(pa, pb);
            if (len < 1e-4f) return;
            Vector2 dir = (pb - pa) / len;
            Vector2 n = new Vector2(-dir.y, dir.x) * (thickness * 0.5f);
            for (float d = 0f; d < len; d += dash + gap)
            {
                Vector2 q0 = pa + dir * d, q1 = pa + dir * Mathf.Min(len, d + dash);
                int k = _v.Count;
                _v.Add(new Vector3(q0.x - n.x, q0.y - n.y, Z));
                _v.Add(new Vector3(q1.x - n.x, q1.y - n.y, Z));
                _v.Add(new Vector3(q1.x + n.x, q1.y + n.y, Z));
                _v.Add(new Vector3(q0.x + n.x, q0.y + n.y, Z));
                // Recto et verso : visible quel que soit le sens du tiret.
                _i.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2, k, k + 1, k + 2, k, k + 2, k + 3 });
            }
        }
    }
}
