using System;
using System.Collections.Generic;

namespace Topiaire.Core
{
    /// <summary>
    /// Rassemblement : translation rigide des deux morceaux et soudure en un seul contour (CdC §5.3, §5.5).
    /// Code de l'équipe, sans bibliothèque (CdC §1.2) ; union du repli booléen seulement pour ResolveOverlap
    /// (CdC §1.3, étape 3). Ne modifie jamais son entrée.
    /// </summary>
    public sealed class PlanetMerger
    {
        private readonly List<Vector2d> _loop = new List<Vector2d>(1024);
        private readonly List<Vector2d> _shifted = new List<Vector2d>(512);
        private readonly List<Vector2d> _cleaned = new List<Vector2d>(1024);

        /// <summary>
        /// Termine un forage réussi.
        /// <list type="bullet">
        /// <item>Entaille (Notch) : le morceau restant ne bouge pas ; il est arrondi, nettoyé, validé.</item>
        /// <item>Split : A translaté de +w/2 selon t, B de −w/2. Les deux cordes arrivent sur t = 0. Leur partie
        /// commune [max(a0, b0), min(a1, b1)] devient intérieure ; seuls les deux décrochements restent.
        /// Contour = arc de A (a0 → a1), segment a1 → b1, arc de B (b1 → b0), segment b0 → a0 (segments implicites).
        /// Contrôle avant arrondi : aire(fusion) = aire(A) + aire(B) (les jonctions sur t = 0 ne comptent pas dans
        /// la formule du lacet). Puis Clean local, retour au repère du contour, Snap, Clean, Validate.</item>
        /// <item>Partie commune ≤ ε : les morceaux ne se touchent plus ; le plus grand reste, l'autre est éjecté
        /// (refus si le noyau y est).</item>
        /// <item>Chevauchement (croisement après translation, ou morceaux à plusieurs cordes) : ResolveOverlap.</item>
        /// </list>
        /// </summary>
        public MergeResult Merge(CutResult c)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            if (!c.IsSuccess) throw new InvalidOperationException("Merge d'une coupe refusée (" + c.Refusal + ").");

            var ejected = new List<Polygon>(c.Debris.Count + 1);
            foreach (Polygon d in c.Debris) ejected.Add(c.ToWorld(d));

            if (c.Kind == CutKind.Notch) return Finish(c, c.Remaining, c.AreaA, ejected, rejoined: false, usedFallback: c.UsedFallback);
            if (c.NeedsUnion) return ResolveOverlap(c, ejected);

            double expected = c.AreaA + c.AreaB;

            // a0, a1 : extrémités de l'arc A ; b1, b0 : extrémités de l'arc B (abscisses s).
            double a0 = c.ArcA[0].X, a1 = c.ArcA[c.ArcA.Count - 1].X;
            double b1 = c.ArcB[0].X, b0 = c.ArcB[c.ArcB.Count - 1].X;
            double common = Math.Min(a1, b1) - Math.Max(a0, b0);
            if (common <= GeometryConstants.Epsilon)
            {
                // Morceaux qui ne se touchent plus (CdC §5.5) : garder le plus grand, éjecter l'autre.
                bool keepA = c.AreaA >= c.AreaB;
                Polygon kept = keepA ? c.PieceA : c.PieceB, lost = keepA ? c.PieceB : c.PieceA;
                if (PlanetCutter.Ejects(c.Frame, c.Settings, lost))
                    return new MergeResult(DrillRefusal.CoreEjected, null, expected, 0, 0);
                ejected.Add(c.ToWorld(lost));
                return Finish(c, kept, keepA ? c.AreaA : c.AreaB, ejected, rejoined: false, usedFallback: false);
            }

            double half = c.Width * 0.5;
            _loop.Clear();
            Shift(c.ArcA, 0, +half, _shifted);
            _loop.AddRange(_shifted);
            Shift(c.ArcB, 0, -half, _shifted);
            _loop.AddRange(_shifted); // jonctions a1 → b1 et b0 → a0 implicites

            double rawArea = Predicates.SignedArea(_loop);
            if (Math.Abs(rawArea - expected) > GeometryConstants.AreaTolerance * expected)
                return new MergeResult(DrillRefusal.AreaNotConserved, null, expected, rawArea, 0);

            if (!SnapAndClean(c.Frame, _loop, out ValidationResult v))
            {
                if (v.Error == PolygonError.SelfIntersection) return ResolveOverlap(c, ejected);
                return new MergeResult(DrillRefusal.InvalidResult, null, expected, rawArea, 0);
            }

            var merged = new Polygon(_cleaned);
            return new MergeResult(DrillRefusal.None, merged, expected, rawArea, Predicates.SignedArea(merged),
                                   ejected, rejoined: true, usedFallback: c.UsedFallback);
        }

