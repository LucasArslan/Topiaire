using System;
using System.Collections.Generic;

namespace Topiaire.Core
{
    // Intersection du contour avec une droite t = c, exprimée dans le repère de forage.
    public readonly struct Crossing
    {
        // Arête traversée : du sommet Edge au sommet Edge + 1 (modulo n).
        public readonly int Edge;

        // Point d'intersection (s, t) ; t vaut exactement c.
        public readonly Vector2d Point;

        public Crossing(int edge, Vector2d point)
        {
            Edge = edge;
            Point = point;
        }

        // Abscisse du point le long du forage.
        public double S => Point.X;

        public override string ToString() => "arête " + Edge + " " + Point;
    }

    // Repère de forage. Origine au point d'entrée E ; l'axe s suit la direction d (normalisée) ; l'axe t s'en déduit
    // par rotation de +90°.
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

        // Convertit tout un contour dans le repère (s, t). output est vidée d'abord.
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

        // Sortie du forage : rayon depuis E + ε·d, le long de +s, contre chaque arête du contour local q. Le plus
        // petit s > ε donne la sortie X.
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

        // Intersections du contour local q avec la droite t = c, écrites dans output triées par s croissant (côté
        // entrée d'abord).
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

        // Test strict (tP < c) != (tQ < c) : un sommet posé exactement sur la droite compte du côté t >= c,
        // donc une traversée qui passe par ce sommet n'est comptée qu'une fois.
        private static bool Straddles(double tP, double tQ, double c) => (tP < c) != (tQ < c);

        // Abscisse s du point de l'arête [p, r] où t = c : s = sP + k·(sR - sP) avec k = (c - tP) / (tR - tP).
        private static double CrossingS(Vector2d p, Vector2d r, double c)
        {
            double dt = r.Y - p.Y;
            if (Math.Abs(dt) < GeometryConstants.Epsilon) return 0.5 * (p.X + r.X);
            double k = (c - p.Y) / dt;
            return p.X + k * (r.X - p.X);
        }
    }
}
