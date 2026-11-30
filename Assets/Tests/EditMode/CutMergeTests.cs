using System;
using System.Collections.Generic;
using NUnit.Framework;
using Topiaire.Core;

namespace Topiaire.Tests.EditMode
{
    /// <summary>CdC §5.2 et §5.3, cas simple : Cut (séparation) puis Merge (soudure).</summary>
    public class CutMergeTests
    {
        private static Vector2d V(double x, double y) => new Vector2d(x, y);
        private readonly PlanetCutter _cutter = new PlanetCutter();
        private readonly PlanetMerger _merger = new PlanetMerger();

        private static bool HasVertexNear(Polygon p, Vector2d v, double tol = 1e-9)
        {
            for (int i = 0; i < p.Count; i++)
                if ((p[i] - v).Length <= tol) return true;
            return false;
        }

        // ---------- Cut ----------

        [Test]
        public void Cut_SquareGivesTwoRectangles()
        {
            var c = _cutter.Cut(new Polygon(TestShapes.Square(4)), V(0, 2), V(1, 0), 1);
            Assert.That(c.IsSuccess, Is.True, c.Refusal.ToString());
            Assert.That(c.SExit, Is.EqualTo(4).Within(1e-12));
            Assert.That(c.AreaBefore, Is.EqualTo(16).Within(1e-9));
            Assert.That(c.AreaA, Is.EqualTo(6).Within(1e-9));
            Assert.That(c.AreaB, Is.EqualTo(6).Within(1e-9));
            Assert.That(c.DestroyedArea, Is.EqualTo(4).Within(1e-9));

            // Arc A : de a0 (côté entrée) à a1 (côté sortie), sur t = −w/2 aux extrémités.
            Assert.That(c.ArcA[0].X, Is.EqualTo(0).Within(1e-12));
            Assert.That(c.ArcA[c.ArcA.Count - 1].X, Is.EqualTo(4).Within(1e-12));
            Assert.That(c.ArcA[0].Y, Is.EqualTo(-0.5));
            // Arc B : de b1 (côté sortie) à b0 (côté entrée), sur t = +w/2.
            Assert.That(c.ArcB[0].X, Is.EqualTo(4).Within(1e-12));
            Assert.That(c.ArcB[c.ArcB.Count - 1].X, Is.EqualTo(0).Within(1e-12));
            Assert.That(c.ArcB[0].Y, Is.EqualTo(0.5));
        }

        [Test]
        public void Cut_PiecesAreCounterClockwiseAndOnTheirSide()
        {
            var c = _cutter.Cut(new Polygon(TestShapes.Star(10)), V(3, 0), V(-1, 0), 0.4);
            Assert.That(c.IsSuccess, Is.True, c.Refusal.ToString());
            Assert.That(Predicates.SignedArea(c.ArcA), Is.GreaterThan(0));
            Assert.That(Predicates.SignedArea(c.ArcB), Is.GreaterThan(0));
            foreach (var p in c.ArcA) Assert.That(p.Y, Is.LessThanOrEqualTo(-0.2 + 1e-12), "A est du côté t < 0");
            foreach (var p in c.ArcB) Assert.That(p.Y, Is.GreaterThanOrEqualTo(0.2 - 1e-12), "B est du côté t > 0");
        }

        [Test]
        public void Cut_DoesNotModifyItsInput()
        {
            var src = TestShapes.Square(4);
            var poly = new Polygon(src);
            _cutter.Cut(poly, V(0, 2), V(1, 0), 1);
            Assert.That(poly, Is.EqualTo(src));
        }

        [Test]
        public void Cut_RefusedWhenTheGalleryIsShorterThanTwiceItsWidth()
        {
            var c = _cutter.Cut(new Polygon(TestShapes.Square(1)), V(0, 0.5), V(1, 0), 0.6);
            Assert.That(c.Refusal, Is.EqualTo(DrillRefusal.TooShort));
        }

        [Test]
        public void Cut_RefusedWithoutExit()
        {
            var c = _cutter.Cut(new Polygon(TestShapes.Square(4)), V(0, 2), V(-1, 0), 1);
            Assert.That(c.Refusal, Is.EqualTo(DrillRefusal.NoExit));
        }

        [Test]
        public void Cut_MoreThanTwoCrossingsIsAComplexCase()
        {
            // Le peigne : chaque droite de coupe traverse les 4 dents (8 intersections). Traité en J3 (GeneralCut).
            var c = _cutter.Cut(new Polygon(TestShapes.Comb(4)), V(0, 2), V(1, 0), 0.5);
            Assert.That(c.Refusal, Is.EqualTo(DrillRefusal.ComplexCase));
        }

