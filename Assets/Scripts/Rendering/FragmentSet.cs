using System.Collections.Generic;
using Topiaire.Core;

namespace Topiaire.Rendering
{
    /// <summary>Un fragment de face : une partie de la matière qui garde son propre décalage de texture.</summary>
    public readonly struct Fragment
    {
        /// <summary>Contour anti-horaire, repère de la planète.</summary>
        public readonly Polygon Shape;

        /// <summary>uv = (position + UvOffset) × échelle (CdC §5.4).</summary>
        public readonly Vector2d UvOffset;

        /// <summary>
        /// Triangulation de <see cref="Shape"/> (indices, triangles anti-horaires), ou null si pas encore calculée.
        /// Une translation ne la change pas : un fragment que le forage ne coupe pas la garde (performance, CdC §10).
        /// </summary>
        public readonly int[] Triangles;

        public Fragment(Polygon shape, Vector2d uvOffset, int[] triangles = null)
        {
            Shape = shape;
            UvOffset = uvOffset;
            Triangles = triangles;
        }
    }

    /// <summary>Segment de cicatrice (ligne de greffe), repère de la planète.</summary>
    public readonly struct Scar
    {
        public readonly Vector2d A, B;

        public Scar(Vector2d a, Vector2d b)
        {
            A = a;
            B = b;
        }
    }

    /// <summary>
    /// Fragments de la face de la planète (CdC §5.4). Avec des UV calculées depuis la position, la texture glisserait
    /// à chaque rassemblement : chaque fragment garde son uvOffset, et quand il se translate de Δ, uvOffset −= Δ.
    /// <list type="bullet">
    /// <item>À chaque forage, chaque fragment est découpé par les droites t = −w/2 et t = +w/2
    /// (<see cref="LineSplitter"/>, code de la section 1). Chaque partie suit la translation de son morceau
    /// (<see cref="DrillOutcome.Locate"/>) ; ce qui est dans la galerie ou dans un morceau éjecté disparaît.</item>
    /// <item>Parties de moins de <c>minArea</c> supprimées.</item>
    /// <item>Au-delà de <c>maxCount</c> fragments, ou après une union du repli (ResolveOverlap), consolidation : un
    /// seul fragment, le nouveau contour, avec l'uvOffset du plus grand fragment (V1, voir DECISIONS.md).</item>
    /// <item>Cicatrice : la partie commune des deux cordes, sur t = 0 après rassemblement. Les cicatrices suivent les
    /// forages suivants comme la matière (leur milieu décide).</item>
    /// </list>
    /// </summary>
    public sealed class FragmentSet
    {
        private readonly List<Fragment> _fragments = new List<Fragment>(16);
        private readonly List<Scar> _scars = new List<Scar>(8);
        private readonly List<Vector2d> _lastShifts = new List<Vector2d>(16);
        private LineSplitter _splitter;
        private EarClippingTriangulator _triangulator;
        private List<Polygon> _below, _notBelow, _parts;
        private List<Vector2d> _local, _moved;
        private List<int> _tri;
        private List<Fragment> _nextBuf;
        private List<Vector2d> _shiftsBuf;

        private void EnsureScratch()
        {
            _splitter ??= new LineSplitter();
            _triangulator ??= new EarClippingTriangulator();
            _below ??= new List<Polygon>(8);
            _notBelow ??= new List<Polygon>(8);
            _parts ??= new List<Polygon>(16);
            _local ??= new List<Vector2d>(256);
            _moved ??= new List<Vector2d>(256);
            _tri ??= new List<int>(256);
            _nextBuf ??= new List<Fragment>(32);
            _shiftsBuf ??= new List<Vector2d>(32);
        }

        public IReadOnlyList<Fragment> Fragments => _fragments;
        public IReadOnlyList<Scar> Scars => _scars;

        /// <summary>
        /// Translation reçue par chaque fragment au dernier forage (même ordre que <see cref="Fragments"/>) : sert à
        /// regrouper les fragments par morceau pour l'animation. Vide après une consolidation ou un Reset.
        /// </summary>
        public IReadOnlyList<Vector2d> LastShifts => _lastShifts;

        /// <summary>Nombre de consolidations effectuées (statistique).</summary>
        public int Consolidations { get; private set; }

        /// <summary>Cause de la dernière consolidation du dernier forage, ou null s'il n'y en a pas eu.</summary>
        public string LastConsolidationReason { get; private set; }

        /// <summary>Repart d'un seul fragment : le contour, sans décalage.</summary>
        public void Reset(Polygon contour)
        {
            _fragments.Clear();
            _scars.Clear();
            _lastShifts.Clear();
            _fragments.Add(new Fragment(contour, new Vector2d(0, 0)));
        }

