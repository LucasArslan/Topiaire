using System.Collections.Generic;
using Topiaire.Core;
using UnityEngine;

namespace Topiaire.Rendering
{
    /// <summary>Que dessiner dans le mode debug (CdC §10).</summary>
    [System.Serializable]
    public struct GizmoOptions
    {
        public bool contour;
        public bool vertices;
        public bool indices;
        public bool normals;
        public bool triangles;

        public static GizmoOptions Default => new GizmoOptions { contour = true, vertices = true };
    }

    /// <summary>
    /// Mode debug géométrique : sommets, indices, normales sortantes et triangles, dessinés avec les Gizmos
    /// dans le repère de l'objet. La galerie et le rejeu du dernier forage s'ajoutent en J2 et J3.
    /// </summary>
    public static class GeometryGizmos
    {
        private static readonly Color ContourColor = new Color(1f, 0.85f, 0.1f);
        private static readonly Color VertexColor = new Color(1f, 0.4f, 0.1f);
        private static readonly Color NormalColor = new Color(0.2f, 0.6f, 1f);
        private static readonly Color TriangleColor = new Color(0.3f, 1f, 0.9f, 0.6f);

        public static void Draw(Transform transform, IReadOnlyList<Vector2d> contour, IReadOnlyList<int> triangles, GizmoOptions o)
        {
            if (contour == null || contour.Count < 2) return;
            Matrix4x4 previous = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            int n = contour.Count;

            if (o.triangles && triangles != null)
            {
                Gizmos.color = TriangleColor;
                for (int k = 0; k + 2 < triangles.Count; k += 3)
                {
                    Vector3 a = V3(contour[triangles[k]]), b = V3(contour[triangles[k + 1]]), c = V3(contour[triangles[k + 2]]);
                    Gizmos.DrawLine(a, b);
                    Gizmos.DrawLine(b, c);
                    Gizmos.DrawLine(c, a);
                }
            }

            for (int i = 0; i < n; i++)
            {
                Vector3 p = V3(contour[i]), q = V3(contour[(i + 1) % n]);
                float size = HandleSize(transform.TransformPoint(p));

                if (o.contour)
                {
                    Gizmos.color = ContourColor;
                    Gizmos.DrawLine(p, q);
                }
                if (o.vertices)
                {
                    Gizmos.color = i == 0 ? Color.white : VertexColor; // le sommet 0 est repéré en blanc
                    Gizmos.DrawSphere(p, size * 0.06f);
                }
                if (o.normals)
                {
                    // Normale sortante d'une arête anti-horaire [p, q] : (dy, −dx) normalisé.
                    Vector3 d = q - p;
                    Vector3 normal = new Vector3(d.y, -d.x, 0f).normalized;
                    Vector3 mid = (p + q) * 0.5f;
                    Gizmos.color = NormalColor;
                    Gizmos.DrawLine(mid, mid + normal * size * 0.4f);
                }
#if UNITY_EDITOR
                if (o.indices)
                    UnityEditor.Handles.Label(transform.TransformPoint(p), i.ToString());
#endif
            }

            Gizmos.matrix = previous;
        }

        private static Vector3 V3(Vector2d v) => new Vector3((float)v.X, (float)v.Y, 0f);

        private static float HandleSize(Vector3 worldPosition)
        {
#if UNITY_EDITOR
            return UnityEditor.HandleUtility.GetHandleSize(worldPosition);
#else
            return 1f;
#endif
        }
    }
}
