using System;
using System.Collections.Generic;
using Topiaire.Core;

namespace Topiaire.Tests.EditMode
{
    /// <summary>Formes de test, toutes arrondies sur la grille (comme le serait toute sortie d'opération).</summary>
    internal static class TestShapes
    {
        /// <summary>Polygone à partir de coordonnées x0, y0, x1, y1…, arrondies sur la grille.</summary>
        public static List<Vector2d> Poly(params double[] xy)
        {
            var list = new List<Vector2d>(xy.Length / 2);
            for (int i = 0; i < xy.Length; i += 2)
                list.Add(PolygonUtils.Snap(new Vector2d(xy[i], xy[i + 1])));
            return list;
        }

        public static List<Vector2d> Square(double size = 1) => Poly(0, 0, size, 0, size, size, 0, size);

        /// <summary>L concave : 6 sommets, 1 sommet rentrant.</summary>
        public static List<Vector2d> LShape() => Poly(0, 0, 2, 0, 2, 1, 1, 1, 1, 2, 0, 2);

        /// <summary>Étoile à <paramref name="points"/> branches (2 × points sommets), sens anti-horaire.</summary>
        public static List<Vector2d> Star(int points, double rOut = 3, double rIn = 1.5)
        {
            int n = points * 2;
            var list = new List<Vector2d>(n);
            for (int k = 0; k < n; k++)
            {
                double r = (k % 2 == 0) ? rOut : rIn;
                double a = 2 * Math.PI * k / n;
                list.Add(PolygonUtils.Snap(new Vector2d(r * Math.Cos(a), r * Math.Sin(a))));
            }
            return list;
        }

        /// <summary>Peigne : <paramref name="teeth"/> dents profondes vers le haut, encoches étroites.</summary>
        public static List<Vector2d> Comb(int teeth)
        {
            var list = new List<Vector2d> { new Vector2d(0, 0), new Vector2d(teeth * 2 - 1, 0) };
            // Remonte de droite à gauche : sommet de dent, fond d'encoche.
            for (int k = teeth - 1; k >= 0; k--)
            {
                double x0 = k * 2, x1 = k * 2 + 1;
                list.Add(new Vector2d(x1, 5));
                list.Add(new Vector2d(x0, 5));
                if (k > 0)
                {
                    list.Add(new Vector2d(x0, 0.5));
                    list.Add(new Vector2d(x0 - 1, 0.5));
                }
            }
            return list;
        }

        /// <summary>
        /// Polygone étoilé aléatoire autour de l'origine (angles triés, rayons aléatoires).
        /// Peut être invalide après arrondi (arête trop courte, colinéarité) : l'appelant filtre avec Validate.
        /// </summary>
        public static List<Vector2d> RandomStar(Random rng, int n, double rMin = 1, double rMax = 5)
        {
            var angles = new double[n];
            for (int i = 0; i < n; i++) angles[i] = rng.NextDouble() * 2 * Math.PI;
            Array.Sort(angles);
            var list = new List<Vector2d>(n);
            for (int i = 0; i < n; i++)
            {
                double r = rMin + rng.NextDouble() * (rMax - rMin);
                list.Add(PolygonUtils.Snap(new Vector2d(r * Math.Cos(angles[i]), r * Math.Sin(angles[i]))));
            }
            return list;
        }

        public static List<Vector2d> Reversed(List<Vector2d> p)
        {
            var r = new List<Vector2d>(p);
            r.Reverse();
            return r;
        }
    }
}
