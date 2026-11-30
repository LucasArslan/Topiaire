using System.Collections.Generic;
using NUnit.Framework;
using Topiaire.Core;
using Topiaire.Core.Boolean;

namespace Topiaire.Tests.EditMode
{
    /// <summary>
    /// CdC §1.5, étape 5 : un test de régression nommé par ligne du tableau §5.5 (cas limites).
    /// Chaque test indique la ligne, la détection et le traitement attendus.
    /// </summary>
    public class EdgeCaseTableTests
    {
        private static Vector2d V(double x, double y) => new Vector2d(x, y);
        private readonly PlanetCutter _cutter = new PlanetCutter();
        private readonly PlanetMerger _merger = new PlanetMerger();

        private static DrillSettings WithFallback(Vector2d? core = null) =>
            new DrillSettings { Fallback = new ClipperBooleanOps(), ProtectedPoint = core };

        private MergeResult Drill(Polygon p, Vector2d e, Vector2d d, double w, DrillSettings s = null)
        {
            var c = _cutter.Cut(p, e, d, w, s);
            Assert.That(c.IsSuccess, Is.True, "coupe : " + c.Refusal);
            var m = _merger.Merge(c);
            Assert.That(m.IsSuccess, Is.True, "fusion : " + m.Refusal);
            Assert.That(PolygonUtils.Validate(m.Polygon).IsValid, Is.True, PolygonUtils.Validate(m.Polygon).ToString());
            return m;
        }

        /// <summary>Colonne + pied + pilier + surplomb : après translation, le pilier (A) rencontre le surplomb (B).</summary>
        private static Polygon Hook(double pillarTop) =>
            new Polygon(TestShapes.Poly(0, 0, 4, 0, 4, pillarTop, 3, pillarTop, 3, 0.2, 1, 0.2, 1, 3, 4, 3, 4, 4, 0, 4));

        // 1. Rayon passant par un sommet — deux sorties à moins de ε — fusionner les doublons.
        [Test]
        public void Row01_RayThroughAVertex_DuplicateExitsAreMerged()
        {
            var house = new Polygon(TestShapes.Poly(0, 0, 4, 0, 4, 4, 2, 6, 0, 4));
            var c = _cutter.Cut(house, V(2, 0), V(0, 1), 1);
            Assert.That(c.IsSuccess, Is.True, c.Refusal.ToString());
            Assert.That(c.SExit, Is.EqualTo(6).Within(1e-12), "une seule sortie, au sommet");
            var m = _merger.Merge(c);
            Assert.That(m.IsSuccess, Is.True, m.Refusal.ToString());
            Assert.That(PolygonUtils.Validate(m.Polygon).IsValid, Is.True);
        }

        // 2. Arête parallèle à une droite de coupe — |tQ − tP| < ε — aucune division ; les voisines donnent les points.
        [Test]
        public void Row02_EdgeParallelToACutLine_NoDivision()
        {
            // L'arête (1.5, 4) → (1.5, 3) est posée sur la droite t = +w/2 (x = 1,5).
            var p = new Polygon(TestShapes.Poly(0, 0, 4, 0, 4, 4, 1.5, 4, 1.5, 3, 0, 3));
            var m = Drill(p, V(2, 0), V(0, 1), 1);
            Assert.That(m.Rejoined, Is.True);
            Assert.That(m.RawRelativeAreaError, Is.LessThan(GeometryConstants.AreaTolerance));
        }

        // 3. Forage rasant — une droite ne coupe pas le contour, ou A trop petit — l'éclat est éjecté, le gros ne bouge pas.
        [Test]
        public void Row03_GrazingDrill_SplinterIsEjectedAndTheBigPieceStays()
        {
            var sq = new Polygon(TestShapes.Square(4));
            // a) Éclat de 0,01 × 4 = 0,04 < 0,05 côté x < 0,01.
            var c = _cutter.Cut(sq, V(0.26, 0), V(0, 1), 0.5);
            Assert.That(c.IsSuccess, Is.True, c.Refusal.ToString());
            Assert.That(c.Kind, Is.EqualTo(CutKind.Notch));
            Assert.That(c.Debris.Count, Is.EqualTo(1));
            var m = _merger.Merge(c);
            Assert.That(m.Rejoined, Is.False, "le gros morceau ne bouge pas");
            Assert.That(m.FinalArea, Is.EqualTo(4 * (4 - 0.51)).Within(1e-9));
            Assert.That(m.Ejected.Count, Is.EqualTo(1));

            // b) La droite t = +w/2 (x = −0,15) ne coupe pas le contour : rien à rassembler.
            var c2 = _cutter.Cut(sq, V(0.1, 0), V(0, 1), 0.5);
            Assert.That(c2.IsSuccess, Is.True, c2.Refusal.ToString());
            Assert.That(c2.Kind, Is.EqualTo(CutKind.Notch));
            var m2 = _merger.Merge(c2);
            Assert.That(m2.FinalArea, Is.EqualTo(4 * (4 - 0.35)).Within(1e-9));
        }

