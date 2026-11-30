using System.Collections.Generic;
using NUnit.Framework;
using Topiaire.Core;
using Topiaire.Core.Boolean;

namespace Topiaire.Tests.EditMode
{
    /// <summary>
    /// Repousse par bourgeons (CdC §4.1) : géométrie dans Core, sans Clipper2, avec revalidation et test de 100
    /// repousses enchaînées.
    /// </summary>
    public class PlanetGrowerTests
    {
        private static Vector2d V(double x, double y) => new Vector2d(x, y);

        [Test]
        public void CreateBud_ProducesAValidCounterClockwisePolygon()
        {
            Polygon bud = PlanetGrower.CreateBud(V(2, 0), V(0, -1), 0.4);
            Assert.That(bud.Count, Is.EqualTo(8));
            Assert.That(PolygonUtils.Validate(bud).IsValid, Is.True, PolygonUtils.Validate(bud).ToString());
            Assert.That(Predicates.PointInPolygon(V(2, 0), bud), Is.True);
        }

        [Test]
        public void GrowBud_OnFlatEdge_IncreasesAreaAndStaysValid()
        {
            var sq = new Polygon(TestShapes.Square(4));
            double before = Predicates.SignedArea(sq);
            var grower = new PlanetGrower();

            GrowResult r = grower.GrowBud(sq, V(2, 0), V(0, -1), 0.4);
            Assert.That(r.IsSuccess, Is.True);
            Assert.That(PolygonUtils.Validate(r.Polygon).IsValid, Is.True);
            double after = Predicates.SignedArea(r.Polygon);
            // Demi-octogone de rayon 0,4 : aire ajoutée ≈ ½ · 2√2 · 0,4² ≈ 0,226.
            Assert.That(after - before, Is.EqualTo(System.Math.Sqrt(2) * 0.16).Within(0.02));
            Assert.That(r.AddedLobes.Count, Is.EqualTo(1));
            Assert.That(PolygonUtils.Validate(r.AddedLobes[0]).IsValid, Is.True);
        }

        [Test]
        public void GrowBud_OnConvexCorner_StaysValid()
        {
            var sq = new Polygon(TestShapes.Square(4));
            var grower = new PlanetGrower();

            GrowResult r = grower.GrowBud(sq, V(0, 0), V(-1, -1), 0.4);
            Assert.That(r.IsSuccess, Is.True);
            Assert.That(PolygonUtils.Validate(r.Polygon).IsValid, Is.True);
            Assert.That(Predicates.SignedArea(r.Polygon), Is.GreaterThan(Predicates.SignedArea(sq) + 0.25));
        }

        [Test]
        public void GrowBud_BridgingAConcaveNotch_FillsClosedPocketAndKeepsOuterContour()
        {
            // Forme en U : encoche étroite x ∈ [1.8, 2.2], y ∈ [1, 4]. Un bourgeon de rayon 0,5 en (1.8, 3.5) ferme le haut du U.
            var uShape = new Polygon(TestShapes.Poly(0, 0, 4, 0, 4, 4, 2.2, 4, 2.2, 1, 1.8, 1, 1.8, 4, 0, 4));
            double before = Predicates.SignedArea(uShape);
            var grower = new PlanetGrower();

            GrowResult r = grower.GrowBud(uShape, V(1.8, 3.5), V(1, 0), 0.55);
            Assert.That(r.IsSuccess, Is.True);
            Assert.That(PolygonUtils.Validate(r.Polygon).IsValid, Is.True);
            // La poche sous le pont est comblée : l'aire augmente de plus que le seul bourgeon.
            Assert.That(Predicates.SignedArea(r.Polygon), Is.GreaterThan(before + 0.8));
        }

        [Test]
        public void GrowBud_FarFromPlanet_IsCancelledAndOldContourRemains()
        {
            var sq = new Polygon(TestShapes.Square(4));
            var grower = new PlanetGrower();

            GrowResult r = grower.GrowBud(sq, V(20, 20), V(0, 1), 0.4);
            Assert.That(r.IsSuccess, Is.False);
            Assert.That(r.Polygon, Is.Null);
        }

