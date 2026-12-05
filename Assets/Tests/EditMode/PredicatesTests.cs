using NUnit.Framework;
using Topiaire.Core;

namespace Topiaire.Tests.EditMode
{
    public class PredicatesTests
    {
        private static Vector2d V(double x, double y) => new Vector2d(x, y);

        [Test]
        public void Orientation_SignGivesTheTurnDirection()
        {
            Assert.That(Predicates.OrientationSign(V(0, 0), V(1, 0), V(1, 1)), Is.EqualTo(1), "gauche");
            Assert.That(Predicates.OrientationSign(V(0, 0), V(1, 0), V(1, -1)), Is.EqualTo(-1), "droite");
            Assert.That(Predicates.OrientationSign(V(0, 0), V(1, 0), V(2, 0)), Is.EqualTo(0), "colinéaire");
        }

        [Test]
        public void Orientation_GridPointsThatAreCollinearGiveZeroDespiteBinaryRounding()
        {
            // 0.1, 0.3, 0.7... ne sont pas exacts en binaire : le produit vectoriel brut peut ne pas valoir 0.
            var a = PolygonUtils.Snap(V(0.1, 0.3));
            var b = PolygonUtils.Snap(V(0.2, 0.5));
            var c = PolygonUtils.Snap(V(0.3, 0.7));
            Assert.That(Predicates.OrientationSign(a, b, c), Is.EqualTo(0));
        }

        [Test]
        public void Orientation_SmallestNonZeroGridTurnIsDetected()
        {
            // Plus petit virage possible sur la grille : produit vectoriel = grille² = 1e-6.
            var a = V(0, 0);
            var b = PolygonUtils.Snap(V(0.001, 0));
            var c = PolygonUtils.Snap(V(0.001, 0.001));
            Assert.That(Predicates.OrientationSign(a, b, c), Is.EqualTo(1));
        }

        [Test]
        public void SignedArea_IsPositiveForCounterClockwise()
        {
            Assert.That(Predicates.SignedArea(TestShapes.Square(2)), Is.EqualTo(4).Within(1e-12));
            Assert.That(Predicates.SignedArea(TestShapes.Reversed(TestShapes.Square(2))), Is.EqualTo(-4).Within(1e-12));
            Assert.That(Predicates.SignedArea(TestShapes.LShape()), Is.EqualTo(3).Within(1e-12));
        }

        [Test]
        public void PointInPolygon_HandlesTheConcaveNotch()
        {
            var l = TestShapes.LShape();
            Assert.That(Predicates.PointInPolygon(V(0.5, 0.5), l), Is.True);
            Assert.That(Predicates.PointInPolygon(V(0.5, 1.5), l), Is.True);
            Assert.That(Predicates.PointInPolygon(V(1.5, 1.5), l), Is.False, "dans l'encoche");
            Assert.That(Predicates.PointInPolygon(V(3, 0.5), l), Is.False);
            Assert.That(Predicates.PointInPolygon(V(-1, 1), l), Is.False);
        }

        [Test]
        public void PointInPolygon_RayThroughAVertexIsCountedOnce()
        {
            // Le rayon horizontal depuis (0.5, 1) passe par le sommet (1, 1) de L.
            var l = TestShapes.LShape();
            Assert.That(Predicates.PointInPolygon(V(0.5, 1), l), Is.True);
            // Point extérieur à gauche, juste au-dessus de l'arête (1,1)-(2,1) : 2 traversées.
            Assert.That(Predicates.PointInPolygon(V(-1, 1.0001), l), Is.False);
        }

        [Test]
        public void PointInTriangle_IncludesTheBoundary()
        {
            var a = V(0, 0); var b = V(2, 0); var c = V(0, 2);
            Assert.That(Predicates.PointInTriangle(V(0.5, 0.5), a, b, c), Is.True);
            Assert.That(Predicates.PointInTriangle(V(1, 1), a, b, c), Is.True, "sur l'hypoténuse");
            Assert.That(Predicates.PointInTriangle(V(0, 0), a, b, c), Is.True, "sur un sommet");
            Assert.That(Predicates.PointInTriangle(V(1.1, 1.1), a, b, c), Is.False);
        }

        [Test]
        public void SegmentsIntersect_ProperCrossing()
        {
            Assert.That(Predicates.SegmentsIntersect(V(0, 0), V(2, 2), V(0, 2), V(2, 0)), Is.True);
        }

        [Test]
        public void SegmentsIntersect_TouchingCountsAsIntersection()
        {
            Assert.That(Predicates.SegmentsIntersect(V(0, 0), V(2, 0), V(1, 0), V(1, 3)), Is.True, "extrémité sur le segment");
            Assert.That(Predicates.SegmentsIntersect(V(0, 0), V(1, 0), V(1, 0), V(2, 5)), Is.True, "extrémités communes");
        }

        [Test]
        public void SegmentsIntersect_CollinearCases()
        {
            Assert.That(Predicates.SegmentsIntersect(V(0, 0), V(2, 0), V(1, 0), V(3, 0)), Is.True, "chevauchement");
            Assert.That(Predicates.SegmentsIntersect(V(0, 0), V(1, 0), V(2, 0), V(3, 0)), Is.False, "disjoints alignés");
        }

        [Test]
        public void SegmentsIntersect_SeparatedOrParallel()
        {
            Assert.That(Predicates.SegmentsIntersect(V(0, 0), V(1, 0), V(0, 1), V(1, 1)), Is.False, "parallèles");
            Assert.That(Predicates.SegmentsIntersect(V(0, 0), V(1, 1), V(2, 0), V(3, -5)), Is.False, "séparés");
            Assert.That(Predicates.SegmentsIntersect(V(0, 0), V(2, 0), V(1, 0.001), V(1, 3)), Is.False, "frôle sans toucher");
        }
    }
}
