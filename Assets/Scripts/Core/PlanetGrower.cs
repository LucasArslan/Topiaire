using System;
using System.Collections.Generic;

namespace Topiaire.Core
{
    /// <summary>Résultat typé d'une repousse de bourgeon (<see cref="PlanetGrower.GrowBud"/>).</summary>
    public sealed class GrowResult
    {
        private static readonly IReadOnlyList<Polygon> EmptyLobes = new Polygon[0];

        public bool IsSuccess { get; private set; }
        public Polygon Polygon { get; private set; }
        public Polygon Bud { get; private set; }

        /// <summary>Parties du bourgeon situées hors de l'ancien contour (B \ P), pour compléter les fragments UV.</summary>
        public IReadOnlyList<Polygon> AddedLobes { get; private set; } = EmptyLobes;

        public bool UsedFallback { get; private set; }

        public static GrowResult Cancelled() => new GrowResult();

        public static GrowResult Success(Polygon polygon, Polygon bud, IReadOnlyList<Polygon> addedLobes, bool usedFallback) =>
            new GrowResult
            {
                IsSuccess = true,
                Polygon = polygon,
                Bud = bud,
                AddedLobes = addedLobes ?? EmptyLobes,
                UsedFallback = usedFallback,
            };
    }

    /// <summary>
    /// Repousse du feuillage par bourgeons (CdC §4.1) en C# pur dans <c>Topiaire.Core</c>, sans Clipper2.
    ///
    /// <para><b>Algorithme d'union maison (contour extérieur de P ∪ B et lobes B \ P).</b> Le bourgeon B est un
    /// polygone convexe régulier centré sur le point d'ancrage du contour de P. Après micro-décalage sous la grille
    /// (≤ 10⁻⁵ ≪ pas de grille 10⁻³) pour écarter tout sommet posé sur une arête, toutes les intersections entre P et B
    /// sont franches : dP × dB &gt; 0 signifie que P sort de B (et B entre dans P) ; dP × dB &lt; 0 signifie que B sort
    /// de P (et P entre dans B). Les cycles alternants (sortie sur B → entrée sur B → sortie sur P → …) donnent toutes
    /// les composantes du bord de P ∪ B : l'unique cycle d'aire signée positive maximale est le contour extérieur
    /// (toute poche fermée éventuelle a une aire signée négative et se trouve comblée, CdC §5.5 ligne 7). Les cycles
    /// marchant vers l'avant sur B et à rebours sur P donnent B \ P.</para>
    ///
    /// Le résultat est arrondi sur la grille (<see cref="PolygonUtils.Snap"/>), nettoyé (<see cref="PolygonUtils.Clean"/>)
    /// et validé (<see cref="PolygonUtils.Validate"/>). En cas d'échec d'un invariant, la repousse est annulée et
    /// l'ancien contour est conservé intact.
    /// </summary>
    public sealed class PlanetGrower
    {
        private const int DefaultSides = 8;

        private struct Crossing
        {
            public Vector2d Point;
            public int EdgeA, EdgeB;
            public double UA, UB;
            public int Sign; // +1 : A sort de B (B entre dans A) ; −1 : B sort de A (A entre dans B)
            public int OrderInA, OrderInB;
        }

        private readonly List<Crossing> _crossings = new List<Crossing>(16);
        private readonly List<int> _orderA = new List<int>(16);
        private readonly List<int> _orderB = new List<int>(16);
        private readonly List<Vector2d> _raw = new List<Vector2d>(256);
        private readonly List<Vector2d> _cleaned = new List<Vector2d>(256);

        /// <summary>Crée un bourgeon régulier anti-horaire centré en <paramref name="origin"/>, orienté selon <paramref name="outwardNormal"/>.</summary>
        public static Polygon CreateBud(Vector2d origin, Vector2d outwardNormal, double budSize, int sides = DefaultSides)
        {
            if (sides < 5) sides = DefaultSides;
            double len = outwardNormal.Length;
            Vector2d u = len > 1e-12 ? outwardNormal / len : new Vector2d(0, 1);
            Vector2d v = u.PerpendicularCcw;
            var pts = new List<Vector2d>(sides);
            for (int k = 0; k < sides; k++)
            {
                // Décalage d'un demi-secteur : aucune arête n'est alignée avec la normale ni la tangente.
                double angle = 2.0 * Math.PI * (k + 0.5) / sides;
                Vector2d p = origin + (u * Math.Cos(angle) + v * Math.Sin(angle)) * budSize;
                pts.Add(PolygonUtils.Snap(p));
            }
            return new Polygon(pts);
        }