        /// <summary>Un seul morceau conservé, sans translation : arrondi, nettoyage, validation.</summary>
        private MergeResult Finish(CutResult c, Polygon local, double expected, List<Polygon> ejected, bool rejoined, bool usedFallback)
        {
            _loop.Clear();
            _loop.AddRange(local);
            double rawArea = Predicates.SignedArea(_loop);
            if (!SnapAndClean(c.Frame, _loop, out _))
                return new MergeResult(DrillRefusal.InvalidResult, null, expected, rawArea, 0);
            var result = new Polygon(_cleaned);
            return new MergeResult(DrillRefusal.None, result, expected, rawArea, Predicates.SignedArea(result),
                                   ejected, rejoined, usedFallback);
        }

        /// <summary>
        /// Clean dans le repère de forage (avant arrondi : jonction plus courte que ε soudée, pic ou aiguille sur une
        /// droite de coupe retiré), retour au repère du contour, Snap (seule sortie de l'opération), Clean, Validate.
        /// Sans le premier Clean, l'arrondi peut faire se toucher les deux bords d'une pointe très fine
        /// (voir DECISIONS.md). Résultat dans _cleaned.
        /// </summary>
        private bool SnapAndClean(DrillFrame frame, List<Vector2d> localLoop, out ValidationResult v)
        {
            PolygonUtils.Clean(localLoop, GeometryConstants.Epsilon, _cleaned);
            localLoop.Clear();
            for (int i = 0; i < _cleaned.Count; i++) localLoop.Add(PolygonUtils.Snap(frame.ToWorld(_cleaned[i])));
            PolygonUtils.Clean(localLoop, GeometryConstants.Epsilon, _cleaned);
            v = PolygonUtils.Validate(_cleaned);
            return v.IsValid;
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
        /// Chevauchement après translation (CdC §5.5) : on garde le contour extérieur de l'union des deux morceaux
        /// translatés ; l'aire en trop n'est pas comptée et une poche fermée est comblée (V1). Une union générale
        /// n'est pas « simple » à écrire de façon robuste : c'est le repli booléen (CdC §1.3, étape 3, voir
        /// DECISIONS.md). Sans repli : refus Overlap. S'il reste plusieurs contours extérieurs, le plus grand est
        /// gardé et les autres sont éjectés.
        /// </summary>
        private MergeResult ResolveOverlap(CutResult c, List<Polygon> ejected)
        {
            double expected = c.AreaA + c.AreaB;
            IPolygonBooleanOps ops = c.Settings.Fallback;
            if (ops == null) return new MergeResult(DrillRefusal.Overlap, null, expected, 0, 0);

            double half = c.Width * 0.5;
            var a = new List<Vector2d>(c.PieceA.Count);
            var b = new List<Vector2d>(c.PieceB.Count);
            Shift(c.PieceA, 0, +half, a);
            Shift(c.PieceB, 0, -half, b);
            List<List<Vector2d>> union = ops.Union(a, b);

            List<Vector2d> outer = null;
            double outerArea = 0;
            var others = new List<List<Vector2d>>();
            foreach (List<Vector2d> path in union)
            {
                double area = Predicates.SignedArea(path);
                if (!(area > 0)) continue; // trou : poche comblée (V1)
                if (area > outerArea)
                {
                    if (outer != null) others.Add(outer);
                    outer = path;
                    outerArea = area;
                }
                else others.Add(path);
            }
            if (outer == null) return new MergeResult(DrillRefusal.InvalidResult, null, expected, 0, 0);
            Vector2d? core = ShiftedCore(c, half);
            foreach (List<Vector2d> o in others)
            {
                if (core.HasValue && Predicates.PointInPolygon(core.Value, o))
                    return new MergeResult(DrillRefusal.CoreEjected, null, expected, 0, 0);
                ejected.Add(c.ToWorld(new Polygon(o)));
            }

            _loop.Clear();
            _loop.AddRange(outer);
            if (!SnapAndClean(c.Frame, _loop, out _))
                return new MergeResult(DrillRefusal.InvalidResult, null, outerArea, outerArea, 0);
            var merged = new Polygon(_cleaned);
            return new MergeResult(DrillRefusal.None, merged, outerArea, outerArea, Predicates.SignedArea(merged),
                                   ejected, rejoined: true, usedFallback: true);
        }

        /// <summary>
        /// Position du noyau après le rassemblement, dans le repère de forage : il suit la translation de son morceau
        /// (+w/2 s'il est dans A, −w/2 dans B). Null s'il n'y a pas de noyau ou s'il n'est dans aucun des deux.
        /// </summary>
        private static Vector2d? ShiftedCore(CutResult c, double half)
        {
            if (!c.Settings.ProtectedPoint.HasValue) return null;
            Vector2d core = c.Frame.ToLocal(c.Settings.ProtectedPoint.Value);
            if (Predicates.PointInPolygon(core, c.PieceA)) return core + new Vector2d(0, half);
            if (Predicates.PointInPolygon(core, c.PieceB)) return core + new Vector2d(0, -half);
            return null;
        }
    }
}