        [Test]
        public void GrowBud_MatchesClipperUnionOnVariedContours()
        {
            var grower = new PlanetGrower();
            var clipper = new ClipperBooleanOps();
            var rng = new System.Random(410);
            Polygon[] shapes =
            {
                new Polygon(TestShapes.Square(5)),
                new Polygon(TestShapes.Comb(3)),
                new Polygon(TestShapes.Star(7, 4.0, 2.2)),
            };

            foreach (Polygon p in shapes)
            {
                double len = ContourPath.Length(p);
                for (int k = 0; k < 15; k++)
                {
                    double s = rng.NextDouble() * len;
                    Vector2d origin = ContourPath.PointAt(p, s, out int edge, out _);
                    Vector2d outward = -PolygonUtils.InwardNormal(p, edge);
                    GrowResult ours = grower.GrowBud(p, origin, outward, 0.4);
                    Assert.That(ours.IsSuccess, Is.True, $"échec k={k}");
                    Assert.That(PolygonUtils.Validate(ours.Polygon).IsValid, Is.True);

                    // Même bourgeon uni par Clipper2 : le contour extérieur doit avoir la même aire (à l'arrondi près).
                    List<List<Vector2d>> refUnion = clipper.Union(p, ours.Bud);
                    double refOuterArea = 0;
                    foreach (List<Vector2d> loop in refUnion)
                    {
                        double a = Predicates.SignedArea(loop);
                        if (a > refOuterArea) refOuterArea = a;
                    }
                    double perim = ContourPath.Length(ours.Polygon);
                    Assert.That(System.Math.Abs(Predicates.SignedArea(ours.Polygon) - refOuterArea),
                                Is.LessThan(perim * GeometryConstants.SnapGrid + 1e-2));
                }
            }
        }

        [Test]
        public void GrowBud_OneHundredChainedRegrowths_StayValidAndMonotone()
        {
            var p = new Polygon(TestShapes.Star(6, 3.5, 2.0));
            Assert.That(PolygonUtils.Validate(p).IsValid, Is.True);
            var grower = new PlanetGrower();
            var rng = new System.Random(202605);
            int grown = 0;

            for (int i = 0; i < 100; i++)
            {
                double areaBefore = Predicates.SignedArea(p);
                double len = ContourPath.Length(p);
                Vector2d origin = ContourPath.PointAt(p, rng.NextDouble() * len, out int edge, out _);
                Vector2d outward = -PolygonUtils.InwardNormal(p, edge);

                GrowResult r = grower.GrowBud(p, origin, outward, 0.4);
                if (!r.IsSuccess) continue;

                ValidationResult v = PolygonUtils.Validate(r.Polygon);
                Assert.That(v.IsValid, Is.True, $"itération {i} : {v}");
                Assert.That(Predicates.SignedArea(r.Polygon), Is.GreaterThanOrEqualTo(areaBefore - 1e-3));
                p = r.Polygon;
                grown++;
            }

            Assert.That(grown, Is.GreaterThanOrEqualTo(98), "quasi toutes les repousses doivent aboutir sans Clipper2");
        }

        [Test]
        public void GrowBud_AlternatingWithDrills_MaintainsAllInvariants()
        {
            var p = new Polygon(TestShapes.Star(16, 4.0, 4.0));
            var cutter = new PlanetCutter();
            var merger = new PlanetMerger();
            var grower = new PlanetGrower();
            var rng = new System.Random(77);

            for (int i = 0; i < 60; i++)
            {
                double len = ContourPath.Length(p);
                Vector2d at = ContourPath.PointAt(p, rng.NextDouble() * len, out int edge, out _);
                if (i % 2 == 0)
                {
                    CutResult c = cutter.Cut(p, at, PolygonUtils.InwardNormal(p, edge), 0.45);
                    if (c.IsSuccess)
                    {
                        MergeResult m = merger.Merge(c);
                        if (m.IsSuccess) p = m.Polygon;
                    }
                }
                else
                {
                    GrowResult g = grower.GrowBud(p, at, -PolygonUtils.InwardNormal(p, edge), 0.35);
                    if (g.IsSuccess) p = g.Polygon;
                }
                Assert.That(PolygonUtils.Validate(p).IsValid, Is.True, $"étape {i}");
            }
        }
    }
}