        /// <summary>
        /// Fait pousser un bourgeon de rayon <paramref name="budSize"/> en <paramref name="origin"/> sur <paramref name="contour"/>.
        /// Renvoie <see cref="GrowResult.Cancelled"/> si le bourgeon ne touche pas la planète ou si le contour résultant
        /// échoue à la validation.
        /// </summary>
        public GrowResult GrowBud(Polygon contour, Vector2d origin, Vector2d outwardNormal, double budSize,
                                  IPolygonBooleanOps fallback = null)
        {
            if (contour == null || contour.Count < 3 || budSize <= 2 * GeometryConstants.Epsilon)
                return GrowResult.Cancelled();

            double areaBefore = Predicates.SignedArea(contour);
            // Essai nominal, puis léger élargissement (+6 %) si l'arrondi sur la grille créait un effleurement rasant.
            double[] scales = { 1.0, 1.06 };
            for (int attempt = 0; attempt < scales.Length; attempt++)
            {
                Polygon bud = CreateBud(origin, outwardNormal, budSize * scales[attempt]);
                if (TryUnionPure(contour, bud, areaBefore, out Polygon merged, out List<Polygon> lobes))
                    return GrowResult.Success(merged, bud, lobes, false);
            }

            if (fallback != null)
            {
                Polygon bud = CreateBud(origin, outwardNormal, budSize);
                if (TryUnionFallback(contour, bud, areaBefore, fallback, out Polygon merged, out List<Polygon> lobes))
                    return GrowResult.Success(merged, bud, lobes, true);
            }

            return GrowResult.Cancelled();
        }

        private bool TryUnionPure(Polygon subject, Polygon bud, double areaBefore,
                                  out Polygon merged, out List<Polygon> lobes)
        {
            merged = null;
            lobes = null;

            // Micro-décalages (< 2e-5 ≪ grille 1e-3) pour garantir des intersections strictement transversales.
            var shiftedBud = new List<Vector2d>(bud.Count);
            for (int k = 0; k < 8; k++)
            {
                Vector2d delta = k == 0
                    ? new Vector2d(1.37e-6, 2.11e-6)
                    : new Vector2d((k * 1.73e-6) * ((k & 1) == 0 ? 1 : -1), (k * 2.39e-6) * ((k & 2) == 0 ? 1 : -1));
                shiftedBud.Clear();
                for (int i = 0; i < bud.Count; i++) shiftedBud.Add(bud[i] + delta);

                if (HasNearDegeneracy(subject, shiftedBud)) continue;
                if (!TraceUnionAndLobes(subject, shiftedBud, out List<Vector2d> outerRaw, out List<List<Vector2d>> rawLobes))
                    continue;

                Polygon candidate = SnapAndClean(outerRaw);
                if (candidate == null || !PolygonUtils.Validate(candidate).IsValid) continue;
                if (Predicates.SignedArea(candidate) < areaBefore - 1e-3) continue;

                lobes = new List<Polygon>(rawLobes.Count);
                foreach (List<Vector2d> rawLobe in rawLobes)
                {
                    Polygon lobePoly = SnapAndClean(rawLobe);
                    if (lobePoly != null && lobePoly.Count >= 3 && Predicates.SignedArea(lobePoly) > 1e-5)
                        lobes.Add(lobePoly);
                }
                merged = candidate;
                return true;
            }
            return false;
        }

        private static bool HasNearDegeneracy(IReadOnlyList<Vector2d> a, IReadOnlyList<Vector2d> b)
        {
            const double minDistSq = 1e-14; // distance sommet-arête > 1e-7
            for (int i = 0; i < a.Count; i++)
            {
                Vector2d a0 = a[i], a1 = a[(i + 1) % a.Count];
                for (int j = 0; j < b.Count; j++)
                    if (DistPointSegmentSq(b[j], a0, a1) < minDistSq) return true;
            }
            for (int j = 0; j < b.Count; j++)
            {
                Vector2d b0 = b[j], b1 = b[(j + 1) % b.Count];
                for (int i = 0; i < a.Count; i++)
                    if (DistPointSegmentSq(a[i], b0, b1) < minDistSq) return true;
            }
            return false;
        }

        private static double DistPointSegmentSq(Vector2d p, Vector2d s0, Vector2d s1)
        {
            Vector2d d = s1 - s0;
            double lenSq = d.LengthSquared;
            if (lenSq <= 1e-24) return (p - s0).LengthSquared;
            double t = (p - s0).Dot(d) / lenSq;
            t = t < 0 ? 0 : t > 1 ? 1 : t;
            return (p - (s0 + d * t)).LengthSquared;
        }

