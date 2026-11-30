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
    /// J3 : fragments à uvOffset propre (<see cref="FragmentSet"/>) et cicatrices (sous-mesh 2).
    /// </summary>
    public sealed class PlanetMeshBuilder
    {
        private readonly EarClippingTriangulator _triangulator = new EarClippingTriangulator();
        private readonly List<int> _contourTriangles = new List<int>(1536);
        private readonly List<Vector3> _vertices = new List<Vector3>(2560);
        private readonly List<Vector2> _uvs = new List<Vector2>(2560);
        private readonly List<int> _faceIndices = new List<int>(1536);
        private readonly List<int> _wallIndices = new List<int>(3072);
        private readonly List<int> _scarIndices = new List<int>(256);
        private readonly List<int> _fragmentTriangles = new List<int>(1536);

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
            FinishNormals(mesh);
            mesh.RecalculateBounds();
            return true;
        }

        /// <summary>
        /// Reconstruit <paramref name="mesh"/> depuis les fragments (face, sous-mesh 0, chaque fragment avec son
        /// uvOffset : sommets dupliqués le long des coutures car leurs UV diffèrent), le contour (parois, sous-mesh 1)
        /// et les cicatrices (sous-mesh 2 : bandes de largeur <paramref name="scarWidth"/>, juste devant la face).
        /// Un fragment qui ne se triangule pas est ignoré et compté dans <see cref="LastSkippedFragments"/>.
        /// </summary>
        public bool Build(Mesh mesh, FragmentSet fragments, IReadOnlyList<Vector2d> contour, float uvScale, float wallDepth, float scarWidth)
        {
            _vertices.Clear();
            _uvs.Clear();
            _faceIndices.Clear();
            _wallIndices.Clear();
            _scarIndices.Clear();
            _contourTriangles.Clear();
            LastSkippedFragments = 0;

            foreach (Fragment f in fragments.Fragments)
            {
                // Triangulation gardée par le fragment si elle existe (un fragment translaté n'est pas retriangulé).
                _fragmentTriangles.Clear();
                if (f.Triangles != null) _fragmentTriangles.AddRange(f.Triangles);
                else if (!_triangulator.Triangulate(f.Shape, _fragmentTriangles))
                {
                    LastSkippedFragments++;
                    continue;
                }
                int b = _vertices.Count;
                Vector2 offset = ToVector2(f.UvOffset);
                for (int i = 0; i < f.Shape.Count; i++)
                {
                    Vector2 p = ToVector2(f.Shape[i]);
                    _vertices.Add(new Vector3(p.x, p.y, 0f));
                    _uvs.Add((p + offset) * uvScale);
                }
                for (int k = 0; k < _fragmentTriangles.Count; k += 3)
                {
                    _faceIndices.Add(b + _fragmentTriangles[k]);
                    _faceIndices.Add(b + _fragmentTriangles[k + 2]);
                    _faceIndices.Add(b + _fragmentTriangles[k + 1]);
                }
            }
            if (_faceIndices.Count == 0) return false;

            EnsureContourScratch(contour.Count, contour);
            AddWalls(contour, uvScale, wallDepth);
            AddScars(fragments.Scars, scarWidth);
            int shadeStart = _vertices.Count;
            AddEdgeShade(contour);

            mesh.Clear();
            mesh.indexFormat = _vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uvs);
            bool shade = _shadeIndices.Count > 0;
            mesh.subMeshCount = shade ? 4 : 3;
            mesh.SetTriangles(_faceIndices, 0, false);
            mesh.SetTriangles(_wallIndices, 1, false);
            mesh.SetTriangles(_scarIndices, 2, false);
            if (shade)
            {
                mesh.SetTriangles(_shadeIndices, 3, false);
                _colors.Clear();
                for (int i = 0; i < shadeStart; i++) _colors.Add(new Color32(255, 255, 255, 255));
                _colors.AddRange(_shadeColors);
                mesh.SetColors(_colors);
            }
            FinishNormals(mesh);
            mesh.RecalculateBounds();
            return true;
        }

        /// <summary>
        /// Ombre de bord (sous-mesh 3, transparent, couleurs de sommets) : dégradé sombre du contour vers l'intérieur
        /// sur <see cref="EdgeShadeWidth"/>, pour l'effet « coussin » d'un buisson bombé. 0 = désactivée.
        /// </summary>
        public float EdgeShadeWidth { get; set; }

        /// <summary>Opacité de l'ombre de bord au contour (0-1).</summary>
        public float EdgeShadeAlpha { get; set; } = 0.55f;

        private readonly List<int> _shadeIndices = new List<int>(2048);
        private readonly List<Color32> _shadeColors = new List<Color32>(2048);
        private readonly List<Color32> _colors = new List<Color32>(4096);

        /// <summary>
        /// Anneau intérieur : sommet i décalé de −m·d·onglet, où d = min(largeur, 0,4 × épaisseur locale) ; l'épaisseur
        /// locale est la distance au contour le long de −m (rayon contre les arêtes proches, via une grille uniforme :
        /// O(n) en pratique au lieu de O(n²)) : l'ombre ne déborde pas de l'autre côté d'une partie fine.
        /// </summary>
        private void AddEdgeShade(IReadOnlyList<Vector2d> contour)
        {
            _shadeIndices.Clear();
            _shadeColors.Clear();
            if (EdgeShadeWidth <= 0f) return;
            int n = contour.Count;
            int start = _vertices.Count;
            const float z = -0.004f;
            byte edgeAlpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(EdgeShadeAlpha) * 255f);
            // Portée maximale du rayon : onglet ≤ 2 (1 / max(0,5 ; m·n)).
            _edgeGrid.Build(contour, 2.5 * EdgeShadeWidth * 2.0);
            for (int i = 0; i <= n; i++)
            {
                int k = i % n;
                Vector2 prev = _edgeNormals[(k + n - 1) % n], next = _edgeNormals[k];
                Vector2 sum = prev + next;
                Vector2 m = sum.sqrMagnitude > 1e-8f ? sum.normalized : next;
                float miter = 1f / Mathf.Max(0.5f, Vector2.Dot(m, next));
                Vector2 p = ToVector2(contour[k]);
                float thickness = _edgeGrid.RayToContour(contour, contour[k], new Vector2d(-m.x, -m.y), k, 2.5 * EdgeShadeWidth * miter);
                float d = Mathf.Min(EdgeShadeWidth * miter, 0.4f * thickness);
                Vector2 q = p - m * d;
                _vertices.Add(new Vector3(p.x, p.y, z));
                _vertices.Add(new Vector3(q.x, q.y, z));
                _uvs.Add(Vector2.zero);
                _uvs.Add(Vector2.zero);
                _shadeColors.Add(new Color32(0, 0, 0, edgeAlpha));
                _shadeColors.Add(new Color32(0, 0, 0, 0));
            }
            for (int i = 0; i < n; i++)
            {
                int a = start + 2 * i, b = a + 2;
                // Vu depuis −z : (contour i, intérieur i+1, contour i+1) puis (contour i, intérieur i, intérieur i+1).
                _shadeIndices.Add(a);
                _shadeIndices.Add(b + 1);
                _shadeIndices.Add(b);
                _shadeIndices.Add(a);
                _shadeIndices.Add(a + 1);
                _shadeIndices.Add(b + 1);
            }
        }

        private readonly EdgeGrid _edgeGrid = new EdgeGrid();

        /// <summary>
        /// Grille uniforme des arêtes du contour, réutilisée d'un Build à l'autre. Une arête est inscrite dans toutes les
        /// cellules que touche sa boîte englobante ; un rayon de portée L ne teste que les arêtes des cellules de sa
        /// propre boîte. Exact : un point d'intersection à distance ≤ L est dans la boîte du rayon et sur l'arête,
        /// donc la boîte de l'arête partage cette cellule.
        /// </summary>
        private sealed class EdgeGrid
        {
            private const int BucketMask = 2047; // table de hachage plate 2048 entrées, zéro allocation
            private readonly int[] _buckets;
            private readonly List<int> _usedBuckets = new List<int>(1024);
            private readonly List<long> _bucketKeys = new List<long>(2048);
            private readonly List<int> _keyNext = new List<int>(2048);
            private readonly List<int> _headEdge = new List<int>(2048);
            private readonly List<int> _next = new List<int>(2048);
            private readonly List<int> _edge = new List<int>(2048);
            private int[] _stamp = new int[0];
            private int _query;
            private double _invCell = 1;

            public EdgeGrid()
            {
                _buckets = new int[BucketMask + 1];
                for (int i = 0; i < _buckets.Length; i++) _buckets[i] = -1;
            }

            private static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;
            private static int Hash(long key) => (int)((key ^ (key >> 32)) * 2654435761L) & BucketMask;
            private int Cell(double v) => (int)System.Math.Floor(v * _invCell);

            private int GetOrAddCell(long key)
            {
                int b = Hash(key);
                for (int c = _buckets[b]; c >= 0; c = _keyNext[c])
                    if (_bucketKeys[c] == key) return c;
                if (_buckets[b] < 0) _usedBuckets.Add(b);
                int idx = _bucketKeys.Count;
                _bucketKeys.Add(key);
                _keyNext.Add(_buckets[b]);
                _headEdge.Add(-1);
                _buckets[b] = idx;
                return idx;
            }

            private int FindCell(long key)
            {
                for (int c = _buckets[Hash(key)]; c >= 0; c = _keyNext[c])
                    if (_bucketKeys[c] == key) return _headEdge[c];
                return -1;
            }

            public void Build(IReadOnlyList<Vector2d> c, double cellSize)
            {
                for (int i = 0; i < _usedBuckets.Count; i++) _buckets[_usedBuckets[i]] = -1;
                _usedBuckets.Clear();
                _bucketKeys.Clear();
                _keyNext.Clear();
                _headEdge.Clear();
                _next.Clear();
                _edge.Clear();
                int n = c.Count;
                _invCell = cellSize > 1e-6 ? 1.0 / cellSize : 1.0;
                if (_stamp.Length < n) _stamp = new int[n * 2];
                for (int e = 0; e < n; e++)
                {
                    Vector2d a = c[e], b = c[(e + 1) % n];
                    int x0 = Cell(System.Math.Min(a.X, b.X)), x1 = Cell(System.Math.Max(a.X, b.X));
                    int y0 = Cell(System.Math.Min(a.Y, b.Y)), y1 = Cell(System.Math.Max(a.Y, b.Y));
                    for (int x = x0; x <= x1; x++)
                    for (int y = y0; y <= y1; y++)
                    {
                        int cellIdx = GetOrAddCell(Key(x, y));
                        _next.Add(_headEdge[cellIdx]);
                        _headEdge[cellIdx] = _edge.Count;
                        _edge.Add(e);
                    }
                }
            }

            /// <summary>Distance de <paramref name="o"/> au contour le long de <paramref name="dir"/> (arêtes voisines exclues).</summary>
            public float RayToContour(IReadOnlyList<Vector2d> c, Vector2d o, Vector2d dir, int vertex, double maxDist)
            {
                int n = c.Count;
                double best = maxDist;
                Vector2d end = o + dir * maxDist;
                int x0 = Cell(System.Math.Min(o.X, end.X)), x1 = Cell(System.Math.Max(o.X, end.X));
                int y0 = Cell(System.Math.Min(o.Y, end.Y)), y1 = Cell(System.Math.Max(o.Y, end.Y));
                if (++_query == int.MaxValue)
                {
                    System.Array.Clear(_stamp, 0, _stamp.Length);
                    _query = 1;
                }
                int prevEdge = (vertex + n - 1) % n;
                for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                {
                    for (int it = FindCell(Key(x, y)); it >= 0; it = _next[it])
                    {
                        int e = _edge[it];
                        if (_stamp[e] == _query) continue;
                        _stamp[e] = _query;
                        if (e == vertex || e == prevEdge) continue;
                        Vector2d a = c[e], ab = c[(e + 1) % n] - a;
                        double den = dir.Cross(ab);
                        if (System.Math.Abs(den) < 1e-12) continue;
                        Vector2d ao = a - o;
                        double t = ao.Cross(ab) / den;  // distance le long du rayon
                        double u = ao.Cross(dir) / den; // position sur l'arête
                        if (t > 1e-6 && u >= 0 && u <= 1 && t < best) best = t;
                    }
                }
                return (float)best;
            }
        }

        /// <summary>Fragments ignorés au dernier Build (triangulation impossible) : doit rester 0.</summary>
        public int LastSkippedFragments { get; private set; }

        private void AddScars(IReadOnlyList<Scar> scars, float width)
        {
            const float z = -0.01f; // juste devant la face (la caméra regarde vers +z)
            foreach (Scar s in scars)
            {
                Vector2 a = ToVector2(s.A), b = ToVector2(s.B);
                Vector2 dir = b - a;
                if (dir.sqrMagnitude < 1e-12f) continue;
                Vector2 n = new Vector2(-dir.y, dir.x).normalized * (width * 0.5f);
                int i = _vertices.Count;
                _vertices.Add(new Vector3(a.x - n.x, a.y - n.y, z));
                _vertices.Add(new Vector3(b.x - n.x, b.y - n.y, z));
                _vertices.Add(new Vector3(b.x + n.x, b.y + n.y, z));
                _vertices.Add(new Vector3(a.x + n.x, a.y + n.y, z));
                _uvs.Add(new Vector2(0, 0));
                _uvs.Add(new Vector2(1, 0));
                _uvs.Add(new Vector2(1, 1));
                _uvs.Add(new Vector2(0, 1));
                // Même convention que la face : indices inversés pour être vus depuis −z.
                _scarIndices.Add(i);
                _scarIndices.Add(i + 2);
                _scarIndices.Add(i + 1);
                _scarIndices.Add(i);
                _scarIndices.Add(i + 3);
                _scarIndices.Add(i + 2);
            }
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

        /// <summary>
        /// Largeur du bord arrondi (unités) : 0 = parois droites (J1). Au-delà, un quart de cercle relie la face
        /// (normale vers la caméra) à la paroi (normale sortante), avec des normales lissées par sommet : la planète
        /// paraît bombée sous la lumière. Le bord déborde du contour de cette largeur, derrière la face (z ≥ 0) :
        /// purement visuel, le contour et le collider ne changent pas.
        /// </summary>
        public float BevelWidth { get; set; }

        /// <summary>Nombre de segments du quart de cercle du bord arrondi.</summary>
        public int BevelSegments { get; set; } = 4;

        private readonly List<Vector3> _normalsBuffer = new List<Vector3>(4096);
        private readonly List<Vector3> _rimNormals = new List<Vector3>(2048);
        private int _rimStart = -1;

        /// <summary>Normales : calculées, puis celles du bord arrondi remplacées ; tangentes pour les normal maps.</summary>
        private void FinishNormals(Mesh mesh)
        {
            if (_rimStart < 0)
            {
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                return;
            }
            // Bord arrondi présent : normales et tangentes écrites directement (Recalculate* coûtait ~6 ms sur 500 sommets).
            // Hors bord, tout est plan face à la caméra : n = −z, tangente +x (UV planaire), w = −1 pour une bitangente +y.
            int count = _vertices.Count;
            _normalsBuffer.Clear();
            _tangentsBuffer.Clear();
            var flatN = new Vector3(0f, 0f, -1f);
            var flatT = new Vector4(1f, 0f, 0f, -1f);
            for (int i = 0; i < count; i++)
            {
                int r = i - _rimStart;
                bool rim = r >= 0 && r < _rimNormals.Count;
                _normalsBuffer.Add(rim ? _rimNormals[r] : flatN);
                _tangentsBuffer.Add(rim ? _rimTangents[r] : flatT);
            }
            mesh.SetNormals(_normalsBuffer);
            mesh.SetTangents(_tangentsBuffer);
        }

        private readonly List<Vector4> _tangentsBuffer = new List<Vector4>(4096);
        private readonly List<Vector4> _rimTangents = new List<Vector4>(2048);

        /// <summary>
        /// Bord arrondi puis paroi, en anneaux de n + 1 sommets (le dernier répète le premier pour l'UV).
        /// Normale sortante lissée au sommet i : m = normalise(nₑ(i−1) + nₑ(i)) ; décalage en onglet b·m / max(0,35 ; m·nₑ).
        /// Anneau k (θ = k/K · π/2) : décalage b·sin θ, profondeur b·(1 − cos θ), normale m·sin θ − z·cos θ.
        /// UV : (abscisse curviligne, longueur parcourue sur le profil) × échelle.
        /// </summary>
        private Vector2[] _edgeNormals = new Vector2[0];
        private Vector2[] _miterDir = new Vector2[0];
        private float[] _miterScale = new float[0];
        private float[] _arcBuffer = new float[0];

        private void EnsureContourScratch(int n, IReadOnlyList<Vector2d> contour)
        {
            if (_edgeNormals.Length < n)
            {
                int cap = Mathf.Max(n * 2, 512);
                _edgeNormals = new Vector2[cap];
                _miterDir = new Vector2[cap];
                _miterScale = new float[cap];
                _arcBuffer = new float[cap + 1];
            }
            _arcBuffer[0] = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector2d d = contour[(i + 1) % n] - contour[i];
                double l = d.Length;
                _edgeNormals[i] = l > 0 ? new Vector2((float)(d.Y / l), (float)(-d.X / l)) : Vector2.zero;
                _arcBuffer[i + 1] = _arcBuffer[i] + (float)l;
            }
        }

        private void AddBeveledWalls(IReadOnlyList<Vector2d> contour, float uvScale, float depth)
        {
            int n = contour.Count;
            float b = BevelWidth;
            int segments = Mathf.Max(1, BevelSegments);
            EnsureContourScratch(n, contour);
            for (int i = 0; i < n; i++)
            {
                Vector2 prev = _edgeNormals[(i + n - 1) % n], next = _edgeNormals[i];
                Vector2 sum = prev + next;
                _miterDir[i] = sum.sqrMagnitude > 1e-8f ? sum.normalized : next;
                _miterScale[i] = 1f / Mathf.Max(0.35f, Vector2.Dot(_miterDir[i], next));
            }

            _rimStart = _vertices.Count;
            int rings = segments + 2; // anneaux du quart de cercle + fond de paroi
            float bottom = Mathf.Max(depth, b + 0.01f);
            float profile = 0f;
            for (int r = 0; r < rings; r++)
            {
                float offset, z;
                Vector3 normalPart; // (m·a, −b) : composantes sortante et vers la caméra
                if (r <= segments)
                {
                    float theta = r * Mathf.PI * 0.5f / segments;
                    offset = b * Mathf.Sin(theta);
                    z = b * (1f - Mathf.Cos(theta));
                    normalPart = new Vector3(Mathf.Sin(theta), Mathf.Cos(theta), 0f);
                    if (r > 0) profile += b * Mathf.PI * 0.5f / segments;
                }
                else
                {
                    offset = b;
                    z = bottom;
                    normalPart = new Vector3(1f, 0f, 0f);
                    profile += bottom - b;
                }
                for (int i = 0; i <= n; i++)
                {
                    int k = i % n;
                    Vector2 mk = _miterDir[k];
                    Vector2 p = ToVector2(contour[k]) + mk * (offset * _miterScale[k]);
                    _vertices.Add(new Vector3(p.x, p.y, z));
                    _uvs.Add(new Vector2(_arcBuffer[i] * uvScale, profile * uvScale));
                    var nrm = new Vector3(mk.x * normalPart.x, mk.y * normalPart.x, -normalPart.y).normalized;
                    _rimNormals.Add(nrm);
                    // Tangente = sens de l'abscisse curviligne (u) ; bitangente = descente le long du profil (v).
                    var tan = new Vector3(-mk.y, mk.x, 0f);
                    var down = new Vector3(mk.x * normalPart.y, mk.y * normalPart.y, normalPart.x);
                    float w = Vector3.Dot(Vector3.Cross(nrm, tan), down) < 0f ? -1f : 1f;
                    _rimTangents.Add(new Vector4(tan.x, tan.y, 0f, w));
                }
            }
            for (int r = 0; r + 1 < rings; r++)
            {
                int a0 = _rimStart + r * (n + 1), a1 = a0 + n + 1;
                for (int i = 0; i < n; i++)
                {
                    // Même sens que les parois droites : (p, q, q plus profond), (p, q plus profond, p plus profond).
                    _wallIndices.Add(a0 + i);
                    _wallIndices.Add(a0 + i + 1);
                    _wallIndices.Add(a1 + i + 1);
                    _wallIndices.Add(a0 + i);
                    _wallIndices.Add(a1 + i + 1);
                    _wallIndices.Add(a1 + i);
                }
            }
        }

        private void AddWalls(IReadOnlyList<Vector2d> contour, float uvScale, float depth)
        {
            _rimStart = -1;
            _rimNormals.Clear();
            _rimTangents.Clear();
            if (BevelWidth > 0f)
            {
                AddBeveledWalls(contour, uvScale, depth);
                return;
            }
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
