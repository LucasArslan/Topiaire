using System;
using NUnit.Framework;
using Topiaire.Core;

namespace Topiaire.Tests.EditMode
{
    /// <summary>Les 5 invariants du CdC §5.1, un test par invariant, plus des formes valides.</summary>
    public class ValidateTests
    {
        [Test]
        public void ValidShapesPass()
        {
            Assert.That(PolygonUtils.Validate(TestShapes.Square()).IsValid, Is.True);
            Assert.That(PolygonUtils.Validate(TestShapes.LShape()).IsValid, Is.True);
            Assert.That(PolygonUtils.Validate(TestShapes.Star(12)).IsValid, Is.True);
            Assert.That(PolygonUtils.Validate(TestShapes.Comb(5)).IsValid, Is.True);
            Assert.That(PolygonUtils.Validate(TestShapes.Poly(0, 0, 1, 0, 0, 1)).IsValid, Is.True);
        }

        [Test]
        public void TooFewVertices()
        {
            var r = PolygonUtils.Validate(TestShapes.Poly(0, 0, 1, 0));
            Assert.That(r.Error, Is.EqualTo(PolygonError.TooFewVertices));
        }

        [Test]
        public void ClockwiseIsRejected()
        {
            var r = PolygonUtils.Validate(TestShapes.Reversed(TestShapes.LShape()));
            Assert.That(r.Error, Is.EqualTo(PolygonError.NotCounterClockwise));
        }

        [Test]
        public void EdgeShorterThanEpsilonIsRejected()
        {
            // Arête (1, 0) -> (1.001, 0.001) : longueur 0,0014 < ε = 0,002.
            var r = PolygonUtils.Validate(TestShapes.Poly(0, 0, 1, 0, 1.001, 0.001, 1, 1, 0, 1));
            Assert.That(r.Error, Is.EqualTo(PolygonError.EdgeTooShort));
            Assert.That(r.Index, Is.EqualTo(1));
        }

        [Test]
        public void EdgeExactlyEpsilonLongIsAccepted()
        {
            // Arête (1, 0) -> (1, 0.002) : longueur exactement ε.
            var r = PolygonUtils.Validate(TestShapes.Poly(0, 0, 1, 0, 1, 0.002, 1.5, 0.5, 1, 1, 0, 1));
            Assert.That(r.IsValid, Is.True, r.ToString());
        }

        [Test]
        public void CollinearVertexIsRejected()
        {
            var r = PolygonUtils.Validate(TestShapes.Poly(0, 0, 0.5, 0, 1, 0, 1, 1, 0, 1));
            Assert.That(r.Error, Is.EqualTo(PolygonError.CollinearVertex));
            Assert.That(r.Index, Is.EqualTo(1));
        }

        [Test]
        public void CollinearVertexThroughIndexZeroIsRejected()
        {
            // Le sommet colinéaire est le n° 0 : ses voisins sont le dernier et le n° 1.
            var r = PolygonUtils.Validate(TestShapes.Poly(0.5, 0, 1, 0, 1, 1, 0, 1, 0, 0));
            Assert.That(r.Error, Is.EqualTo(PolygonError.CollinearVertex));
            Assert.That(r.Index, Is.EqualTo(0));
        }

        [Test]
        public void SpikeIsRejected()
        {
            // Aller-retour sur la même droite : arête de largeur nulle.
            var r = PolygonUtils.Validate(TestShapes.Poly(0, 0, 2, 0, 3, 0, 2, 0.001, 2, 1, 0, 1));
            Assert.That(r.IsValid, Is.False, r.ToString());
        }

        [Test]
        public void BowTieIsRejected()
        {
            var r = PolygonUtils.Validate(TestShapes.Poly(0, 0, 2, 2, 2, 0, 0, 2));
            Assert.That(r.Error, Is.EqualTo(PolygonError.SelfIntersection));
        }

        [Test]
        public void VertexTouchingANonAdjacentEdgeIsRejected()
        {
            // Le sommet (1, 0) se pose sur l'arête du bas (0,0)-(2,0) : contour non simple.
            var r = PolygonUtils.Validate(TestShapes.Poly(0, 0, 2, 0, 2, 2, 1, 0, 0, 2));
            Assert.That(r.Error, Is.EqualTo(PolygonError.SelfIntersection), r.ToString());
        }

        [Test]
        public void HasSelfIntersection_ReportsTheCrossingEdges()
        {
            var bow = TestShapes.Poly(0, 0, 2, 2, 2, 0, 0, 2);
            Assert.That(PolygonUtils.HasSelfIntersection(bow, out int i, out int j), Is.True);
            Assert.That(i, Is.EqualTo(0));
            Assert.That(j, Is.EqualTo(2));
            Assert.That(PolygonUtils.HasSelfIntersection(TestShapes.Comb(6), out _, out _), Is.False);
        }

        [Test]
        public void RandomStarShapes_AreMostlyValid()
        {
            var rng = new Random(20261130);
            int valid = 0;
            for (int k = 0; k < 500; k++)
            {
                var p = TestShapes.RandomStar(rng, rng.Next(3, 60));
                if (PolygonUtils.Validate(p).IsValid) valid++;
            }
            // Les formes étoilées triées par angle sont simples ; seules quelques-unes deviennent
            // invalides après arrondi (arête < ε ou colinéarité). Garde-fou contre un Validate trop strict.
            Assert.That(valid, Is.GreaterThan(450));
        }

        [Test]
        public void PlanetShape_RejectsAnInvalidContourAsAProgrammingError()
        {
            var shape = new PlanetShape(new Polygon(TestShapes.Square()));
            Assert.Throws<ArgumentException>(() => shape.Replace(new Polygon(TestShapes.Reversed(TestShapes.Square()))));
            Assert.That(shape.Revision, Is.EqualTo(0));
            shape.Replace(new Polygon(TestShapes.LShape()));
            Assert.That(shape.Revision, Is.EqualTo(1));
            Assert.That(shape.Contour.Count, Is.EqualTo(6));
        }

        [Test]
        public void Polygon_DoesNotShareItsInput()
        {
            var src = TestShapes.Square();
            var poly = new Polygon(src);
            src[0] = new Vector2d(99, 99);
            Assert.That(poly[0], Is.EqualTo(new Vector2d(0, 0)), "Les opérations ne modifient jamais leur entrée (CdC §1.4).");
            Assert.That(poly.At(-1), Is.EqualTo(poly[3]), "indice cyclique");
            Assert.That(poly.At(4), Is.EqualTo(poly[0]));
        }
    }
}