        private bool TraceUnionAndLobes(IReadOnlyList<Vector2d> a, IReadOnlyList<Vector2d> b,
                                        out List<Vector2d> outerLoop, out List<List<Vector2d>> lobeLoops)
        {
            outerLoop = null;
            lobeLoops = new List<List<Vector2d>>(2);
            _crossings.Clear();

            int nA = a.Count, nB = b.Count;
            for (int i = 0; i < nA; i++)
            {
                Vector2d a0 = a[i], dA = a[(i + 1) % nA] - a0;
                double minAx = Math.Min(a0.X, a0.X + dA.X), maxAx = Math.Max(a0.X, a0.X + dA.X);
                double minAy = Math.Min(a0.Y, a0.Y + dA.Y), maxAy = Math.Max(a0.Y, a0.Y + dA.Y);
                for (int j = 0; j < nB; j++)
                {
                    Vector2d b0 = b[j], dB = b[(j + 1) % nB] - b0;
                    if (Math.Max(b0.X, b0.X + dB.X) < minAx || Math.Min(b0.X, b0.X + dB.X) > maxAx ||
                        Math.Max(b0.Y, b0.Y + dB.Y) < minAy || Math.Min(b0.Y, b0.Y + dB.Y) > maxAy)
                        continue;

                    double den = dA.Cross(dB);
                    if (Math.Abs(den) < 1e-14) continue;
                    Vector2d rel = b0 - a0;
                    double u = rel.Cross(dB) / den;
                    double v = rel.Cross(dA) / den;
                    if (u > 0 && u < 1 && v > 0 && v < 1)
                    {
                        _crossings.Add(new Crossing
                        {
                            Point = a0 + dA * u,
                            EdgeA = i, EdgeB = j,
                            UA = u, UB = v,
                            Sign = den > 0 ? 1 : -1,
                        });
                    }
                }
            }

            int k = _crossings.Count;
            if (k == 0)
            {
                if (Predicates.PointInPolygon(a[0], b))
                {
                    outerLoop = new List<Vector2d>(b);
                    lobeLoops.Add(new List<Vector2d>(b));
                    return true;
                }
                if (Predicates.PointInPolygon(b[0], a))
                {
                    outerLoop = new List<Vector2d>(a);
                    return true;
                }
                return false; // disjoints
            }
            if ((k & 1) != 0) return false;

            _orderA.Clear();
            _orderB.Clear();
            for (int i = 0; i < k; i++) { _orderA.Add(i); _orderB.Add(i); }
            _orderA.Sort((x, y) =>
            {
                int cmp = _crossings[x].EdgeA.CompareTo(_crossings[y].EdgeA);
                return cmp != 0 ? cmp : _crossings[x].UA.CompareTo(_crossings[y].UA);
            });
            _orderB.Sort((x, y) =>
            {
                int cmp = _crossings[x].EdgeB.CompareTo(_crossings[y].EdgeB);
                return cmp != 0 ? cmp : _crossings[x].UB.CompareTo(_crossings[y].UB);
            });

            for (int pos = 0; pos < k; pos++)
            {
                int ca = _orderA[pos];
                Crossing tmpA = _crossings[ca];
                tmpA.OrderInA = pos;
                _crossings[ca] = tmpA;

                int cb = _orderB[pos];
                Crossing tmpB = _crossings[cb];
                tmpB.OrderInB = pos;
                _crossings[cb] = tmpB;
            }

            // Vérification d'alternance stricte le long de A et de B.
            for (int pos = 0; pos < k; pos++)
            {
                if (_crossings[_orderA[pos]].Sign == _crossings[_orderA[(pos + 1) % k]].Sign) return false;
                if (_crossings[_orderB[pos]].Sign == _crossings[_orderB[(pos + 1) % k]].Sign) return false;
            }

            // 1. Cycles du bord de A ∪ B : depuis chaque sortie de B hors de A (Sign == −1), avancer sur B puis sur A.
            var visitedUnion = new bool[k];
            double bestArea = double.NegativeInfinity;
            int positiveCycles = 0;
            for (int start = 0; start < k; start++)
            {
                if (visitedUnion[start] || _crossings[start].Sign != -1) continue;
                var loop = new List<Vector2d>(nA + nB);
                int cur = start;
                int guard = 0;
                do
                {
                    if (++guard > k + 2 || _crossings[cur].Sign != -1) return false;
                    visitedUnion[cur] = true;

                    int posB = _crossings[cur].OrderInB;
                    int nextPosB = (posB + 1) % k;
                    int enterA = _orderB[nextPosB];
                    if (_crossings[enterA].Sign != 1) return false;
                    AppendForwardArc(b, posB, nextPosB, k, _crossings[cur].EdgeB, _crossings[enterA].EdgeB, _crossings[cur].Point, loop);

                    int posA = _crossings[enterA].OrderInA;
                    int nextPosA = (posA + 1) % k;
                    int exitA = _orderA[nextPosA];
                    AppendForwardArc(a, posA, nextPosA, k, _crossings[enterA].EdgeA, _crossings[exitA].EdgeA, _crossings[enterA].Point, loop);

                    cur = exitA;
                } while (cur != start);

                double area = Predicates.SignedArea(loop);
                if (area > 0)
                {
                    positiveCycles++;
                    if (area > bestArea)
                    {
                        bestArea = area;
                        outerLoop = loop;
                    }
                }
            }
            // Une union connexe a exactement 1 contour extérieur (les éventuelles poches ont area < 0).
            if (outerLoop == null || positiveCycles != 1) return false;

            // 2. Lobes ajoutés B \ A : avancer sur B hors de A, puis reculer sur A à l'intérieur de B.
            var visitedLobe = new bool[k];
            for (int start = 0; start < k; start++)
            {
                if (visitedLobe[start] || _crossings[start].Sign != -1) continue;
                var lobe = new List<Vector2d>(nB + 8);
                int cur = start;
                int guard = 0;
                do
                {
                    if (++guard > k + 2) break;
                    visitedLobe[cur] = true;

                    int posB = _crossings[cur].OrderInB;
                    int nextPosB = (posB + 1) % k;
                    int enterA = _orderB[nextPosB];
                    AppendForwardArc(b, posB, nextPosB, k, _crossings[cur].EdgeB, _crossings[enterA].EdgeB, _crossings[cur].Point, lobe);

                    int posA = _crossings[enterA].OrderInA;
                    int prevPosA = (posA - 1 + k) % k;
                    int prevExit = _orderA[prevPosA];
                    AppendBackwardArc(a, posA, _crossings[enterA].EdgeA, _crossings[prevExit].EdgeA, _crossings[enterA].Point, lobe);

                    cur = prevExit;
                } while (cur != start);

                if (lobe.Count >= 3 && Predicates.SignedArea(lobe) > 0) lobeLoops.Add(lobe);
            }
            return true;
        }