        // 4. Forme concave : encoche dans la galerie — plus de 2 intersections — GeneralCut maison.
        [Test]
        public void Row04_ConcaveShape_GeneralCutRemovesOnlyTheGallery()
        {
            var comb = new Polygon(TestShapes.Comb(4)); // 4 dents ; l'axe y = 2 traverse les 4.
            double before = Predicates.SignedArea(comb);
            var c = _cutter.Cut(comb, V(0, 2), V(1, 0), 0.5);
            Assert.That(c.IsSuccess, Is.True, c.Refusal.ToString());
            Assert.That(c.FromGeneralCut, Is.True);
            Assert.That(c.UsedFallback, Is.False, "solution maison, sans Clipper2");
            Assert.That(c.DestroyedArea, Is.EqualTo(0.5).Within(1e-9), "seule la galerie de la première dent disparaît");
            var m = _merger.Merge(c);
            Assert.That(m.IsSuccess, Is.True, m.Refusal.ToString());
            Assert.That(m.Rejoined, Is.True);
            Assert.That(m.FinalArea, Is.EqualTo(before - 0.5).Within(1e-9));
        }

        // 5. 3 morceaux ou plus — résultat multiple — garder les 2 plus grands de part et d'autre ; les autres : débris.
        [Test]
        public void Row05_ThreePieces_KeepTheLargestOnEachSide()
        {
            // Épine y ∈ [0, 1] ; dents vers le bas x ∈ [1, 2] (petite) et [5, 6] (grande) ; dent vers le haut x ∈ [4,5 ; 6,5].
            var p = new Polygon(TestShapes.Poly(0, 0, 1, 0, 1, -2, 2, -2, 2, 0, 5, 0, 5, -3, 6, -3, 6, 0, 10, 0,
                                                10, 1, 6.5, 1, 6.5, 4, 4.5, 4, 4.5, 1, 0, 1));
            var c = _cutter.Cut(p, V(0, 0.5), V(1, 0), 1.2); // bande y ∈ [−0,1 ; 1,1] : avale l'épine
            Assert.That(c.IsSuccess, Is.True, c.Refusal.ToString());
            Assert.That(c.Kind, Is.EqualTo(CutKind.Split));
            Assert.That(c.Debris.Count, Is.EqualTo(1), "la petite dent est éjectée");
            Assert.That(Predicates.SignedArea(c.Debris[0]), Is.EqualTo(1.9).Within(1e-9));
            Assert.That(c.AreaA + c.AreaB, Is.EqualTo(2.9 + 5.8).Within(1e-9));
            var m = _merger.Merge(c);
            Assert.That(m.IsSuccess, Is.True, m.Refusal.ToString());
            Assert.That(m.Rejoined, Is.True);
            Assert.That(m.FinalArea, Is.EqualTo(8.7).Within(1e-9));
        }

        // 6. Chevauchement après translation — un arc de A croise un arc de B — ResolveOverlap : contour extérieur,
        //    aire en trop non comptée (maison d'abord, union Clipper2 en repli).
        [Test]
        public void Row06_OverlapAfterTranslation_ResolveOverlapKeepsTheOuterContour()
        {
            var p = Hook(2.9); // le pilier (A, +0,25) et le surplomb (B, −0,25) se recouvrent sur 1 × 0,4
            var noFallback = _merger.Merge(_cutter.Cut(p, V(0, 1), V(1, 0), 0.5));
            Assert.That(noFallback.Refusal, Is.EqualTo(DrillRefusal.Overlap), "sans repli : refus, ancien contour gardé");

            var m = Drill(p, V(0, 1), V(1, 0), 0.5, WithFallback());
            Assert.That(m.UsedFallback, Is.True);
            // A = 4,05 ; B = 5,75 ; recouvrement 0,4 non compté ; poche fermée 2 × 2,3 = 4,6 comblée (ligne 7).
            Assert.That(m.FinalArea, Is.EqualTo(4.05 + 5.75 - 0.4 + 4.6).Within(1e-3));
        }

