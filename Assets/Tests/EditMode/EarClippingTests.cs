using System;
using System.Collections.Generic;
using NUnit.Framework;
using Topiaire.Core;

namespace Topiaire.Tests.EditMode
{
    /// <summary>CdC §5.4 et §10 : n − 2 triangles, même aire totale, tous anti-horaires.</summary>
    public class EarClippingTests
    {
        private readonly EarClippingTriangulator _tri = new EarClippingTriangulator();
        private readonly List<int> _out = new List<int>();

        private void AssertValidTriangulation(List<Vector2d> p, string label)
        {
            Assert.That(PolygonUtils.Validate(p).IsValid, Is.True, label + " : forme de test invalide");
            Assert.That(_tri.Triangulate(p, _out), Is.True, label + " : échec de triangulation");

            int n = p.Count;
            Assert.That(_out.Count, Is.EqualTo(3 * (n - 2)), label + " : n − 2 triangles");

            double sum = 0;
            var used = new bool[n];
            for (int k = 0; k < _out.Count; k += 3)
            {
                int a = _out[k], b = _out[k + 1], c = _out[k + 2];
                Assert.That(a != b && b != c && a != c, Is.True, label + " : triangle dégénéré");
                double area = Predicates.Orientation(p[a], p[b], p[c]) / 2;
                Assert.That(area, Is.GreaterThan(0), label + " : triangle " + (k / 3) + " pas anti-horaire");
                sum += area;
                used[a] = used[b] = used[c] = true;
            }

            double expected = Predicates.SignedArea(p);
            Assert.That(sum, Is.EqualTo(expected).Within(expected * 1e-9), label + " : aire");
            Assert.That(Array.TrueForAll(used, u => u), Is.True, label + " : tous les sommets sont utilisés");
        }

        [Test] public void Triangle() => AssertValidTriangulation(TestShapes.Poly(0, 0, 1, 0, 0, 1), "triangle");
        [Test] public void Square() => AssertValidTriangulation(TestShapes.Square(), "carré");
        [Test] public void LShape() => AssertValidTriangulation(TestShapes.LShape(), "L");
        [Test] public void Star() => AssertValidTriangulation(TestShapes.Star(12), "étoile");
        [Test] public void Comb() => AssertValidTriangulation(TestShapes.Comb(8), "peigne");

        [Test]
        public void ConcaveStartingAtAReflexVertex()
        {
            // Le sommet 0 est rentrant : l'algorithme ne doit pas dépendre du point de départ.
            AssertValidTriangulation(TestShapes.Poly(1, 1, 1, 2, 0, 2, 0, 0, 2, 0, 2, 1), "L décalé");
        }

        [Test]
        public void RegularPolygonWith500Vertices()
        {
            var p = new List<Vector2d>(500);
            for (int k = 0; k < 500; k++)
            {
                double a = 2 * Math.PI * k / 500;
                p.Add(PolygonUtils.Snap(new Vector2d(40 * Math.Cos(a), 40 * Math.Sin(a))));
            }
            AssertValidTriangulation(p, "500-gone");
        }

        [Test]
        public void RandomStarShapes_FixedSeed()
        {
            var rng = new Random(1234);
            int tested = 0;
            for (int k = 0; k < 300; k++)
            {
                var p = TestShapes.RandomStar(rng, rng.Next(3, 120));
                if (!PolygonUtils.Validate(p).IsValid) continue;
                AssertValidTriangulation(p, "aléatoire #" + k);
                tested++;
            }
            Assert.That(tested, Is.GreaterThan(250));
        }

        [Test]
        public void DegenerateTriangleIsRefusedWithoutException()
        {
            Assert.That(_tri.Triangulate(TestShapes.Poly(0, 0, 1, 0, 2, 0), _out), Is.False);
            Assert.That(_tri.Triangulate(TestShapes.Poly(0, 0, 1, 0), _out), Is.False);
        }

        [Test]
        public void ReusesItsOutputList()
        {
            _tri.Triangulate(TestShapes.Star(12), _out);
            _tri.Triangulate(TestShapes.Square(), _out);
            Assert.That(_out.Count, Is.EqualTo(6), "la liste de sortie est vidée avant chaque appel");
        }
    }
}
