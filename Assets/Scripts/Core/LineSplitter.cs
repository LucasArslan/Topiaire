using System;
using System.Collections.Generic;

namespace Topiaire.Core
{
    /// <summary>
    /// Découpe d'un polygone simple par une droite horizontale t = c, en plusieurs morceaux si besoin (CdC §5.4 :
    /// « l'intersection d'un fragment avec la région A ou B est réalisée avec le code de la section 1 »).
    /// Même méthode que GeneralCut : on suit le contour du côté gardé ; quand il sort, on longe la droite jusqu'à
    /// l'intersection appariée. Le long de la droite, l'intérieur est formé des intervalles [c0, c1], [c2, c3]…
    /// des intersections triées par s (test strict, même convention que <see cref="DrillFrame.Crossings"/>).
    /// <list type="bullet">
    /// <item>Côté t &lt; c gardé : le contour sort en montant ; on longe la droite vers −s (intérieur à gauche),
    /// donc de c(2k+1) à c(2k).</item>
    /// <item>Côté t ≥ c gardé : le contour sort en descendant ; on longe vers +s, de c(2k) à c(2k+1).</item>
    /// </list>
    /// Coût O(n + k log k). Les coordonnées sont celles du repère de forage (Y = t).
    /// </summary>
    public sealed class LineSplitter
    {
        private readonly List<Crossing> _crossings = new List<Crossing>(16);
        private readonly List<double> _u = new List<double>(16);
        private readonly List<bool> _visited = new List<bool>(16);
        private readonly List<Vector2d> _loop = new List<Vector2d>(128);
        private int[] _edgeIndex = new int[0];

        /// <summary>
        /// Ajoute à <paramref name="output"/> les morceaux de <paramref name="p"/> du côté t &lt; c
        /// (<paramref name="keepBelow"/>) ou t ≥ c. Renvoie false si le parcours est incohérent (rien n'est ajouté).
        /// </summary>
        public bool Split(IReadOnlyList<Vector2d> p, double c, bool keepBelow, List<Polygon> output)
        {
            int n = p.Count;
            if (n < 3) return true;
            DrillFrame.Crossings(p, c, _crossings);
            if (_crossings.Count == 0)
            {
                // Pas de traversée : tout le polygone est d'un seul côté (un sommet suffit à le dire).
                bool below = false;
                for (int i = 0; i < n; i++)
                {
                    if (p[i].Y != c) { below = p[i].Y < c; break; }
                }
                if (below == keepBelow) output.Add(new Polygon(p));
                return true;
            }
            if (_crossings.Count % 2 != 0) return false;

            if (_edgeIndex.Length < n) _edgeIndex = new int[Math.Max(n, 32)];
            for (int i = 0; i < n; i++) _edgeIndex[i] = -1;
            _u.Clear();
            _visited.Clear();
            for (int k = 0; k < _crossings.Count; k++)
            {
                int e = _crossings[k].Edge;
                _edgeIndex[e] = k;
                Vector2d a = p[e], b = p[(e + 1) % n];
                double dt = b.Y - a.Y;
                _u.Add(Math.Abs(dt) < GeometryConstants.Epsilon ? 0.5 : (c - a.Y) / dt);
                _visited.Add(false);
            }

            int before = output.Count;
            for (int start = 0; start < _crossings.Count; start++)
            {
                if (_visited[start] || !EntersKept(p, start, c, keepBelow)) continue;
                if (!TraceFrom(p, start, c, keepBelow, output))
                {
                    output.RemoveRange(before, output.Count - before);
                    return false;
                }
            }
            return true;
        }

        /// <summary>Le contour entre-t-il dans le côté gardé à l'intersection k ?</summary>
        private bool EntersKept(IReadOnlyList<Vector2d> p, int k, double c, bool keepBelow)
        {
            Vector2d end = p[(_crossings[k].Edge + 1) % p.Count];
            bool goesBelow = end.Y < c;
            return goesBelow == keepBelow;
        }

        private bool TraceFrom(IReadOnlyList<Vector2d> p, int start, double c, bool keepBelow, List<Polygon> output)
        {
            int n = p.Count;
            _loop.Clear();
            _visited[start] = true;
            _loop.Add(_crossings[start].Point);
            int edge = _crossings[start].Edge;
            double u0 = _u[start];
            bool atVertex = false;
            int guard = 2 * (n + _crossings.Count) + 4;
            while (true)
            {
                if (--guard < 0) return false;
                int k = _edgeIndex[edge];
                bool exits = k >= 0 && (atVertex ? _u[k] >= u0 : _u[k] > u0) && !EntersKept(p, k, c, keepBelow);
                if (exits)
                {
                    // Sortie du côté gardé : on longe la droite jusqu'à l'intersection appariée.
                    _loop.Add(_crossings[k].Point);
                    int partner = keepBelow ? (k % 2 == 1 ? k - 1 : -1) : (k % 2 == 0 ? k + 1 : -1);
                    if (partner < 0 || partner >= _crossings.Count) return false;
                    if (partner == start) break;
                    if (_visited[partner]) return false;
                    _visited[partner] = true;
                    _loop.Add(_crossings[partner].Point);
                    edge = _crossings[partner].Edge;
                    u0 = _u[partner];
                    atVertex = false;
                    continue;
                }
                edge = (edge + 1) % n;
                _loop.Add(p[edge]);
                u0 = 0;
                atVertex = true;
            }
            var piece = new Polygon(_loop);
            if (Predicates.SignedArea(piece) > 0) output.Add(piece);
            return true;
        }
    }

    /// <summary>Ce que devient un point de la planète après un forage (CdC §5.6, ancrage).</summary>
    public enum PointFate
    {
        /// <summary>Dans la galerie ou dans un morceau éjecté : l'objet est détruit.</summary>
        Destroyed,
        /// <summary>Dans un morceau conservé ; il reçoit la translation de ce morceau (éventuellement nulle).</summary>
        Kept,
    }

    /// <summary>Localisation d'un point après un forage réussi : morceau d'appartenance et translation reçue.</summary>
    public static class DrillOutcome
    {
        /// <summary>
        /// <paramref name="point"/> est dans le repère du contour et doit être à l'intérieur de la matière (pour un
        /// objet posé sur le bord, le décaler d'abord un peu vers l'intérieur). <paramref name="shift"/> reçoit la
        /// translation à appliquer : +w/2·t̂ (A rassemblé), −w/2·t̂ (B rassemblé) ou zéro (entaille, morceau resté seul).
        /// </summary>
        public static PointFate Locate(CutResult c, MergeResult m, Vector2d point, out Vector2d shift)
        {
            shift = new Vector2d(0, 0);
            if (c == null || m == null || !c.IsSuccess || !m.IsSuccess) return PointFate.Kept;
            Vector2d local = c.Frame.ToLocal(point);
            if (c.Kind == CutKind.Notch)
                return Predicates.PointInPolygon(local, c.Remaining) ? PointFate.Kept : PointFate.Destroyed;

            bool inA = Predicates.PointInPolygon(local, c.PieceA);
            bool inB = !inA && Predicates.PointInPolygon(local, c.PieceB);
            if (!inA && !inB) return PointFate.Destroyed;
            if (m.Rejoined)
            {
                shift = inA ? c.ShiftA : c.ShiftB;
                return PointFate.Kept;
            }
            // Morceaux déconnectés : seul le plus grand est resté, sans bouger.
            bool keptA = c.AreaA >= c.AreaB;
            return inA == keptA ? PointFate.Kept : PointFate.Destroyed;
        }
    }
}
