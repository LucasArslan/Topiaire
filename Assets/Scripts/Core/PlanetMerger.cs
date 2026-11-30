using System;
using System.Collections.Generic;

namespace Topiaire.Core
{
    /// <summary>
    /// Rassemblement : translation rigide des deux morceaux et soudure en un seul contour (CdC §5.3).
    /// Code de l'équipe, sans bibliothèque (CdC §1.2). Ne modifie jamais son entrée.
    /// </summary>
    public sealed class PlanetMerger
    {
        private readonly List<Vector2d> _loop = new List<Vector2d>(1024);
        private readonly List<Vector2d> _shifted = new List<Vector2d>(512);
        private readonly List<Vector2d> _cleaned = new List<Vector2d>(1024);

        /// <summary>
        /// Soude les morceaux d'une coupe réussie.
        /// <list type="number">
        /// <item>Translation : A de +w/2 selon t, B de −w/2. Les deux cordes arrivent sur t = 0.</item>
        /// <item>Les cordes [a0, a1] et [b0, b1] n'ont pas la même longueur : leur partie commune
        /// [max(a0, b0), min(a1, b1)] devient intérieure ; seuls les deux décrochements restent.</item>
        /// <item>Contour = arc de A (a0 → a1), segment a1 → b1, arc de B (b1 → b0), segment b0 → a0.
        /// Les segments sont implicites : on concatène les deux arcs. Sens anti-horaire conservé.</item>
        /// <item>Contrôle avant arrondi : aire(fusion) = aire(A) + aire(B). Les deux segments de jonction sont
        /// sur t = 0, leur contribution à la formule du lacet est nulle : l'égalité est exacte au calcul près.</item>
        /// <item>Retour au repère du contour, Snap, Clean (décrochement &lt; ε soudé, colinéaires supprimés), Validate.</item>
        /// </list>
        /// </summary>
        public MergeResult Merge(CutResult c)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            if (!c.IsSuccess) throw new InvalidOperationException("Merge d'une coupe refusée (" + c.Refusal + ").");

            double expected = c.AreaA + c.AreaB;

            // a0, a1 : extrémités de l'arc A ; b1, b0 : extrémités de l'arc B (abscisses s).
            double a0 = c.ArcA[0].X, a1 = c.ArcA[c.ArcA.Count - 1].X;
            double b1 = c.ArcB[0].X, b0 = c.ArcB[c.ArcB.Count - 1].X;
            double common = Math.Min(a1, b1) - Math.Max(a0, b0);
            if (common <= GeometryConstants.Epsilon)
                return new MergeResult(DrillRefusal.PiecesDisconnected, null, expected, 0, 0);

            double half = c.Width * 0.5;
            _loop.Clear();
            Shift(c.ArcA, 0, +half, _shifted);
            _loop.AddRange(_shifted);
            Shift(c.ArcB, 0, -half, _shifted);
            _loop.AddRange(_shifted); // jonctions a1 → b1 et b0 → a0 implicites

            double rawArea = Predicates.SignedArea(_loop);
            if (Math.Abs(rawArea - expected) > GeometryConstants.AreaTolerance * expected)
                return new MergeResult(DrillRefusal.AreaNotConserved, null, expected, rawArea, 0);

            // Premier nettoyage dans le repère de forage, avant arrondi : jonction a1 → b1 (ou b0 → a0) plus courte
            // que ε soudée, arête posée sur une droite de coupe qui revient sur la jonction (pic) retirée.
            // Sans lui, l'arrondi sur la grille peut faire se toucher les deux bords d'une pointe très fine
            // (cas trouvés par le protocole aléatoire, voir DECISIONS.md).
            PolygonUtils.Clean(_loop, GeometryConstants.Epsilon, _cleaned);

            // Retour au repère du contour, arrondi sur la grille (seule sortie de l'opération), second nettoyage.
            _loop.Clear();
            for (int i = 0; i < _cleaned.Count; i++) _loop.Add(PolygonUtils.Snap(c.Frame.ToWorld(_cleaned[i])));
            PolygonUtils.Clean(_loop, GeometryConstants.Epsilon, _cleaned);

            ValidationResult v = PolygonUtils.Validate(_cleaned);
            if (v.Error == PolygonError.SelfIntersection) return ResolveOverlap(c, expected, rawArea);
            if (!v.IsValid) return new MergeResult(DrillRefusal.InvalidResult, null, expected, rawArea, 0);

            var merged = new Polygon(_cleaned);
            return new MergeResult(DrillRefusal.None, merged, expected, rawArea, Predicates.SignedArea(merged));
        }

        /// <summary>
        /// Translation rigide d'un arc dans le repère de forage : (s, t) → (s + ds, t + dt).
        /// <paramref name="output"/> est vidée d'abord.
        /// </summary>
        public static void Shift(IReadOnlyList<Vector2d> arc, double ds, double dt, List<Vector2d> output)
        {
            output.Clear();
            var delta = new Vector2d(ds, dt);
            for (int i = 0; i < arc.Count; i++) output.Add(arc[i] + delta);
        }

        /// <summary>
        /// Chevauchement après translation (CdC §5.5). Dans le cas simple, A est strictement du côté t &lt; 0
        /// et B du côté t &gt; 0 après translation : ils ne peuvent que se toucher (sommet exactement sur une
        /// droite de coupe). J2 : refus. J3 : contour extérieur conservé (maison, puis union Clipper2 en repli).
        /// </summary>
        private static MergeResult ResolveOverlap(CutResult c, double expected, double rawArea) =>
            new MergeResult(DrillRefusal.Overlap, null, expected, rawArea, 0);
    }
}