        /// <summary>Copie indépendante (fragments et cicatrices ; les polygones sont immuables et partagés).</summary>
        public FragmentSet Clone()
        {
            var copy = new FragmentSet();
            copy.CopyFrom(this);
            copy.Consolidations = Consolidations;
            return copy;
        }

        /// <summary>Redevient une copie de <paramref name="other"/>.</summary>
        public void CopyFrom(FragmentSet other)
        {
            _fragments.Clear();
            _scars.Clear();
            _lastShifts.Clear();
            _fragments.AddRange(other._fragments);
            _scars.AddRange(other._scars);
            _lastShifts.AddRange(other._lastShifts);
        }

        /// <summary>Remplace les fragments (sans cicatrice) : morceaux temporaires de l'animation.</summary>
        public void Assign(IEnumerable<Fragment> fragments)
        {
            _fragments.Clear();
            _scars.Clear();
            _lastShifts.Clear();
            _fragments.AddRange(fragments);
        }

        /// <summary>Applique un forage réussi. <paramref name="newContour"/> est le contour final (Merge).</summary>
        public void ApplyDrill(CutResult cut, MergeResult merge, Polygon newContour, double minArea, int maxCount)
        {
            EnsureScratch();
            double h = cut.Width * 0.5;
            _nextBuf.Clear();
            _shiftsBuf.Clear();
            List<Fragment> next = _nextBuf;
            List<Vector2d> shifts = _shiftsBuf;
            bool failed = false;
            foreach (Fragment f in _fragments)
            {
                cut.Frame.ToLocal(f.Shape, _local);
                if (Untouched(_local, h))
                {
                    // Entièrement d'un côté des deux droites : le fragment est gardé entier (triangulation comprise).
                    int[] tris = f.Triangles ?? Triangulate(f.Shape);
                    if (tris == null)
                    {
                        failed = true;
                        continue;
                    }
                    Vector2d c = (f.Shape[tris[0]] + f.Shape[tris[1]] + f.Shape[tris[2]]) * (1.0 / 3);
                    if (DrillOutcome.Locate(cut, merge, c, out Vector2d move) == PointFate.Destroyed) continue;
                    next.Add(new Fragment(Translate(f.Shape, move), f.UvOffset - move, tris));
                    shifts.Add(move);
                    continue;
                }
                _below.Clear();
                _notBelow.Clear();
                _parts.Clear();
                failed |= !_splitter.Split(_local, -h, true, _below);    // t < −w/2
                failed |= !_splitter.Split(_local, -h, false, _notBelow);
                foreach (Polygon q in _notBelow)
                {
                    failed |= !_splitter.Split(q, h, true, _parts);      // −w/2 ≤ t < +w/2
                    failed |= !_splitter.Split(q, h, false, _parts);     // t ≥ +w/2
                }
                _parts.AddRange(_below);
                foreach (Polygon raw in _parts)
                {
                    // Nettoyage (doublons aux points de coupe, colinéaires) : l'ear clipping l'exige.
                    PolygonUtils.Clean(raw, GeometryConstants.Epsilon, _moved);
                    if (_moved.Count < 3) continue;
                    var part = new Polygon(_moved);
                    if (Predicates.SignedArea(part) < minArea) continue;
                    int[] partTris = Triangulate(part);
                    if (partTris == null) continue;
                    Vector2d inside = (part[partTris[0]] + part[partTris[1]] + part[partTris[2]]) * (1.0 / 3);
                    if (DrillOutcome.Locate(cut, merge, cut.Frame.ToWorld(inside), out Vector2d shift) == PointFate.Destroyed) continue;
                    cut.Frame.ToWorld(part, _moved);
                    for (int i = 0; i < _moved.Count; i++) _moved[i] = _moved[i] + shift;
                    next.Add(new Fragment(new Polygon(_moved), f.UvOffset - shift, partTris));
                    shifts.Add(shift);
                }
            }

            MoveScars(cut, merge);
            if (merge.Rejoined && !merge.UsedFallback && cut.ArcA != null) AddSeam(cut);

            _fragments.Clear();
            _lastShifts.Clear();
            LastConsolidationReason = failed ? "découpe" : merge.UsedFallback ? "repli" : next.Count == 0 ? "vide"
                : next.Count > maxCount ? "limite" : null;
            if (LastConsolidationReason != null) Consolidate(newContour, next);
            else
            {
                _fragments.AddRange(next);
                _lastShifts.AddRange(shifts);
            }
        }

