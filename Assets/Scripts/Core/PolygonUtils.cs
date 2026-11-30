using System;
using System.Collections.Generic;

namespace Topiaire.Core
{
    /// <summary>Raison d'invalidité d'un contour (CdC §5.1).</summary>
    public enum PolygonError
    {
        None,
        TooFewVertices,
        EdgeTooShort,
        CollinearVertex,
        SelfIntersection,
        NotCounterClockwise,
    }

    /// <summary>Résultat typé de <see cref="PolygonUtils.Validate"/> : statut, raison et indice fautif.</summary>
    public readonly struct ValidationResult
    {
        public readonly PolygonError Error;

        /// <summary>Sommet ou arête (i → i+1) en cause ; −1 si sans objet.</summary>
        public readonly int Index;

        /// <summary>Pour <see cref="PolygonError.SelfIntersection"/> : la seconde arête en cause.</summary>
        public readonly int OtherIndex;

        public ValidationResult(PolygonError error, int index = -1, int otherIndex = -1)
        {
            Error = error;
            Index = index;
            OtherIndex = otherIndex;
        }

        public bool IsValid => Error == PolygonError.None;

        public static ValidationResult Valid => new ValidationResult(PolygonError.None);

        public override string ToString() =>
            Error == PolygonError.SelfIntersection ? Error + " (arêtes " + Index + " et " + OtherIndex + ")"
            : Index >= 0 ? Error + " (indice " + Index + ")"
            : Error.ToString();
    }

    /// <summary>Opérations sur les contours : arrondi, validation des invariants (CdC §1.1, §5.1).</summary>
    public static class PolygonUtils
    {
        /// <summary>
        /// Arrondi d'un sommet sur la grille de 0,001 : x' = round(x · 1000) / 1000 (milieu arrondi loin de 0).
        /// Seule fonction d'arrondi du projet (CdC §1.4) ; appliquée en sortie de chaque opération.
        /// </summary>
        public static Vector2d Snap(Vector2d v) => new Vector2d(SnapScalar(v.X), SnapScalar(v.Y));

        private static double SnapScalar(double x) =>
            Math.Round(x * GeometryConstants.InverseSnapGrid, MidpointRounding.AwayFromZero) / GeometryConstants.InverseSnapGrid;

        /// <summary>
        /// Vérifie les invariants du CdC §5.1, dans cet ordre :
        /// au moins 3 sommets ; aucune arête plus courte que ε ; aucun sommet colinéaire avec ses voisins
        /// (ni pic aller-retour) ; aucun croisement ni contact entre arêtes non adjacentes ; aire signée positive.
        /// Coût O(n log n + k), k = nombre de paires d'arêtes dont les intervalles en x se recouvrent.
        /// </summary>
        public static ValidationResult Validate(IReadOnlyList<Vector2d> p)
        {
            int n = p.Count;
            if (n < 3) return new ValidationResult(PolygonError.TooFewVertices);

            for (int i = 0; i < n; i++)
            {
                if ((p[(i + 1) % n] - p[i]).LengthSquared < GeometryConstants.MinEdgeLengthSquared)
                    return new ValidationResult(PolygonError.EdgeTooShort, i);
            }

            for (int i = 0; i < n; i++)
            {
                if (Predicates.OrientationSign(p[(i + n - 1) % n], p[i], p[(i + 1) % n]) == 0)
                    return new ValidationResult(PolygonError.CollinearVertex, i);
            }

            if (HasSelfIntersection(p, out int e1, out int e2))
                return new ValidationResult(PolygonError.SelfIntersection, e1, e2);

            if (Predicates.SignedArea(p) <= 0)
                return new ValidationResult(PolygonError.NotCounterClockwise);

            return ValidationResult.Valid;
        }

        [ThreadStatic] private static int[] _sweepOrder;
        [ThreadStatic] private static double[] _sweepMinX;

