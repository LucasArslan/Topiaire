using System.Collections.Generic;
using NUnit.Framework;
using Topiaire.Core;

namespace Topiaire.Tests.EditMode
{
    /// <summary>CdC §1.1 : Arc (arcs cycliques) et Clean (soudure, colinéaires, arêtes dégénérées).</summary>
    public class ArcAndCleanTests
    {
        private static Vector2d V(double x, double y) => new Vector2d(x, y);
        private readonly List<Vector2d> _out = new List<Vector2d>();

        // ---------- Arc ----------

        [Test]
        public void Arc_CollectsTheVerticesBetweenTwoCrossings()
        {
            var sq = TestShapes.Square(4);
            var from = new Crossing(3, V(0, 1));   // sur l'arête 3 : (0,4) -> (0,0)
            var to = new Crossing(1, V(4, 1));     // sur l'arête 1 : (4,0) -> (4,4)
            PolygonUtils.Arc(sq, from, to, _out);
            Assert.That(_out, Is.EqualTo(new[] { V(0, 1), V(0, 0), V(4, 0), V(4, 1) }));
        }

        [Test]
        public void Arc_WrapsThroughIndexZero()
        {
            // Test dédié exigé par le CdC §1.4 : l'arc passe par l'indice 0.
            var sq = TestShapes.Square(4);
            var from = new Crossing(2, V(2, 4));   // arête 2 : (4,4) -> (0,4)
            var to = new Crossing(0, V(2, 0));     // arête 0 : (0,0) -> (4,0)
            PolygonUtils.Arc(sq, from, to, _out);
            Assert.That(_out, Is.EqualTo(new[] { V(2, 4), V(0, 4), V(0, 0), V(2, 0) }));
        }

        [Test]
        public void Arc_BetweenAdjacentEdges()
        {
            var sq = TestShapes.Square(4);
            PolygonUtils.Arc(sq, new Crossing(3, V(0, 1)), new Crossing(0, V(1, 0)), _out);
            Assert.That(_out, Is.EqualTo(new[] { V(0, 1), V(0, 0), V(1, 0) }));
        }

        [Test]
        public void Arc_FromTheLastEdgeToTheFirst()
        {
            var tri = TestShapes.Poly(0, 0, 4, 0, 0, 4);
            PolygonUtils.Arc(tri, new Crossing(2, V(0, 2)), new Crossing(0, V(2, 0)), _out);
            Assert.That(_out, Is.EqualTo(new[] { V(0, 2), V(0, 0), V(2, 0) }));
        }

        // ---------- Clean ----------

        [Test]
        public void Clean_LeavesAValidPolygonUnchanged()
        {
            var star = TestShapes.Star(7);
            PolygonUtils.Clean(star, GeometryConstants.Epsilon, _out);
            Assert.That(_out, Is.EqualTo(star));
        }

        [Test]
        public void Clean_RemovesDuplicatesIncludingLastEqualsFirst()
        {
            var loop = new List<Vector2d> { V(0, 0), V(0, 0), V(2, 0), V(2, 2), V(2, 2), V(0, 2), V(0, 0) };
            PolygonUtils.Clean(loop, GeometryConstants.Epsilon, _out);
            Assert.That(_out, Is.EqualTo(new[] { V(0, 0), V(2, 0), V(2, 2), V(0, 2) }));
        }

        [Test]
        public void Clean_WeldsVerticesCloserThanEpsilon()
        {
            // (2, 1) et (2.001, 1.001) : 0,0014 < ε -> soudés (le premier est gardé).
            var loop = TestShapes.Poly(0, 0, 2, 0, 2, 1, 2.001, 1.001, 2, 2, 0, 2);
            PolygonUtils.Clean(loop, GeometryConstants.Epsilon, _out);
            Assert.That(_out.Count, Is.EqualTo(4), "soudure puis suppression du colinéaire (2, 1)");
            Assert.That(PolygonUtils.Validate(_out).IsValid, Is.True);
        }

        [Test]
        public void Clean_KeepsVerticesExactlyEpsilonApart()
        {
            // (3, 1) -> (3.002, 1) mesure exactement ε : l'arête est gardée, malgré l'arrondi binaire de 3.002.
            var loop = TestShapes.Poly(0, 0, 3, 0, 3, 1, 3.002, 1, 3, 2, 0, 2);
            Assert.That(PolygonUtils.Validate(loop).IsValid, Is.True, PolygonUtils.Validate(loop).ToString());
            PolygonUtils.Clean(loop, GeometryConstants.Epsilon, _out);
            Assert.That(_out.Count, Is.EqualTo(6));
            Assert.That(_out.Contains(V(3.002, 1)), Is.True);
        }

