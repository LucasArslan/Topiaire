using System.Collections.Generic;

namespace Topiaire.Core
{
    /// <summary>
    /// Prédicats géométriques, écrits une seule fois et testés isolément (CdC §1.4) :
    /// orientation, aire signée, point dans polygone, point dans triangle, intersection segment-segment.
    /// Ils supposent des points arrondis sur la grille (voir <see cref="GeometryConstants.OrientationTolerance"/>).
    /// </summary>
    public static class Predicates
    {
        /// <summary>
        /// Orientation(a, b, c) = (b − a) × (c − a) : deux fois l'aire signée du triangle abc.
        /// &gt; 0 : c est à gauche de ab (virage anti-horaire) ; &lt; 0 : à droite ; ≈ 0 : alignés.
        /// </summary>
        public static double Orientation(Vector2d a, Vector2d b, Vector2d c) => (b - a).Cross(c - a);

        /// <summary>Signe de <see cref="Orientation"/> : +1, −1, ou 0 si |valeur| ≤ ½ · grille².</summary>
        public static int OrientationSign(Vector2d a, Vector2d b, Vector2d c)
        {
            double o = Orientation(a, b, c);
            if (o > GeometryConstants.OrientationTolerance) return 1;
            if (o < -GeometryConstants.OrientationTolerance) return -1;
            return 0;
        }

        /// <summary>
        /// Aire signée (formule du lacet) : A = ½ · Σ (xᵢ·yᵢ₊₁ − xᵢ₊₁·yᵢ), indices modulo n.
        /// Positive pour un contour anti-horaire.
        /// </summary>
        public static double SignedArea(IReadOnlyList<Vector2d> p)
        {
            int n = p.Count;
            double sum = 0;
            for (int i = 0, j = n - 1; i < n; j = i++)
                sum += p[j].X * p[i].Y - p[i].X * p[j].Y;
            return sum * 0.5;
        }

        /// <summary>
        /// Point dans polygone par comptage de traversées d'un rayon horizontal vers +x.
        /// Une arête [a, b] est traversée si (a.y &gt; p.y) != (b.y &gt; p.y) (test strict, demi-ouvert :
        /// un sommet sur le rayon n'est compté qu'une fois), à l'abscisse x = a.x + (p.y − a.y)·(b.x − a.x)/(b.y − a.y).
        /// Le résultat pour un point exactement sur le contour n'est pas défini.
        /// </summary>
        public static bool PointInPolygon(Vector2d p, IReadOnlyList<Vector2d> poly)
        {
            bool inside = false;
            int n = poly.Count;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2d a = poly[j], b = poly[i];
                if ((a.Y > p.Y) != (b.Y > p.Y))
                {
                    double x = a.X + (p.Y - a.Y) * (b.X - a.X) / (b.Y - a.Y);
                    if (p.X < x) inside = !inside;
                }
            }
            return inside;
        }

        /// <summary>
        /// Point dans le triangle anti-horaire abc, bord compris :
        /// p est à gauche (ou sur) chacune des arêtes ab, bc, ca.
        /// </summary>
        public static bool PointInTriangle(Vector2d p, Vector2d a, Vector2d b, Vector2d c) =>
            OrientationSign(a, b, p) >= 0 && OrientationSign(b, c, p) >= 0 && OrientationSign(c, a, p) >= 0;

        /// <summary>
        /// Intersection des segments [a, b] et [c, d], contact compris (extrémité posée sur l'autre
        /// segment, chevauchement colinéaire). Cas général : c et d de part et d'autre de (ab),
        /// et a et b de part et d'autre de (cd).
        /// </summary>
        public static bool SegmentsIntersect(Vector2d a, Vector2d b, Vector2d c, Vector2d d)
        {
            int o1 = OrientationSign(a, b, c);
            int o2 = OrientationSign(a, b, d);
            int o3 = OrientationSign(c, d, a);
            int o4 = OrientationSign(c, d, b);

            if (o1 != o2 && o3 != o4 && o1 != 0 && o2 != 0 && o3 != 0 && o4 != 0) return true;

            // Contacts : un point aligné avec l'autre segment et dans sa boîte englobante.
            if (o1 == 0 && InBox(a, b, c)) return true;
            if (o2 == 0 && InBox(a, b, d)) return true;
            if (o3 == 0 && InBox(c, d, a)) return true;
            if (o4 == 0 && InBox(c, d, b)) return true;
            return false;
        }

        /// <summary>p (supposé aligné avec [a, b]) est-il dans la boîte englobante de [a, b] ?</summary>
        private static bool InBox(Vector2d a, Vector2d b, Vector2d p) =>
            p.X >= System.Math.Min(a.X, b.X) && p.X <= System.Math.Max(a.X, b.X) &&
            p.Y >= System.Math.Min(a.Y, b.Y) && p.Y <= System.Math.Max(a.Y, b.Y);
    }
}
