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
        /// Coût O(n²) à cause du test de croisement (n ≤ 500 en pratique).
        /// </summary>
        public static ValidationResult Validate(IReadOnlyList<Vector2d> p)
        {
            int n = p.Count;
            if (n < 3) return new ValidationResult(PolygonError.TooFewVertices);

            const double minLengthSq = GeometryConstants.Epsilon * GeometryConstants.Epsilon;
            for (int i = 0; i < n; i++)
            {
                if ((p[(i + 1) % n] - p[i]).LengthSquared < minLengthSq)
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

        /// <summary>
        /// Cherche deux arêtes non adjacentes qui se croisent ou se touchent (test segment-segment en O(n²)).
        /// L'arête i va du sommet i au sommet i+1 (modulo n). Les arêtes adjacentes partagent un sommet
        /// et ne sont pas testées entre elles (un repli colinéaire est détecté par le test de colinéarité).
        /// </summary>
        public static bool HasSelfIntersection(IReadOnlyList<Vector2d> p, out int edgeA, out int edgeB)
        {
            int n = p.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2d a = p[i], b = p[(i + 1) % n];
                for (int j = i + 2; j < n; j++)
                {
                    if (i == 0 && j == n - 1) continue; // arêtes adjacentes par l'indice 0
                    if (Predicates.SegmentsIntersect(a, b, p[j], p[(j + 1) % n]))
                    {
                        edgeA = i;
                        edgeB = j;
                        return true;
                    }
                }
            }
            edgeA = edgeB = -1;
            return false;
        }
    }
}
