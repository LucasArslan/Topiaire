using System.Collections.Generic;
using Topiaire.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Topiaire.Rendering
{
    /// <summary>
    /// Construit le Mesh de la planète depuis son contour (CdC §5.4). C'est la frontière Unity :
    /// seule conversion double → float du projet.
    /// <list type="bullet">
    /// <item>Sous-mesh 0 (face, z = 0) : triangles de l'ear clipping, ordre des indices inversé car Unity
    /// considère les triangles horaires comme faces avant ; UV = (position + uvOffset) × échelle.</item>
    /// <item>Sous-mesh 1 (parois, de z = 0 à z = h, vers l'arrière) : par arête [p, q], 4 sommets non
    /// partagés (arêtes nettes) et 2 triangles ; UV = (abscisse curviligne, profondeur) × échelle.</item>
    /// </list>
    /// Le même objet Mesh est réutilisé, toutes les listes sont pré-allouées et réutilisées.
    /// J1 : un seul fragment (le contour entier). Les fragments à uvOffset propre et la soudure des
    /// sommets identiques (grille 0,001) arrivent en J3.
    /// </summary>
    public sealed class PlanetMeshBuilder
    {
        private readonly EarClippingTriangulator _triangulator = new EarClippingTriangulator();
        private readonly List<int> _contourTriangles = new List<int>(1536);
        private readonly List<Vector3> _vertices = new List<Vector3>(2560);
        private readonly List<Vector2> _uvs = new List<Vector2>(2560);
        private readonly List<int> _faceIndices = new List<int>(1536);
        private readonly List<int> _wallIndices = new List<int>(3072);

        /// <summary>Triangles du dernier contour construit, en indices de contour (pour les Gizmos).</summary>
        public IReadOnlyList<int> LastTriangles => _contourTriangles;

        /// <summary>Crée un Mesh destiné à être reconstruit souvent (MarkDynamic), non sauvegardé avec la scène.</summary>
        public static Mesh CreateDynamicMesh(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
            return mesh;
        }

        public static Vector2 ToVector2(Vector2d v) => new Vector2((float)v.X, (float)v.Y);

        /// <summary>
        /// Reconstruit <paramref name="mesh"/> depuis un contour anti-horaire valide.
        /// Renvoie false (mesh inchangé) si la triangulation échoue.
        /// </summary>
        public bool Build(Mesh mesh, IReadOnlyList<Vector2d> contour, Vector2 uvOffset, float uvScale, float wallDepth)
        {
            if (!_triangulator.Triangulate(contour, _contourTriangles)) return false;

            _vertices.Clear();
            _uvs.Clear();
            _faceIndices.Clear();
            _wallIndices.Clear();

            AddFace(contour, uvOffset, uvScale);
            AddWalls(contour, uvScale, wallDepth);

            mesh.Clear();
            mesh.indexFormat = _vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(_faceIndices, 0, false);
            mesh.SetTriangles(_wallIndices, 1, false);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return true;
        }

        private void AddFace(IReadOnlyList<Vector2d> contour, Vector2 uvOffset, float uvScale)
        {
            for (int i = 0; i < contour.Count; i++)
            {
                Vector2 p = ToVector2(contour[i]);
                _vertices.Add(new Vector3(p.x, p.y, 0f));
                _uvs.Add((p + uvOffset) * uvScale);
            }

            // Triangle anti-horaire (a, b, c) → (a, c, b) : horaire, face avant pour Unity vue depuis −z.
            for (int k = 0; k < _contourTriangles.Count; k += 3)
            {
                _faceIndices.Add(_contourTriangles[k]);
                _faceIndices.Add(_contourTriangles[k + 2]);
                _faceIndices.Add(_contourTriangles[k + 1]);
            }
        }

        private void AddWalls(IReadOnlyList<Vector2d> contour, float uvScale, float depth)
        {
            int n = contour.Count;
            double arcLength = 0; // abscisse curviligne cumulée, en double pour ne pas dériver
            for (int i = 0; i < n; i++)
            {
                Vector2d pd = contour[i], qd = contour[(i + 1) % n];
                double length = (qd - pd).Length;
                Vector2 p = ToVector2(pd), q = ToVector2(qd);
                float s0 = (float)arcLength * uvScale;
                float s1 = (float)(arcLength + length) * uvScale;
                float d = depth * uvScale;

                int b = _vertices.Count;
                _vertices.Add(new Vector3(p.x, p.y, 0f));
                _vertices.Add(new Vector3(q.x, q.y, 0f));
                _vertices.Add(new Vector3(q.x, q.y, depth));
                _vertices.Add(new Vector3(p.x, p.y, depth));
                _uvs.Add(new Vector2(s0, 0f));
                _uvs.Add(new Vector2(s1, 0f));
                _uvs.Add(new Vector2(s1, d));
                _uvs.Add(new Vector2(s0, d));

                // Normale = (q − p) × (h·z) = h·(dy, −dx, 0) : vers l'extérieur d'un contour anti-horaire.
                _wallIndices.Add(b);
                _wallIndices.Add(b + 1);
                _wallIndices.Add(b + 2);
                _wallIndices.Add(b);
                _wallIndices.Add(b + 2);
                _wallIndices.Add(b + 3);

                arcLength += length;
            }
        }
    }
}
