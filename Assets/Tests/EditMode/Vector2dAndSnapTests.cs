using NUnit.Framework;
using Topiaire.Core;

namespace Topiaire.Tests.EditMode
{
    public class Vector2dAndSnapTests
    {
        [Test]
        public void Operators_AreComponentWise()
        {
            var a = new Vector2d(1, 2);
            var b = new Vector2d(3, -4);
            Assert.That(a + b, Is.EqualTo(new Vector2d(4, -2)));
            Assert.That(a - b, Is.EqualTo(new Vector2d(-2, 6)));
            Assert.That(a * 2, Is.EqualTo(new Vector2d(2, 4)));
            Assert.That(2 * a, Is.EqualTo(new Vector2d(2, 4)));
            Assert.That(a / 2, Is.EqualTo(new Vector2d(0.5, 1)));
            Assert.That(-a, Is.EqualTo(new Vector2d(-1, -2)));
        }

        [Test]
        public void DotCrossAndLength()
        {
            var x = new Vector2d(1, 0);
            var y = new Vector2d(0, 1);
            Assert.That(x.Dot(y), Is.EqualTo(0));
            Assert.That(x.Cross(y), Is.EqualTo(1), "x × y = +1 (anti-horaire)");
            Assert.That(y.Cross(x), Is.EqualTo(-1));
            Assert.That(new Vector2d(3, 4).Length, Is.EqualTo(5));
            Assert.That(new Vector2d(3, 4).LengthSquared, Is.EqualTo(25));
        }

        [Test]
        public void PerpendicularCcw_RotatesByPlus90Degrees()
        {
            Assert.That(new Vector2d(1, 0).PerpendicularCcw, Is.EqualTo(new Vector2d(0, 1)));
            Assert.That(new Vector2d(0, 1).PerpendicularCcw, Is.EqualTo(new Vector2d(-1, 0)));
        }

        [Test]
        public void InverseSnapGrid_IsExactlyTheInverseOfTheGrid()
        {
            Assert.That(1.0 / GeometryConstants.SnapGrid, Is.EqualTo(GeometryConstants.InverseSnapGrid));
        }

        [TestCase(0.0014, 0.001)]
        [TestCase(0.0016, 0.002)]
        [TestCase(-0.0014, -0.001)]
        [TestCase(-0.0016, -0.002)]
        [TestCase(1.23449, 1.234)]
        [TestCase(1.23451, 1.235)]
        [TestCase(0.0, 0.0)]
        public void Snap_RoundsToTheNearestGridPoint(double input, double expected)
        {
            var s = PolygonUtils.Snap(new Vector2d(input, -input));
            Assert.That(s.X, Is.EqualTo(expected));
            Assert.That(s.Y, Is.EqualTo(-expected));
        }

        [Test]
        public void Snap_IsIdempotent()
        {
            var rng = new System.Random(42);
            for (int i = 0; i < 1000; i++)
            {
                var v = new Vector2d(rng.NextDouble() * 200 - 100, rng.NextDouble() * 200 - 100);
                var once = PolygonUtils.Snap(v);
                Assert.That(PolygonUtils.Snap(once), Is.EqualTo(once));
            }
        }
    }
}