        /// <summary>
        /// Cherche deux arêtes non adjacentes qui se croisent ou se touchent. Balayage selon x : les arêtes sont
        /// triées par x minimal ; une arête n'est comparée qu'aux suivantes dont le x minimal ne dépasse pas son
        /// x maximal (deux arêtes disjointes en x ne peuvent pas se toucher). Les arêtes adjacentes partagent un
        /// sommet et ne sont pas testées (un repli colinéaire est détecté par le test de colinéarité).
        /// L'arête i va du sommet i au sommet i+1 (modulo n). Indices renvoyés : edgeA &lt; edgeB.
        /// </summary>
        public static bool HasSelfIntersection(IReadOnlyList<Vector2d> p, out int edgeA, out int edgeB)
        {
            int n = p.Count;
            if (_sweepOrder == null || _sweepOrder.Length < n)
            {
                int size = Math.Max(n, 64);
                _sweepOrder = new int[size];
                _sweepMinX = new double[size];
            }
            int[] order = _sweepOrder;
            double[] minX = _sweepMinX;
            for (int i = 0; i < n; i++)
            {
                order[i] = i;
                minX[i] = Math.Min(p[i].X, p[(i + 1) % n].X);
            }
            Array.Sort(minX, order, 0, n);

            for (int a = 0; a < n; a++)
            {
                int i = order[a];
                Vector2d pa = p[i], pb = p[(i + 1) % n];
                double maxX = Math.Max(pa.X, pb.X);
                for (int b = a + 1; b < n && minX[b] <= maxX; b++)
                {
                    int j = order[b];
                    if (AreAdjacent(i, j, n)) continue;
                    if (Predicates.SegmentsIntersect(pa, pb, p[j], p[(j + 1) % n]))
                    {
                        edgeA = Math.Min(i, j);
                        edgeB = Math.Max(i, j);
                        return true;
                    }
                }
            }
            edgeA = edgeB = -1;
            return false;
        }

        private static bool AreAdjacent(int i, int j, int n)
        {
            int d = Math.Abs(i - j);
            return d <= 1 || d == n - 1;
        }

        /// <summary>
        /// Arc du contour <paramref name="q"/> entre deux intersections (CdC §5.2, étape 5), dans le sens du
        /// contour : le point de <paramref name="from"/>, les sommets from.Edge + 1 … to.Edge (modulo n, l'arc
        /// peut passer par l'indice 0), puis le point de <paramref name="to"/>. <paramref name="output"/> est vidée.
        /// Si les deux intersections sont sur la même arête, l'arc est vide (to après from sur l'arête)
        /// ou fait tout le tour (to avant from).
        /// </summary>
        public static void Arc(IReadOnlyList<Vector2d> q, Crossing from, Crossing to, List<Vector2d> output)
        {
            output.Clear();
            int n = q.Count;
            output.Add(from.Point);
            int count = Polygon.Mod(to.Edge - from.Edge, n);
            if (count == 0)
            {
                Vector2d dir = q[(from.Edge + 1) % n] - q[from.Edge];
                if ((to.Point - from.Point).Dot(dir) < 0) count = n;
            }
            for (int k = 1; k <= count; k++) output.Add(q[(from.Edge + k) % n]);
            output.Add(to.Point);
        }

        /// <summary>
        /// Nettoyage d'un contour fermé (CdC §5.3, étape 5). Répète jusqu'à stabilité :
        /// soude un sommet à son suivant s'ils sont à moins de <paramref name="epsilon"/> (le premier est gardé ;
        /// le dernier et le premier sont aussi comparés, l'indice 0 est alors gardé) ; retire un sommet colinéaire
        /// avec ses voisins, y compris un pic aller-retour, et la pointe d'une aiguille plus fine que ε
        /// (<see cref="IsNeedle"/>). N'arrondit pas : appeler <see cref="Snap"/> avant.
        /// Ne modifie pas son entrée. Peut renvoyer moins de 3 sommets (contour plat) : Validate le refusera.
        /// Pour ε = <see cref="GeometryConstants.Epsilon"/>, le seuil est <see cref="GeometryConstants.MinEdgeLengthSquared"/>
        /// (adapté à la grille, cohérent avec Validate).
        /// </summary>
        public static void Clean(IReadOnlyList<Vector2d> loop, double epsilon, List<Vector2d> output)
        {
            output.Clear();
            for (int k = 0; k < loop.Count; k++) output.Add(loop[k]);

            double weldSq = epsilon == GeometryConstants.Epsilon
                ? GeometryConstants.MinEdgeLengthSquared
                : epsilon * epsilon;

            int i = 0, stable = 0;
            while (output.Count >= 2 && stable < output.Count)
            {
                int n = output.Count;
                int cur = i % n, next = (cur + 1) % n, prev = (cur + n - 1) % n;
                if ((output[cur] - output[prev]).LengthSquared < weldSq)
                {
                    // Arête entrante trop courte : soudure avant le test de colinéarité (qui n'a pas de sens avec
                    // deux sommets confondus). On garde le premier sommet ; pour la paire (dernier, premier), l'indice 0.
                    int remove = cur == 0 ? prev : cur;
                    output.RemoveAt(remove);
                    stable = 0;
                    i = remove == 0 ? 0 : remove - 1;
                    continue;
                }
                if ((output[next] - output[cur]).LengthSquared < weldSq)
                {
                    int remove = next == 0 ? cur : next;
                    output.RemoveAt(remove);
                    stable = 0;
                    i = remove == 0 ? 0 : remove - 1;
                    continue;
                }
                if (n >= 3 && (Predicates.OrientationSign(output[prev], output[cur], output[next]) == 0 ||
                               IsNeedle(output[prev], output[cur], output[next], weldSq)))
                {
                    output.RemoveAt(cur);
                    stable = 0;
                    i = cur == 0 ? output.Count - 1 : cur - 1;
                    continue;
                }
                stable++;
                i = cur + 1;
            }
        }