        // 7. Poche fermée (trou) après union — contour intérieur dans le résultat — V1 : poche comblée, aire recalculée.
        [Test]
        public void Row07_ClosedPocketAfterUnion_IsFilled()
        {
            var p = Hook(2.5); // écart pilier-surplomb = w : ils se touchent après translation et ferment une poche
            var m = Drill(p, V(0, 1), V(1, 0), 0.5, WithFallback());
            Assert.That(m.UsedFallback, Is.True);
            Assert.That(m.FinalArea, Is.EqualTo(3.65 + 5.75 + 4.6).Within(1e-3), "poche de 4,6 comblée");
        }

        // 8. Morceaux qui ne se touchent plus — partie commune des cordes ≤ ε — garder le plus grand, éjecter l'autre.
        [Test]
        public void Row08_PiecesNoLongerTouching_KeepTheLargest()
        {
            // Parallélogramme très incliné : les cordes [−0,6 ; 0,4] et [0,6 ; 1,6] ne se recouvrent pas.
            var p = new Polygon(TestShapes.Poly(0, 0, 1, 0, 13, 4, 12, 4));
            var c = _cutter.Cut(p, V(6, 2), V(1, 0), 0.4);
            Assert.That(c.IsSuccess, Is.True, c.Refusal.ToString());
            var m = _merger.Merge(c);
            Assert.That(m.IsSuccess, Is.True, m.Refusal.ToString());
            Assert.That(m.Rejoined, Is.False);
            Assert.That(m.Ejected.Count, Is.EqualTo(1));
            Assert.That(m.FinalArea, Is.EqualTo(System.Math.Max(c.AreaA, c.AreaB)).Within(1e-3));
        }

        // 9. Résultat invalide — un invariant échoue — annuler le forage, garder l'ancien contour (et journaliser :
        //    voir PlanetDrillTests pour le journal côté Planet).
        [Test]
        public void Row09_InvalidResult_IsRefusedWithoutAContour()
        {
            var p = Hook(2.9);
            var s = new DrillSettings { Fallback = new BowTieBooleanOps() };
            var c = _cutter.Cut(p, V(0, 1), V(1, 0), 0.5, s);
            Assert.That(c.IsSuccess, Is.True);
            var m = _merger.Merge(c);
            Assert.That(m.Refusal, Is.EqualTo(DrillRefusal.InvalidResult));
            Assert.That(m.Polygon, Is.Null);
        }

        // 10. Cœur dans un morceau éjecté — test d'appartenance du noyau — forage refusé.
        [Test]
        public void Row10_CoreInAnEjectedPiece_IsRefused()
        {
            var sq = new Polygon(TestShapes.Square(4));
            var splinter = _cutter.Cut(sq, V(0.26, 0), V(0, 1), 0.5, new DrillSettings { ProtectedPoint = V(0.005, 2) });
            Assert.That(splinter.Refusal, Is.EqualTo(DrillRefusal.CoreEjected));

            var p = new Polygon(TestShapes.Poly(0, 0, 1, 0, 13, 4, 12, 4));
            var probe = _cutter.Cut(p, V(6, 2), V(1, 0), 0.4);
            Polygon smaller = probe.AreaA < probe.AreaB ? probe.PieceAWorld() : probe.PieceBWorld();
            Vector2d inside = (smaller[0] + smaller[1] + smaller[2]) * (1.0 / 3);
            var c = _cutter.Cut(p, V(6, 2), V(1, 0), 0.4, new DrillSettings { ProtectedPoint = inside });
            Assert.That(_merger.Merge(c).Refusal, Is.EqualTo(DrillRefusal.CoreEjected));
        }

        /// <summary>Faux repli qui renvoie un nœud papillon : sert à provoquer un résultat invalide.</summary>
        private sealed class BowTieBooleanOps : IPolygonBooleanOps
        {
            private static List<List<Vector2d>> BowTie() =>
                new List<List<Vector2d>> { new List<Vector2d> { V(0, 0), V(2, 2), V(2, 0), V(0, 2), V(-1, 1) } };

            public List<List<Vector2d>> Difference(IReadOnlyList<Vector2d> subject, IReadOnlyList<Vector2d> clip) => BowTie();
            public List<List<Vector2d>> Union(IReadOnlyList<Vector2d> a, IReadOnlyList<Vector2d> b) => BowTie();
        }
    }
}
