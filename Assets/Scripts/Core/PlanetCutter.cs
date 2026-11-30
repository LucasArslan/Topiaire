using System;
using System.Collections.Generic;

namespace Topiaire.Core
{
    /// <summary>
    /// Destruction : retire la galerie et sépare le contour en morceaux (CdC §5.2, §5.5).
    /// Code de l'équipe, sans bibliothèque (CdC §1.2) ; repli booléen optionnel (CdC §1.3, étape 3).
    /// Ne modifie jamais son entrée. Les listes de travail sont réutilisées (une instance par planète).
    /// </summary>
    public sealed partial class PlanetCutter
    {
        private readonly List<Vector2d> _local = new List<Vector2d>(512);
        private readonly List<Crossing> _axis = new List<Crossing>(8);
        private readonly List<Crossing> _left = new List<Crossing>(8);
        private readonly List<Crossing> _right = new List<Crossing>(8);
        private readonly List<Vector2d> _arc = new List<Vector2d>(512);

        /// <summary>
        /// Coupe le contour <paramref name="p"/> par une galerie de largeur <paramref name="w"/> qui entre en
        /// <paramref name="entry"/> selon <paramref name="direction"/> (normale entrante).
        /// <list type="number">
        /// <item>Repère de forage (s, t) centré en E.</item>
        /// <item>Sortie X : plus petit s &gt; ε sur l'axe ; refus si absente ou si sExit &lt; 2w.</item>
        /// <item>Intersections avec t = −w/2 (a0, a1), t = +w/2 (b0, b1) et l'axe t = 0.</item>
        /// <item>Cas simple : exactement 2 intersections sur chacune des trois droites. Sinon : GeneralCut.</item>
        /// <item>A = arc a0 → a1 (côté t &lt; −w/2) ; B = arc b1 → b0 (côté t &gt; +w/2).</item>
        /// <item>Un morceau plus petit que <see cref="DrillSettings.SplinterArea"/> est un éclat éjecté ; l'autre reste
        /// seul (entaille). Refus si le noyau serait éjecté.</item>
        /// </list>
        /// Coût O(n) dans le cas simple.
        /// </summary>
        public CutResult Cut(Polygon p, Vector2d entry, Vector2d direction, double w, DrillSettings settings = null)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            if (!(w > 0) || double.IsInfinity(w)) throw new ArgumentOutOfRangeException(nameof(w), w, "w doit être > 0.");
            settings ??= DrillSettings.Default;

            var frame = new DrillFrame(entry, direction);
            frame.ToLocal(p, _local);

            if (!frame.TryFindExit(_local, out double sExit, out _))
                return CutResult.Refused(DrillRefusal.NoExit, frame, w);
            if (sExit < 2 * w)
                return CutResult.Refused(DrillRefusal.TooShort, frame, w, sExit);

            int axisCount = DrillFrame.Crossings(_local, 0, _axis);
            int leftCount = DrillFrame.Crossings(_local, -w / 2, _left);   // a0, a1
            int rightCount = DrillFrame.Crossings(_local, +w / 2, _right); // b0, b1
            if (axisCount != 2 || leftCount != 2 || rightCount != 2)
                return GeneralCut(frame, entry, w, sExit, settings);

            // A : de a0 (côté entrée) à a1 (côté sortie). B : de b1 (sortie) à b0 (entrée). Voir DECISIONS.md
            // pour la preuve que ces arcs sont bien les côtés t < −w/2 et t > +w/2 d'un contour anti-horaire.
            PolygonUtils.Arc(_local, _left[0], _left[1], _arc);
            var arcA = new Polygon(_arc);
            PolygonUtils.Arc(_local, _right[1], _right[0], _arc);
            var arcB = new Polygon(_arc);

            double areaBefore = Predicates.SignedArea(_local);
            double areaA = Predicates.SignedArea(arcA); // fermé implicitement par la corde a1 → a0
            double areaB = Predicates.SignedArea(arcB); // fermé implicitement par la corde b0 → b1
            if (!(areaA > 0) || !(areaB > 0) || areaA + areaB >= areaBefore)
                return CutResult.Refused(DrillRefusal.InvalidResult, frame, w, sExit);

            // Forage rasant (CdC §5.5) : un des deux côtés n'est qu'un éclat.
            if (areaA < settings.SplinterArea || areaB < settings.SplinterArea)
            {
                bool keepA = areaA >= areaB;
                Polygon kept = keepA ? arcA : arcB, splinter = keepA ? arcB : arcA;
                if (Ejects(frame, settings, splinter)) return CutResult.Refused(DrillRefusal.CoreEjected, frame, w, sExit);
                return CutResult.Notch(frame, w, sExit, kept, areaBefore, keepA ? areaA : areaB)
                                .With(settings, new[] { splinter });
            }

            return CutResult.Success(frame, w, sExit, arcA, arcB, areaBefore, areaA, areaB).With(settings, null);
        }

        /// <summary>Vrai si le noyau est dans <paramref name="piece"/> (repère de forage), qui va être éjecté.</summary>
        internal static bool Ejects(DrillFrame frame, DrillSettings settings, Polygon piece)
        {
            if (!settings.ProtectedPoint.HasValue || piece == null) return false;
            return Predicates.PointInPolygon(frame.ToLocal(settings.ProtectedPoint.Value), piece);
        }
    }
}