        private static void AppendForwardArc(IReadOnlyList<Vector2d> poly, int pos, int nextPos, int totalCrossings,
                                             int edgeFrom, int edgeTo, Vector2d startPoint, List<Vector2d> dst)
        {
            dst.Add(startPoint);
            if (pos + 1 < totalCrossings && edgeFrom == edgeTo) return;
            int n = poly.Count;
            int v = (edgeFrom + 1) % n;
            while (true)
            {
                dst.Add(poly[v]);
                if (v == edgeTo) break;
                v = (v + 1) % n;
            }
        }

        private static void AppendBackwardArc(IReadOnlyList<Vector2d> poly, int pos, int edgeFrom, int edgeTo,
                                              Vector2d startPoint, List<Vector2d> dst)
        {
            dst.Add(startPoint);
            if (pos > 0 && edgeFrom == edgeTo) return;
            int n = poly.Count;
            int stopAfter = (edgeTo + 1) % n;
            int v = edgeFrom;
            while (true)
            {
                dst.Add(poly[v]);
                if (v == stopAfter) break;
                v = (v - 1 + n) % n;
            }
        }

        private Polygon SnapAndClean(IReadOnlyList<Vector2d> pts)
        {
            _raw.Clear();
            for (int i = 0; i < pts.Count; i++) _raw.Add(PolygonUtils.Snap(pts[i]));
            PolygonUtils.Clean(_raw, GeometryConstants.Epsilon, _cleaned);
            return _cleaned.Count >= 3 ? new Polygon(_cleaned) : null;
        }

        private bool TryUnionFallback(Polygon subject, Polygon bud, double areaBefore, IPolygonBooleanOps fallback,
                                      out Polygon merged, out List<Polygon> lobes)
        {
            merged = null;
            lobes = null;
            List<List<Vector2d>> u = fallback.Union(subject, bud);
            if (u == null || u.Count == 0) return false;
            List<Vector2d> best = null;
            double bestArea = 0;
            foreach (List<Vector2d> loop in u)
            {
                double a = Predicates.SignedArea(loop);
                if (a > bestArea) { bestArea = a; best = loop; }
            }
            if (best == null) return false;
            Polygon candidate = SnapAndClean(best);
            if (candidate == null || !PolygonUtils.Validate(candidate).IsValid) return false;
            if (Predicates.SignedArea(candidate) < areaBefore - 1e-3) return false;

            lobes = new List<Polygon>();
            List<List<Vector2d>> diff = fallback.Difference(bud, subject);
            if (diff != null)
            {
                foreach (List<Vector2d> l in diff)
                {
                    if (Predicates.SignedArea(l) <= 0) continue;
                    Polygon lp = SnapAndClean(l);
                    if (lp != null && lp.Count >= 3) lobes.Add(lp);
                }
            }
            merged = candidate;
            return true;
        }
    }
}
