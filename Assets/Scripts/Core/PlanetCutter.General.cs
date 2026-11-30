using System;
using System.Collections.Generic;

namespace Topiaire.Core
{
    /// <summary>
    /// GeneralCut : cas complexes du CdC §5.5 (plus de 2 intersections, droite rasante, 3 morceaux ou plus),
    /// solution maison (CdC §1.3, étape 2). Tout se passe dans le repère de forage.
    ///
    /// <para><b>Galerie M*.</b> La matière détruite est la composante connexe de P ∩ {|t| ≤ w/2} qui contient l'axe
    /// du forage [E, X]. On la parcourt en suivant le contour depuis E : tant que le contour reste dans la bande, on
    /// le suit ; quand il sort par t = −w/2 (vers le bas), on longe cette droite vers +s jusqu'à l'intersection
    /// suivante, où le contour rentre dans la bande ; quand il sort par t = +w/2 (vers le haut), on longe cette droite
    /// vers −s. Le long d'une droite, l'intérieur de P est formé des intervalles [c0, c1], [c2, c3]… des intersections
    /// triées par s : on saute donc de c(2k) à c(2k+1) sur t = −w/2 et de c(2k+1) à c(2k) sur t = +w/2.
    /// Chaque saut est une <i>corde</i> de M*.</para>
    ///
    /// <para><b>Morceaux restants.</b> P \ M* se parcourt sur le contour de P, hors de M*, en reprenant chaque corde
    /// à l'envers : quand le contour entre dans M* (extrémité d'arrivée d'une corde), on saute au point de départ de
    /// cette corde. Chaque boucle obtenue est un morceau. Ses cordes disent de quel côté il est : seulement sur
    /// t = −w/2 (côté A), seulement sur t = +w/2 (côté B), ou les deux (la galerie n'a pas séparé la planète :
    /// entaille).</para>
    ///
    /// <para><b>Limité à la longueur du forage</b> (CdC §5.5) : si M* déborde de s ∈ [−w, sExit + w] (la bande
    /// continue dans la matière au-delà de la galerie), la solution maison s'arrête : repli booléen s'il est fourni,
    /// sinon refus.</para>
    ///
    /// Coût O(n + k log k), k = nombre d'intersections.
    /// </summary>
    public sealed partial class PlanetCutter
    {
        private const int Left = -1, Right = 1;

        // Par arête : indice de son intersection sur chaque droite (−1 si aucune). Par intersection : paramètre u
        // sur l'arête, rôle dans M* (départ / arrivée de corde) et corde associée.
        private int[] _edgeLeft = new int[0], _edgeRight = new int[0];
        private readonly List<double> _uLeft = new List<double>(), _uRight = new List<double>();
        private readonly List<int> _chordLeft = new List<int>(), _chordRight = new List<int>();   // arrivée → départ
        private readonly List<bool> _leaveLeft = new List<bool>(), _leaveRight = new List<bool>(); // départ de corde
        private readonly List<bool> _visitLeft = new List<bool>(), _visitRight = new List<bool>();
        private readonly List<Vector2d> _gallery = new List<Vector2d>(256);
        private readonly List<Vector2d> _loop = new List<Vector2d>(256);

        private struct Piece
        {
            public Polygon Shape;
            public double Area;
            public int LeftChords, RightChords;
            public bool IsA => LeftChords > 0 && RightChords == 0;
            public bool IsB => RightChords > 0 && LeftChords == 0;
            public bool IsBoth => LeftChords > 0 && RightChords > 0;
        }

        private CutResult GeneralCut(DrillFrame frame, Vector2d entry, double w, double sExit, DrillSettings settings)
        {
            double areaBefore = Predicates.SignedArea(_local);
            var pieces = new List<Piece>(4);
            bool traced = TraceGeneral(w, sExit, pieces, out DrillRefusal tracedRefusal);
            if (!traced)
            {
                if (tracedRefusal == DrillRefusal.NothingLeft) return CutResult.Refused(DrillRefusal.NothingLeft, frame, w, sExit);
                if (settings.Fallback == null) return CutResult.Refused(DrillRefusal.ComplexCase, frame, w, sExit);
                if (!FallbackPieces(settings.Fallback, w, sExit, pieces))
                    return CutResult.Refused(DrillRefusal.ComplexCase, frame, w, sExit);
            }

            CutResult result = Classify(frame, w, sExit, settings, areaBefore, pieces);
            if (result.IsSuccess)
            {
                result.FromGeneralCut = true;
                result.UsedFallback = !traced;
            }
            return result;
        }

