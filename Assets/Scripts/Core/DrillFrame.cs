using System;
using System.Collections.Generic;

namespace Topiaire.Core
{
    /// <summary>Intersection du contour avec une droite t = c, exprimée dans le repère de forage.</summary>
    public readonly struct Crossing
    {
        /// <summary>Arête traversée : du sommet Edge au sommet Edge + 1 (modulo n).</summary>
        public readonly int Edge;

        /// <summary>Point d'intersection (s, t) ; t vaut exactement c.</summary>
        public readonly Vector2d Point;

        public Crossing(int edge, Vector2d point)
        {
            Edge = edge;
            Point = point;
        }

        /// <summary>Abscisse du point le long du forage.</summary>
        public double S => Point.X;

        public override string ToString() => "arête " + Edge + " " + Point;
    }

    /// <summary>
    /// Repère de forage (CdC §5.2, étape 1). Origine au point d'entrée E ; l'axe s suit la direction d
    /// (normalisée) ; l'axe t s'en déduit par rotation de +90°. Le repère est direct, donc les aires et le
    /// sens anti-horaire sont conservés. La découpe devient un calcul sur la seule coordonnée t.
    /// Local : (s, t) = ((p − E) · ŝ, (p − E) · t̂). Monde : p = E + s·ŝ + t·t̂.
    /// </summary>
    public readonly struct DrillFrame
    {
        public readonly Vector2d Origin;
        public readonly Vector2d S;
        public readonly Vector2d T;

        public DrillFrame(Vector2d entry, Vector2d direction)
        {
            double length = direction.Length;
            if (!(length > 0) || double.IsInfinity(length))
                throw new ArgumentException("La direction de forage doit être un vecteur non nul.", nameof(direction));
            Origin = entry;
            S = direction / length;
            T = S.PerpendicularCcw;
        }

        public Vector2d ToLocal(Vector2d p)
        {
            Vector2d r = p - Origin;
            return new Vector2d(r.Dot(S), r.Dot(T));
        }

        public Vector2d ToWorld(Vector2d local) => Origin + S * local.X + T * local.Y;

        /// <summary>Convertit tout un contour dans le repère (s, t). <paramref name="output"/> est vidée d'abord.</summary>
        public void ToLocal(IReadOnlyList<Vector2d> points, List<Vector2d> output)
        {
            output.Clear();
            for (int i = 0; i < points.Count; i++) output.Add(ToLocal(points[i]));
        }

        public void ToWorld(IReadOnlyList<Vector2d> points, List<Vector2d> output)
        {
            output.Clear();
            for (int i = 0; i < points.Count; i++) output.Add(ToWorld(points[i]));
        }

        /// <summary>
        /// Sortie du forage (CdC §5.2, étape 2) : rayon depuis E + ε·d, le long de +s, contre chaque arête
        /// du contour local <paramref name="q"/>. Le plus petit s &gt; ε donne la sortie X.
        /// Une arête qui traverse l'axe t = 0 (test strict) le coupe en s = sP + k·(sQ − sP), k = −tP / (tQ − tP).
        /// Renvoie false s'il n'y a aucune sortie (direction sortante, par exemple).
        /// </summary>
        public bool TryFindExit(IReadOnlyList<Vector2d> q, out double sExit, out int exitEdge)
        {
            sExit = double.PositiveInfinity;
            exitEdge = -1;
            int n = q.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2d p = q[i], r = q[i + 1 == n ? 0 : i + 1];
                if (!Straddles(p.Y, r.Y, 0)) continue;
                double s = CrossingS(p, r, 0);
                if (s > GeometryConstants.Epsilon && s < sExit)
                {
                    sExit = s;
                    exitEdge = i;
                }
            }
            return exitEdge >= 0;
        }

        /// <summary>
        /// Intersections du contour local <paramref name="q"/> avec la droite t = c (CdC §5.2, étapes 3 et 4),
        /// écrites dans <paramref name="output"/> triées par s croissant (côté entrée d'abord).
        /// Toute la droite est examinée : le cas simple exige exactement 2 intersections (voir DECISIONS.md).
        /// Renvoie le nombre d'intersections.
        /// </summary>
        public static int Crossings(IReadOnlyList<Vector2d> q, double c, List<Crossing> output)
        {
            output.Clear();
            int n = q.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2d p = q[i], r = q[i + 1 == n ? 0 : i + 1];
                if (!Straddles(p.Y, r.Y, c)) continue;
                var crossing = new Crossing(i, new Vector2d(CrossingS(p, r, c), c));

                // Insertion triée (peu d'éléments, ordre déterministe, aucune allocation).
                int k = output.Count;
                output.Add(crossing);
                while (k > 0 && output[k - 1].S > crossing.S)
                {
                    output[k] = output[k - 1];
                    k--;
                }
                output[k] = crossing;
            }
            return output.Count;
        }

        /// <summary>
        /// Test strict (tP &lt; c) != (tQ &lt; c) (CdC §1.4) : un sommet posé exactement sur la droite compte
        /// du côté t ≥ c, donc une traversée qui passe par ce sommet n'est comptée qu'une fois.
        /// Une arête posée sur la droite n'est pas une traversée : ses voisines fournissent les points.
        /// </summary>
        private static bool Straddles(double tP, double tQ, double c) => (tP < c) != (tQ < c);

        /// <summary>
        /// Abscisse s du point de l'arête [p, r] où t = c : s = sP + k·(sR − sP) avec k = (c − tP) / (tR − tP).
        /// Arête presque parallèle à la droite (|tR − tP| &lt; ε) : aucune division, on prend le milieu de
        /// l'arête (elle est alors entièrement à moins de ε de la droite).
        /// </summary>
        private static double CrossingS(Vector2d p, Vector2d r, double c)
        {
            double dt = r.Y - p.Y;
            if (Math.Abs(dt) < GeometryConstants.Epsilon) return 0.5 * (p.X + r.X);
            double k = (c - p.Y) / dt;
            return p.X + k * (r.X - p.X);
        }
    }
}