        [Test]
        public void Cut_InvalidWidthIsAProgrammingError()
        {
            var sq = new Polygon(TestShapes.Square(4));
            Assert.Throws<ArgumentOutOfRangeException>(() => _cutter.Cut(sq, V(0, 2), V(1, 0), 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => _cutter.Cut(sq, V(0, 2), V(1, 0), double.NaN));
        }

        // ---------- Merge ----------

        [Test]
        public void Merge_SquareGivesARectangleOfAreaAPlusB()
        {
            var c = _cutter.Cut(new Polygon(TestShapes.Square(4)), V(0, 2), V(1, 0), 1);
            var m = _merger.Merge(c);
            Assert.That(m.IsSuccess, Is.True, m.Refusal.ToString());
            Assert.That(m.Polygon.Count, Is.EqualTo(4), "les sommets colinéaires et soudés ont disparu");
            Assert.That(m.FinalArea, Is.EqualTo(12).Within(1e-9));
            Assert.That(m.RawRelativeAreaError, Is.LessThan(GeometryConstants.AreaTolerance));
            Assert.That(HasVertexNear(m.Polygon, V(0, 0.5)), Is.True);
            Assert.That(HasVertexNear(m.Polygon, V(4, 3.5)), Is.True);
        }

        [Test]
        public void Merge_UnequalChordsKeepBothSteps()
        {
            // Maison asymétrique forée verticalement : les cordes du haut diffèrent (a1 = 4,667, b1 = 4).
            var house = new Polygon(TestShapes.Poly(0, 0, 4, 0, 4, 3, 3, 5, 0, 3));
            var c = _cutter.Cut(house, V(2, 0), V(0, 1), 1);
            Assert.That(c.IsSuccess, Is.True, c.Refusal.ToString());
            Assert.That(c.AreaA + c.AreaB, Is.EqualTo(16 - 13.0 / 3).Within(1e-9));

            var m = _merger.Merge(c);
            Assert.That(m.IsSuccess, Is.True, m.Refusal.ToString());
            Assert.That(PolygonUtils.Validate(m.Polygon).IsValid, Is.True);
            Assert.That(m.ExpectedArea, Is.EqualTo(35.0 / 3).Within(1e-9));
            Assert.That(Math.Abs(m.FinalArea - m.ExpectedArea) / m.ExpectedArea, Is.LessThan(GeometryConstants.AreaTolerance));
            // Les deux décrochements : a1 et b1 restent, à x = 2 après rapprochement.
            Assert.That(HasVertexNear(m.Polygon, V(2, 4.667)), Is.True, "a1");
            Assert.That(HasVertexNear(m.Polygon, V(2, 4)), Is.True, "b1");
        }

        [Test]
        public void Merge_StepShorterThanEpsilonIsWelded()
        {
            // Toit presque plat : les deux cordes ne diffèrent que de 0,00025 < ε.
            var p = new Polygon(TestShapes.Poly(0, 0, 4, 0, 4, 3, 0, 3.001));
            var c = _cutter.Cut(p, V(2, 0), V(0, 1), 1);
            var m = _merger.Merge(c);
            Assert.That(m.IsSuccess, Is.True, m.Refusal.ToString());
            Assert.That(PolygonUtils.Validate(m.Polygon).IsValid, Is.True);
            Assert.That(m.Polygon.Count, Is.LessThanOrEqualTo(5));
        }

        [Test]
        public void Merge_RefusedWhenThePiecesNoLongerTouch()
        {
            // Parallélogramme très incliné : les cordes [−0,6 ; 0,4] et [0,6 ; 1,6] ne se recouvrent pas.
            var p = new Polygon(TestShapes.Poly(0, 0, 1, 0, 13, 4, 12, 4));
            var c = _cutter.Cut(p, V(6, 2), V(1, 0), 0.4);
            Assert.That(c.IsSuccess, Is.True, c.Refusal.ToString());
            var m = _merger.Merge(c);
            Assert.That(m.Refusal, Is.EqualTo(DrillRefusal.PiecesDisconnected));
            Assert.That(m.Polygon, Is.Null);
        }

        [Test]
        public void Merge_OfARefusedCutIsAProgrammingError()
        {
            var c = _cutter.Cut(new Polygon(TestShapes.Square(4)), V(0, 2), V(-1, 0), 1);
            Assert.Throws<InvalidOperationException>(() => _merger.Merge(c));
        }

        [Test]
        public void Merge_OutputIsOnTheGrid()
        {
            var c = _cutter.Cut(new Polygon(TestShapes.Star(11, 3, 2.9)), V(3, 0), V(-0.8, 0.6), 0.35);
            Assert.That(c.IsSuccess, Is.True, c.Refusal.ToString());
            var m = _merger.Merge(c);
            Assert.That(m.IsSuccess, Is.True, m.Refusal.ToString());
            foreach (var v in m.Polygon)
                Assert.That(PolygonUtils.Snap(v), Is.EqualTo(v));
        }

        [Test]
        public void Shift_TranslatesInTheLocalFrame()
        {
            var output = new List<Vector2d>();
            PlanetMerger.Shift(new[] { V(1, -1), V(2, -0.5) }, 0, 0.5, output);
            Assert.That(output, Is.EqualTo(new[] { V(1, -0.5), V(2, 0) }));
        }

        [Test]
        public void PiecesInWorld_AndShiftsMoveThemTogether()
        {
            var c = _cutter.Cut(new Polygon(TestShapes.Square(4)), V(0, 2), V(1, 0), 1);
            Assert.That(c.ShiftA, Is.EqualTo(V(0, 0.5)));
            Assert.That(c.ShiftB, Is.EqualTo(V(0, -0.5)));
            var a = c.PieceAWorld();
            Assert.That(Predicates.SignedArea(a), Is.EqualTo(6).Within(1e-9));
            foreach (var v in a) Assert.That(v.Y, Is.LessThanOrEqualTo(1.5 + 1e-9));
        }

        /// <summary>Régression trouvée par DrillRandomTests. Étoile, sortie où a1 et b1 sont à 0,001 l'un de l'autre : la pointe très fine se touchait après arrondi.</summary>
        [Test]
        public void Merge_ThinTipAtTheExitSurvivesRounding()
        {
            var p = new Polygon(TestShapes.Poly(2.359,0.793,3.808,1.359,2.412,2.523,2.191,3.97,1.165,2.243,1.537,3.384,1.379,4.123,1.033,3.852,0.434,4.449,-0.3,1.73,-0.865,3.338,-0.647,2.157,-1.891,3.812,-2.13,2.661,-2.787,2.189,-2.833,-1.324,-2.563,-1.228,-2.719,-1.612,-1.819,-1.925,-0.96,-1.411,0.726,-3.747,0.553,-2.719,2.253,-3.563,0.921,-1.038,1.742,-1.791));
            Assert.That(PolygonUtils.Validate(p).IsValid, Is.True);
            var c = _cutter.Cut(p, V(-2.2486454457262974,2.5757630892194636), V(0.583457737111462,-0.81214350271659008), 0.25308367989635266);
            Assert.That(c.IsSuccess, Is.True, c.Refusal.ToString());
            var m = _merger.Merge(c);
            Assert.That(m.IsSuccess, Is.True, m.Refusal.ToString());
            Assert.That(PolygonUtils.Validate(m.Polygon).IsValid, Is.True);
            Assert.That(m.RawRelativeAreaError, Is.LessThan(GeometryConstants.AreaTolerance));
        }

        /// <summary>Régression trouvée par DrillRandomTests. Arête posée exactement sur la droite t = −w/2 près de l'entrée : pic sur la jonction, qui se touchait après arrondi.</summary>
        [Test]
        public void Merge_EdgeLyingOnTheCutLineSurvivesRounding()
        {
            var p = new Polygon(TestShapes.Poly(3.549,3.223,2.756,3.756,1.082,4.143,0.897,4.153,-0.127,4.092,-0.98,3.888,-1.181,3.818,-1.512,3.683,-2.761,2.909,-2.816,2.862,-3.073,2.629,-4.257,0.948,-4.513,0.217,-4.587,0.22,-4.691,-0.352,-4.695,-0.392,-4.715,-0.648,-4.717,-0.783,-4.663,-0.784,-4.547,-0.999,-4.532,-1.026,-4.496,-1.093,-4.456,-1.072,-4.332,-1.305,-4.341,-1.311,-4.036,-1.879,-4.084,-1.917,-3.475,-3.051,-2.163,-3.706,-1.558,-3.873,2.574,-3.106,3.448,-2.394,3.706,-2.117,4.141,-1.542,4.186,-1.471,4.627,-0.621,4.799,-0.101,4.861,-0.103,4.87,0.128,4.897,0.807,4.627,1.306,4.636,1.544,4.467,2.242,4.446,2.298,4.367,2.51,4.124,2.931,3.963,3.211,3.839,3.368,3.834,3.364,3.826,3.372));
            Assert.That(PolygonUtils.Validate(p).IsValid, Is.True);
            var c = _cutter.Cut(p, V(3.9438141992949949,3.2352916992797245), V(-0.78475480243037621,-0.61980634077303642), 0.33779262739130889);
            Assert.That(c.IsSuccess, Is.True, c.Refusal.ToString());
            var m = _merger.Merge(c);
            Assert.That(m.IsSuccess, Is.True, m.Refusal.ToString());
            Assert.That(PolygonUtils.Validate(m.Polygon).IsValid, Is.True);
            Assert.That(m.RawRelativeAreaError, Is.LessThan(GeometryConstants.AreaTolerance));
        }
    }
}