        [Test]
        public void Clean_RemovesCollinearVertices()
        {
            var loop = TestShapes.Poly(0, 0, 1, 0, 2, 0, 2, 1, 2, 2, 1, 2, 0, 2, 0, 1);
            PolygonUtils.Clean(loop, GeometryConstants.Epsilon, _out);
            Assert.That(_out, Is.EqualTo(new[] { V(0, 0), V(2, 0), V(2, 2), V(0, 2) }));
        }

        [Test]
        public void Clean_RemovesACollinearVertexAtIndexZero()
        {
            var loop = TestShapes.Poly(1, 0, 2, 0, 2, 2, 0, 2, 0, 0);
            PolygonUtils.Clean(loop, GeometryConstants.Epsilon, _out);
            Assert.That(_out.Count, Is.EqualTo(4));
            Assert.That(_out.Contains(V(1, 0)), Is.False);
            Assert.That(PolygonUtils.Validate(_out).IsValid, Is.True);
        }

        [Test]
        public void Clean_RemovesASpikeAndTheShortEdgeItLeaves()
        {
            // Pic aller-retour (2,0) -> (3,0) -> (2.001,0) : on retire le pic, puis on soude les deux bases.
            var loop = TestShapes.Poly(0, 0, 2, 0, 3, 0, 2.001, 0, 4, 0, 4, 2, 0, 2);
            PolygonUtils.Clean(loop, GeometryConstants.Epsilon, _out);
            Assert.That(PolygonUtils.Validate(_out).IsValid, Is.True, PolygonUtils.Validate(_out).ToString());
            Assert.That(_out.Count, Is.EqualTo(4));
            Assert.That(Predicates.SignedArea(_out), Is.EqualTo(8).Within(1e-9));
        }

        [Test]
        public void Clean_RemovesANeedleThinnerThanEpsilon()
        {
            // Pointe (3,2) -> (1, 2.001) -> (2.9, 2) : épaisseur 5e-5, elle ne survivrait pas à l'arrondi.
            var loop = TestShapes.Poly(0, 0, 4, 0, 4, 2, 3, 2, 1, 2.001, 2.9, 2, 0, 2);
            PolygonUtils.Clean(loop, GeometryConstants.Epsilon, _out);
            Assert.That(_out, Is.EqualTo(new[] { V(0, 0), V(4, 0), V(4, 2), V(0, 2) }));
        }

        [Test]
        public void Clean_KeepsASharpButThickStarPoint()
        {
            // Pointe aiguë mais épaisse (10° sur 1 unité : 0,17 >> ε) : elle reste.
            var loop = TestShapes.Poly(0, 0, 4, 0, 4, 2, 2.2, 2, 2, 3, 2.026, 2, 0, 2);
            PolygonUtils.Clean(loop, GeometryConstants.Epsilon, _out);
            Assert.That(_out.Count, Is.EqualTo(7));
        }

        [Test]
        public void Clean_DoesNotModifyItsInputAndKeepsCounterClockwise()
        {
            var loop = TestShapes.Poly(0, 0, 1, 0, 2, 0, 2, 2, 0, 2);
            var copy = new List<Vector2d>(loop);
            var poly = PolygonUtils.Clean(loop, GeometryConstants.Epsilon);
            Assert.That(loop, Is.EqualTo(copy));
            Assert.That(Predicates.SignedArea(poly), Is.GreaterThan(0));
        }

        [Test]
        public void Clean_CanCollapseADegenerateLoop()
        {
            var loop = TestShapes.Poly(0, 0, 1, 0, 2, 0, 1, 0);
            PolygonUtils.Clean(loop, GeometryConstants.Epsilon, _out);
            Assert.That(_out.Count, Is.LessThan(3), "un contour plat disparaît ; Validate le refusera");
        }

        // ---------- Utilitaires de forage ----------

        [Test]
        public void InwardNormal_PointsInsideACounterClockwiseContour()
        {
            var sq = TestShapes.Square(2);
            Assert.That(PolygonUtils.InwardNormal(sq, 0), Is.EqualTo(V(0, 1)));
            Assert.That(PolygonUtils.InwardNormal(sq, 1), Is.EqualTo(V(-1, 0)));
            Assert.That(PolygonUtils.InwardNormal(sq, 3), Is.EqualTo(V(1, 0)));
        }

        [Test]
        public void ClosestPointOnContour_ProjectsOnTheNearestEdge()
        {
            var sq = TestShapes.Square(2);
            var p = PolygonUtils.ClosestPointOnContour(sq, V(1, -3), out int edge, out double t);
            Assert.That(p, Is.EqualTo(V(1, 0)));
            Assert.That(edge, Is.EqualTo(0));
            Assert.That(t, Is.EqualTo(0.5).Within(1e-12));
            p = PolygonUtils.ClosestPointOnContour(sq, V(1.9, 1), out edge, out _);
            Assert.That(edge, Is.EqualTo(1));
            Assert.That(p.X, Is.EqualTo(2));
        }
    }
}