        /// <summary>
        /// Aiguille : angle aigu en <paramref name="b"/> (les deux voisins du même côté) et épaisseur inférieure à
        /// ε (seuil au carré <paramref name="thicknessSq"/>, le même que la soudure), l'épaisseur étant la distance du voisin le plus proche à la droite de l'autre
        /// arête : h = |(a − b) × (c − b)| / max(|a − b|, |c − b|). Une telle pointe ne survit pas à l'arrondi sur la
        /// grille (ses deux bords se touchent) ; on retire son sommet. Un virage presque plat (angle obtus, cercle
        /// lisse) n'est jamais concerné. Voir DECISIONS.md (J2).
        /// </summary>
        private static bool IsNeedle(Vector2d a, Vector2d b, Vector2d c, double thicknessSq)
        {
            Vector2d u = a - b, v = c - b;
            if (u.Dot(v) <= 0) return false;
            double cross = u.Cross(v);
            double longestSq = Math.Max(u.LengthSquared, v.LengthSquared);
            return cross * cross < thicknessSq * longestSq;
        }

        /// <summary>Version qui alloue un <see cref="Polygon"/> (outils, tests).</summary>
        public static Polygon Clean(IReadOnlyList<Vector2d> loop, double epsilon)
        {
            var output = new List<Vector2d>(loop.Count);
            Clean(loop, epsilon, output);
            return new Polygon(output);
        }

        /// <summary>
        /// Normale entrante de l'arête <paramref name="edge"/> d'un contour anti-horaire : la direction de l'arête
        /// tournée de +90°, normalisée (l'intérieur est à gauche). Direction de forage par défaut.
        /// </summary>
        public static Vector2d InwardNormal(IReadOnlyList<Vector2d> p, int edge)
        {
            int n = p.Count;
            int i = Polygon.Mod(edge, n);
            Vector2d d = p[(i + 1) % n] - p[i];
            return d.PerpendicularCcw / d.Length;
        }

        /// <summary>
        /// Point du contour le plus proche de <paramref name="point"/> : projection bornée sur chaque arête.
        /// <paramref name="edge"/> reçoit l'arête, <paramref name="t"/> la position sur l'arête dans [0, 1].
        /// En cas d'égalité, la première arête l'emporte. Coût O(n).
        /// </summary>
        public static Vector2d ClosestPointOnContour(IReadOnlyList<Vector2d> p, Vector2d point, out int edge, out double t)
        {
            int n = p.Count;
            double best = double.PositiveInfinity;
            Vector2d bestPoint = default;
            edge = -1;
            t = 0;
            for (int i = 0; i < n; i++)
            {
                Vector2d a = p[i], ab = p[(i + 1) % n] - a;
                double lenSq = ab.LengthSquared;
                double k = lenSq > 0 ? (point - a).Dot(ab) / lenSq : 0;
                if (k < 0) k = 0;
                else if (k > 1) k = 1;
                Vector2d c = a + ab * k;
                double dSq = (point - c).LengthSquared;
                if (dSq < best)
                {
                    best = dSq;
                    bestPoint = c;
                    edge = i;
                    t = k;
                }
            }
            return bestPoint;
        }
    }
}