        /// <summary>
        /// Choix des morceaux (CdC §5.5) : le plus grand morceau est toujours gardé. S'il touche les deux droites,
        /// la galerie est une entaille. Sinon on garde le plus grand de chaque côté (« les 2 plus grands de part et
        /// d'autre ») ; s'il n'y a qu'un éclat de l'autre côté, on garde le seul gros morceau (forage rasant).
        /// Tout le reste est éjecté. Refus si le noyau est dans un morceau éjecté.
        /// </summary>
        private static CutResult Classify(DrillFrame frame, double w, double sExit, DrillSettings settings,
                                          double areaBefore, List<Piece> pieces)
        {
            if (pieces.Count == 0) return CutResult.Refused(DrillRefusal.NothingLeft, frame, w, sExit);
            pieces.Sort((x, y) => y.Area.CompareTo(x.Area));
            Piece largest = pieces[0];

            int keepA = -1, keepB = -1;
            if (!largest.IsBoth)
            {
                for (int i = 0; i < pieces.Count; i++)
                {
                    if (pieces[i].Area < settings.SplinterArea) break;
                    if (keepA < 0 && pieces[i].IsA) keepA = i;
                    if (keepB < 0 && pieces[i].IsB) keepB = i;
                }
            }
            bool split = keepA >= 0 && keepB >= 0;

            var debris = new List<Polygon>();
            for (int i = 0; i < pieces.Count; i++)
            {
                bool kept = split ? (i == keepA || i == keepB) : i == 0;
                if (kept) continue;
                if (Ejects(frame, settings, pieces[i].Shape)) return CutResult.Refused(DrillRefusal.CoreEjected, frame, w, sExit);
                debris.Add(pieces[i].Shape);
            }

            if (!split)
                return CutResult.Notch(frame, w, sExit, largest.Shape, areaBefore, largest.Area).With(settings, debris);

            Piece a = pieces[keepA], b = pieces[keepB];
            // Rassemblement maison possible si chaque morceau touche la galerie par une seule corde : le morceau est
            // alors exactement « arc + corde », comme dans le cas simple. Un morceau peut dépasser de son côté ailleurs
            // (autres dents d'un peigne) : si cela crée un croisement après translation, Validate le détecte et
            // PlanetMerger passe à ResolveOverlap.
            bool simpleMerge = a.LeftChords == 1 && b.RightChords == 1;
            if (simpleMerge)
                return CutResult.Success(frame, w, sExit, a.Shape, b.Shape, areaBefore, a.Area, b.Area).With(settings, debris);
            return CutResult.SplitNeedingUnion(frame, w, sExit, a.Shape, b.Shape, areaBefore, a.Area, b.Area).With(settings, debris);
        }

        // ---------- Parcours maison ----------

        /// <summary>Diagnostic : pourquoi la dernière coupe complexe n'a pas pu être traitée par le code maison.</summary>
        public string LastComplexReason { get; private set; }

        private bool Fail(string reason)
        {
            LastComplexReason = reason;
            return false;
        }

