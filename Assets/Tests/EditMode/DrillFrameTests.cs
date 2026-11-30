using System;
using System.Collections.Generic;
using NUnit.Framework;
using Topiaire.Core;

namespace Topiaire.Tests.EditMode
{
    /// <summary>CdC §5.2 étapes 1 à 4 : repère (s, t), sortie, intersections avec t = c.</summary>
    public class DrillFrameTests
    {
        private static Vector2d V(double x, double y) => new Vector2d(x, y);
        private readonly List<Vector2d> _local = new List<Vector2d>();
        private readonly List<Crossing> _crossings = new List<Crossing>();

        private static void AssertClose(Vector2d actual, Vector2d expected, double tol = 1e-9, string msg = "")
        {
            Assert.That((actual - expected).Length, Is.LessThan(tol), msg + " attendu " + expected + ", obtenu " + actual);
        }

        // ---------- ToLocal / ToWorld ----------

        [Test]
        public void Frame_AxisSIsTheNormalizedDirection_AxisTIsRotatedByPlus90()
        {
            var f = new DrillFrame(V(1, 2), V(0, 5));
            AssertClose(f.S, V(0, 1));
            AssertClose(f.T, V(-1, 0));
            AssertClose(f.ToLocal(V(1, 2)), V(0, 0), msg: "E est l'origine");
            AssertClose(f.ToLocal(V(1, 3)), V(1, 0), msg: "E + d̂ -> (1, 0)");
            AssertClose(f.ToLocal(V(0, 2)), V(0, 1), msg: "E + t̂ -> (0, 1)");
        }

        [Test]
        public void Frame_ZeroDirectionIsAProgrammingError()
        {
            Assert.Throws<ArgumentException>(() => new DrillFrame(V(0, 0), V(0, 0)));
        }

        [Test]
        public void ToLocalThenToWorld_IsTheIdentity()
        {
            var rng = new Random(7);
            for (int k = 0; k < 1000; k++)
            {
                var f = new DrillFrame(V(rng.NextDouble() * 20 - 10, rng.NextDouble() * 20 - 10),
                                       V(rng.NextDouble() * 2 - 1, rng.NextDouble() * 2 - 1 + 1e-3));
                var p = V(rng.NextDouble() * 20 - 10, rng.NextDouble() * 20 - 10);
                AssertClose(f.ToWorld(f.ToLocal(p)), p, 1e-9);
            }
        }

        [Test]
        public void ToLocal_PreservesAreaAndOrientation()
        {
            var star = TestShapes.Star(9);
            var f = new DrillFrame(V(0.3, -0.7), V(0.6, 0.8));
            f.ToLocal(star, _local);
            Assert.That(Predicates.SignedArea(_local), Is.EqualTo(Predicates.SignedArea(star)).Within(1e-9));
        }

        // ---------- TryFindExit ----------

        [Test]
        public void TryFindExit_Square()
        {
            var sq = TestShapes.Square(4);
            var f = new DrillFrame(V(0, 2), V(1, 0));
            f.ToLocal(sq, _local);
            Assert.That(f.TryFindExit(_local, out double sExit, out int edge), Is.True);
            Assert.That(sExit, Is.EqualTo(4).Within(1e-12));
            Assert.That(edge, Is.EqualTo(1), "arête (4,0)->(4,4)");
        }

        [Test]
        public void TryFindExit_TakesTheFirstExitInAConcaveShape()
        {
            // L : en montant depuis (1.5, 0), le rayon sort par le fond de l'encoche y = 1.
            var l = TestShapes.LShape();
            var f = new DrillFrame(V(1.5, 0), V(0, 1));
            f.ToLocal(l, _local);
            Assert.That(f.TryFindExit(_local, out double sExit, out _), Is.True);
            Assert.That(sExit, Is.EqualTo(1).Within(1e-12));
        }

        [Test]
        public void TryFindExit_RayThroughAVertexIsCountedOnce()
        {
            // Le rayon vertical depuis (1, 0) passe exactement par le sommet (1, 1).
            var tri = TestShapes.Poly(0, 0, 2, 0, 1, 1);
            var f = new DrillFrame(V(1, 0), V(0, 1));
            f.ToLocal(tri, _local);
            Assert.That(f.TryFindExit(_local, out double sExit, out _), Is.True);
            Assert.That(sExit, Is.EqualTo(1).Within(1e-12));
        }