        /// <summary>
        /// Applique une repousse (CdC §4.1) : la matière existante n'a pas translaté, ses fragments et leur
        /// triangulation restent intacts ; chaque lobe ajouté (B \ P) devient un nouveau fragment, sauf dépassement
        /// de <paramref name="maxCount"/> où l'on consolide.
        /// </summary>
        public void ApplyGrowth(IReadOnlyList<Polygon> addedLobes, Polygon newContour, double minArea, int maxCount)
        {
            _lastShifts.Clear();
            if (_fragments.Count <= 1 && _scars.Count == 0)
            {
                Vector2d uv = _fragments.Count == 1 ? _fragments[0].UvOffset : Vector2d.Zero;
                _fragments.Clear();
                _fragments.Add(new Fragment(newContour, uv, Triangulate(newContour)));
                return;
            }
            if (addedLobes == null || _fragments.Count + addedLobes.Count > maxCount)
            {
                LastConsolidationReason = "repousse";
                var keep = new List<Fragment>(_fragments);
                _fragments.Clear();
                Consolidate(newContour, keep);
                return;
            }
            foreach (Polygon lobe in addedLobes)
            {
                if (Predicates.SignedArea(lobe) < minArea) continue;
                int[] tris = Triangulate(lobe);
                if (tris == null)
                {
                    LastConsolidationReason = "repousse";
                    var keep = new List<Fragment>(_fragments);
                    _fragments.Clear();
                    Consolidate(newContour, keep);
                    return;
                }
                _fragments.Add(new Fragment(lobe, NearestOffset(lobe[0]), tris));
            }
        }

        private Vector2d NearestOffset(Vector2d sample)
        {
            Vector2d bestOffset = Vector2d.Zero;
            double bestDistSq = double.MaxValue;
            foreach (Fragment f in _fragments)
            {
                Vector2d q = PolygonUtils.ClosestPointOnContour(f.Shape, sample, out _, out _);
                double dSq = (q - sample).LengthSquared;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestOffset = f.UvOffset;
                }
            }
            return bestOffset;
        }

        /// <summary>Un seul fragment : le contour, avec l'uvOffset du plus grand fragment (V1).</summary>
        private void Consolidate(Polygon contour, List<Fragment> candidates)
        {
            Vector2d offset = new Vector2d(0, 0);
            double best = -1;
            foreach (Fragment f in candidates)
            {
                double a = Predicates.SignedArea(f.Shape);
                if (a > best)
                {
                    best = a;
                    offset = f.UvOffset;
                }
            }
            _fragments.Add(new Fragment(contour, offset, Triangulate(contour)));
            Consolidations++;
        }

        private void MoveScars(CutResult cut, MergeResult merge)
        {
            for (int i = _scars.Count - 1; i >= 0; i--)
            {
                Scar s = _scars[i];
                if (DrillOutcome.Locate(cut, merge, (s.A + s.B) * 0.5, out Vector2d shift) == PointFate.Destroyed)
                    _scars.RemoveAt(i);
                else _scars[i] = new Scar(s.A + shift, s.B + shift);
            }
        }

        /// <summary>Cicatrice du rassemblement : [max(a0, b0), min(a1, b1)] sur t = 0 (repère de forage).</summary>
        private void AddSeam(CutResult cut)
        {
            double a0 = cut.ArcA[0].X, a1 = cut.ArcA[cut.ArcA.Count - 1].X;
            double b1 = cut.ArcB[0].X, b0 = cut.ArcB[cut.ArcB.Count - 1].X;
            double from = System.Math.Max(a0, b0), to = System.Math.Min(a1, b1);
            if (to - from <= GeometryConstants.Epsilon) return;
            _scars.Add(new Scar(cut.Frame.ToWorld(new Vector2d(from, 0)), cut.Frame.ToWorld(new Vector2d(to, 0))));
        }

        /// <summary>
        /// Le fragment (repère de forage) est-il strictement d'un seul côté de chacune des droites t = ±w/2, avec une
        /// marge ε ? Sinon il est découpé (un contact à moins de ε passe aussi par la découpe, qui sait le traiter).
        /// </summary>
        private static bool Untouched(List<Vector2d> local, double h)
        {
            double min = double.MaxValue, max = double.MinValue;
            foreach (Vector2d v in local)
            {
                if (v.Y < min) min = v.Y;
                if (v.Y > max) max = v.Y;
            }
            double eps = GeometryConstants.Epsilon;
            return max < -h - eps || (min > -h + eps && max < h - eps) || min > h + eps;
        }

        /// <summary>Triangulation (ear clipping), ou null si elle échoue.</summary>
        private int[] Triangulate(IReadOnlyList<Vector2d> p)
        {
            _triangulator ??= new EarClippingTriangulator();
            _tri ??= new List<int>(256);
            if (!_triangulator.Triangulate(p, _tri) || _tri.Count < 3) return null;
            return _tri.ToArray();
        }

        private static Polygon Translate(Polygon p, Vector2d d)
        {
            if (d.X == 0 && d.Y == 0) return p;
            var pts = new List<Vector2d>(p.Count);
            for (int i = 0; i < p.Count; i++) pts.Add(p[i] + d);
            return new Polygon(pts);
        }
    }
}