        /// <summary>Trace M* puis P \ M*. Faux si la solution maison ne s'applique pas (ou NothingLeft).</summary>
        private bool TraceGeneral(double w, double sExit, List<Piece> pieces, out DrillRefusal refusal)
        {
            refusal = DrillRefusal.ComplexCase;
            LastComplexReason = null;
            int n = _local.Count;
            double cL = -w / 2, cR = w / 2;
            Index(cL, _left, _uLeft, ref _edgeLeft, _chordLeft, _leaveLeft, _visitLeft);
            Index(cR, _right, _uRight, ref _edgeRight, _chordRight, _leaveRight, _visitRight);

            // Point d'entrée E = origine du repère, sur le contour.
            Vector2d e0 = PolygonUtils.ClosestPointOnContour(_local, new Vector2d(0, 0), out int eStart, out double uStart);
            if (e0.LengthSquared > GeometryConstants.Epsilon * GeometryConstants.Epsilon) return Fail("entrée hors du contour");
            if (uStart >= 1) { eStart = (eStart + 1) % n; uStart = 0; }

            // 1. Galerie M*.
            _gallery.Clear();
            _gallery.Add(e0);
            double minS = 0, maxS = 0;
            int chords = 0;
            int i = eStart, from = 0, steps = 0;
            double u0 = uStart;
            bool atVertex = uStart <= 0;
            int guard = 4 * (n + _left.Count + _right.Count) + 8;
            while (true)
            {
                if (--guard < 0) return Fail("galerie : parcours trop long");
                bool found = NextEvent(i, u0, from, atVertex, onlyEnter: false, out int line, out int k, out double uEvt);
                if (i == eStart && steps > 0 && u0 <= uStart && (!found || uEvt > uStart)) break;

                if (found)
                {
                    // Sortie de la bande : vers le bas sur t = −w/2, vers le haut sur t = +w/2.
                    Vector2d end = _local[(i + 1) % n];
                    bool down = end.Y < cL, up = !(end.Y < cR);
                    if (line == Left ? !down : !up) return Fail("galerie : sens de sortie incohérent");
                    int partner = line == Left ? k + 1 : k - 1;
                    List<Crossing> list = line == Left ? _left : _right;
                    if (line == Left ? (k % 2 != 0 || partner >= list.Count) : (k % 2 != 1)) return Fail("galerie : parité des intersections");
                    List<bool> leave = line == Left ? _leaveLeft : _leaveRight;
                    List<int> chordOf = line == Left ? _chordLeft : _chordRight;
                    if (leave[k] || chordOf[partner] >= 0) return Fail("galerie : corde réutilisée");
                    leave[k] = true;
                    chordOf[partner] = k;
                    chords++;

                    Crossing c0 = list[k], c1 = list[partner];
                    _gallery.Add(c0.Point);
                    _gallery.Add(c1.Point);
                    minS = Math.Min(minS, Math.Min(c0.S, c1.S));
                    maxS = Math.Max(maxS, Math.Max(c0.S, c1.S));
                    i = c1.Edge;
                    u0 = (line == Left ? _uLeft : _uRight)[partner];
                    from = line;
                    atVertex = false;
                    steps++;
                    continue;
                }

                i = (i + 1) % n;
                Vector2d v = _local[i];
                _gallery.Add(v);
                minS = Math.Min(minS, v.X);
                maxS = Math.Max(maxS, v.X);
                u0 = 0;
                from = 0;
                atVertex = true;
                steps++;
            }

            if (chords == 0)
            {
                refusal = DrillRefusal.NothingLeft;
                return false;
            }
            if (minS < -w || maxS > sExit + w) return Fail("la bande continue au-delà de la galerie");

            // 2. Morceaux restants : P \ M*.
            for (int side = 0; side < 2; side++)
            {
                List<bool> leave = side == 0 ? _leaveLeft : _leaveRight;
                List<bool> visit = side == 0 ? _visitLeft : _visitRight;
                for (int k = 0; k < leave.Count; k++)
                {
                    if (!leave[k] || visit[k]) continue;
                    if (!TracePiece(side == 0 ? Left : Right, k, out Piece piece)) return false; // raison donnée par TracePiece
                    if (piece.Area > 0) pieces.Add(piece);
                }
            }
            return true;
        }

        /// <summary>Parcourt un morceau de P \ M* à partir du point de départ d'une corde de M*.</summary>
        private bool TracePiece(int startLine, int startK, out Piece piece)
        {
            piece = default;
            int n = _local.Count;
            _loop.Clear();
            Crossing start = (startLine == Left ? _left : _right)[startK];
            (startLine == Left ? _visitLeft : _visitRight)[startK] = true;
            _loop.Add(start.Point);

            int i = start.Edge, from = startLine;
            double u0 = (startLine == Left ? _uLeft : _uRight)[startK];
            bool atVertex = false;
            int guard = 4 * (n + _left.Count + _right.Count) + 8;
            while (true)
            {
                if (--guard < 0) return Fail("morceau : parcours trop long");
                if (NextEvent(i, u0, from, atVertex, onlyEnter: true, out int line, out int k, out _))
                {
                    List<Crossing> list = line == Left ? _left : _right;
                    _loop.Add(list[k].Point);
                    if (line == Left) piece.LeftChords++; else piece.RightChords++;

                    int back = (line == Left ? _chordLeft : _chordRight)[k];
                    if (line == startLine && back == startK) break;
                    List<bool> visit = line == Left ? _visitLeft : _visitRight;
                    if (visit[back]) return Fail("morceau : corde déjà visitée");
                    visit[back] = true;
                    Crossing c = list[back];
                    _loop.Add(c.Point);
                    i = c.Edge;
                    u0 = (line == Left ? _uLeft : _uRight)[back];
                    from = line;
                    atVertex = false;
                    continue;
                }
                i = (i + 1) % n;
                _loop.Add(_local[i]);
                u0 = 0;
                from = 0;
                atVertex = true;
            }

            piece.Shape = new Polygon(_loop);
            piece.Area = Predicates.SignedArea(piece.Shape);
            return true;
        }

