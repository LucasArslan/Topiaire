using System;
using System.Collections.Generic;

namespace Topiaire.Core
{
    /// <summary>
    /// Abscisse curviligne sur un contour fermé (CdC §2 : le robot marche « en abscisse curviligne, sans physique »).
    /// s ∈ [0, L[, mesurée depuis le sommet 0 dans le sens anti-horaire ; s est ramenée modulo L.
    /// </summary>
    public static class ContourPath
    {
        public static double Length(IReadOnlyList<Vector2d> p)
        {
            double l = 0;
            for (int i = 0; i < p.Count; i++) l += (p[(i + 1) % p.Count] - p[i]).Length;
            return l;
        }

        /// <summary>Ramène s dans [0, L[.</summary>
        public static double Wrap(double s, double length)
        {
            if (length <= 0) return 0;
            s %= length;
            return s < 0 ? s + length : s;
        }

        /// <summary>Point d'abscisse s : arête et position t ∈ [0, 1] sur l'arête.</summary>
        public static Vector2d PointAt(IReadOnlyList<Vector2d> p, double s, out int edge, out double t)
        {
            double length = Length(p);
            s = Wrap(s, length);
            int n = p.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2d a = p[i], b = p[(i + 1) % n];
                double l = (b - a).Length;
                if (s <= l || i == n - 1)
                {
                    edge = i;
                    t = l > 0 ? Math.Min(1, s / l) : 0;
                    return a + (b - a) * t;
                }
                s -= l;
            }
            edge = 0;
            t = 0;
            return p[0];
        }

        /// <summary>Abscisse du point (arête, t).</summary>
        public static double ArcLengthOf(IReadOnlyList<Vector2d> p, int edge, double t)
        {
            int n = p.Count;
            edge = ((edge % n) + n) % n;
            double s = 0;
            for (int i = 0; i < edge; i++) s += (p[i + 1] - p[i]).Length;
            return s + (p[(edge + 1) % n] - p[edge]).Length * t;
        }

        /// <summary>Distance le long du contour entre deux abscisses (le plus court des deux sens).</summary>
        public static double Distance(double s1, double s2, double length)
        {
            double d = Math.Abs(Wrap(s1 - s2, length));
            return Math.Min(d, length - d);
        }
    }
}