        [Test]
        public void TryFindExit_OutwardDirectionFindsNothing()
        {
            var sq = TestShapes.Square(4);
            var f = new DrillFrame(V(0, 2), V(-1, 0));
            f.ToLocal(sq, _local);
            Assert.That(f.TryFindExit(_local, out _, out _), Is.False);
        }

        // ---------- Crossings ----------

        [Test]
        public void Crossings_SortedBySWithExactT()
        {
            var sq = TestShapes.Square(4);
            var f = new DrillFrame(V(0, 2), V(1, 0)); // t = y − 2
            f.ToLocal(sq, _local);
            Assert.That(DrillFrame.Crossings(_local, -0.5, _crossings), Is.EqualTo(2));
            Assert.That(_crossings[0].S, Is.EqualTo(0).Within(1e-12));
            Assert.That(_crossings[1].S, Is.EqualTo(4).Within(1e-12));
            Assert.That(_crossings[0].Point.Y, Is.EqualTo(-0.5), "t vaut exactement c");
            Assert.That(_crossings[0].Edge, Is.EqualTo(3));
            Assert.That(_crossings[1].Edge, Is.EqualTo(1));
        }

        [Test]
        public void Crossings_LinePassingThroughAVertexCountsOnce()
        {
            // Losange : la droite y = 0 (t = c) passe par les sommets (−1, 0) et (1, 0).
            var diamond = TestShapes.Poly(0, -1, 1, 0, 0, 1, -1, 0);
            var f = new DrillFrame(V(0, -1), V(0, 1)); // s = y + 1, t = −x
            f.ToLocal(diamond, _local);
            Assert.That(DrillFrame.Crossings(_local, 0, _crossings), Is.EqualTo(2), "x = 0 traverse en 2 points");
            f = new DrillFrame(V(-1, 0), V(1, 0)); // t = y
            f.ToLocal(diamond, _local);
            Assert.That(DrillFrame.Crossings(_local, 0, _crossings), Is.EqualTo(2), "y = 0 passe par 2 sommets : 2 intersections, pas 4");
        }

        [Test]
        public void Crossings_LineOnAnEdgeGivesNoDivisionAndNoCrossing()
        {
            var sq = TestShapes.Square(4);
            var f = new DrillFrame(V(0, 2), V(1, 0)); // t = y − 2 ; t = −2 est l'arête du bas
            f.ToLocal(sq, _local);
            Assert.That(DrillFrame.Crossings(_local, -2, _crossings), Is.EqualTo(0));
        }

        [Test]
        public void Crossings_NearlyParallelEdgeUsesNoDivision()
        {
            // L'arête du bas monte de 0,001 sur 2 : |Δt| < ε. Le point est pris sur l'arête, à t = c exactement.
            var p = TestShapes.Poly(0, 0, 2, 0.001, 2, 2, 0, 2);
            var f = new DrillFrame(V(0, 1), V(1, 0)); // t = y − 1
            f.ToLocal(p, _local);
            Assert.That(DrillFrame.Crossings(_local, -0.9996, _crossings), Is.EqualTo(2));
            var c = _crossings[1];
            Assert.That(c.Edge, Is.EqualTo(0));
            Assert.That(c.Point.Y, Is.EqualTo(-0.9996));
            Assert.That(c.S, Is.InRange(0.0, 2.0), "sur l'étendue de l'arête");
            Assert.That(double.IsNaN(c.S) || double.IsInfinity(c.S), Is.False);
        }

        [Test]
        public void Crossings_ConcaveShapeHasMoreThanTwo()
        {
            var comb = TestShapes.Comb(4);
            var f = new DrillFrame(V(0, 2), V(1, 0)); // horizontale à travers les dents
            f.ToLocal(comb, _local);
            Assert.That(DrillFrame.Crossings(_local, 0.25, _crossings), Is.EqualTo(8));
            for (int i = 1; i < _crossings.Count; i++)
                Assert.That(_crossings[i].S, Is.GreaterThanOrEqualTo(_crossings[i - 1].S), "triées par s");
        }
    }
}