        /// <summary>
        /// Prochaine intersection sur l'arête <paramref name="i"/> après le paramètre <paramref name="u0"/>
        /// (inclus si l'on part d'un sommet). La droite d'où l'on vient est exclue (une arête coupe une droite au plus
        /// une fois). <paramref name="onlyEnter"/> : seulement les arrivées de cordes de M*.
        /// </summary>
        private bool NextEvent(int i, double u0, int from, bool atVertex, bool onlyEnter,
                               out int line, out int k, out double u)
        {
            line = 0;
            k = -1;
            u = double.PositiveInfinity;
            for (int side = 0; side < 2; side++)
            {
                int l = side == 0 ? Left : Right;
                if (l == from) continue;
                int idx = (l == Left ? _edgeLeft : _edgeRight)[i];
                if (idx < 0) continue;
                if (onlyEnter && (l == Left ? _chordLeft : _chordRight)[idx] < 0) continue;
                double uu = (l == Left ? _uLeft : _uRight)[idx];
                bool after = atVertex ? uu >= u0 : uu > u0;
                if (after && uu < u)
                {
                    u = uu;
                    line = l;
                    k = idx;
                }
            }
            return k >= 0;
        }

        /// <summary>Prépare les index d'une droite t = c : arête → intersection, paramètre u, rôles.</summary>
        private void Index(double c, List<Crossing> list, List<double> uList, ref int[] edgeIndex,
                           List<int> chordOf, List<bool> leave, List<bool> visit)
        {
            int n = _local.Count;
            if (edgeIndex.Length < n) edgeIndex = new int[Math.Max(n, 64)];
            for (int i = 0; i < n; i++) edgeIndex[i] = -1;
            uList.Clear();
            chordOf.Clear();
            leave.Clear();
            visit.Clear();
            for (int k = 0; k < list.Count; k++)
            {
                int e = list[k].Edge;
                edgeIndex[e] = k;
                Vector2d p = _local[e], r = _local[(e + 1) % n];
                double dt = r.Y - p.Y;
                // Même convention que DrillFrame.CrossingS : arête presque parallèle → milieu.
                uList.Add(Math.Abs(dt) < GeometryConstants.Epsilon ? 0.5 : (c - p.Y) / dt);
                chordOf.Add(-1);
                leave.Add(false);
                visit.Add(false);
            }
        }

        // ---------- Repli booléen (CdC §1.3, étape 3) ----------

        /// <summary>
        /// Repli : P − rectangle de galerie [−w/2, sExit + w/2] × [−w/2, +w/2] par l'opération booléenne fournie.
        /// Les morceaux n'ont pas d'information de corde : leur côté est donné par le signe de t de leur centre ;
        /// un morceau à cheval sur l'axe est traité comme touchant les deux côtés.
        /// </summary>
        private bool FallbackPieces(IPolygonBooleanOps ops, double w, double sExit, List<Piece> pieces)
        {
            pieces.Clear();
            double h = w / 2;
            var rect = new[] { new Vector2d(-h, -h), new Vector2d(sExit + h, -h), new Vector2d(sExit + h, h), new Vector2d(-h, h) };
            List<List<Vector2d>> diff = ops.Difference(_local, rect);
            if (diff == null) return false;
            foreach (List<Vector2d> path in diff)
            {
                double area = Predicates.SignedArea(path);
                if (!(area > 0)) continue; // trou : impossible ici (la galerie touche le bord), ignoré
                // Côté : le morceau touche-t-il le bord bas (t = −w/2) ou haut (t = +w/2) de la galerie ?
                // Tolérance 1e-5 : l'opération booléenne arrondit à 1e-6.
                bool touchesLeft = false, touchesRight = false;
                foreach (Vector2d v in path)
                {
                    if (v.X < -h - 1e-5 || v.X > sExit + h + 1e-5) continue;
                    if (Math.Abs(v.Y + h) < 1e-5) touchesLeft = true;
                    if (Math.Abs(v.Y - h) < 1e-5) touchesRight = true;
                }
                // 2 cordes : jamais le rassemblement maison, toujours l'union.
                var piece = new Piece { Shape = new Polygon(path), Area = area,
                                        LeftChords = touchesLeft ? 2 : 0, RightChords = touchesRight ? 2 : 0 };
                if (!touchesLeft && !touchesRight) piece.LeftChords = piece.RightChords = 0; // ni l'un ni l'autre : débris
                pieces.Add(piece);
            }
            return pieces.Count > 0;
        }
    }
}
