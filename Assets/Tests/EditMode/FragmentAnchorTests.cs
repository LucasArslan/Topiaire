using System.Collections.Generic;
using NUnit.Framework;
using Topiaire.Core;
using Topiaire.Gameplay;
using Topiaire.Gameplay.Config;
using Topiaire.Rendering;
using UnityEngine;
using EdgeAnchor = Topiaire.Core.EdgeAnchor;

namespace Topiaire.Tests.EditMode
{
    /// <summary>
    /// J3 : découpe par une droite (fragments), fragments de texture et cicatrices (CdC §5.4), ancrage des objets
    /// posés (CdC §5.6), forage en deux temps de la planète.
    /// </summary>
    public class FragmentAnchorTests
    {
        private static Vector2d V(double x, double y) => new Vector2d(x, y);
        private readonly LineSplitter _splitter = new LineSplitter();
        private readonly PlanetCutter _cutter = new PlanetCutter();
        private readonly PlanetMerger _merger = new PlanetMerger();

        private static double TotalArea(IEnumerable<Polygon> parts)
        {
            double a = 0;
            foreach (Polygon p in parts) a += Predicates.SignedArea(p);
            return a;
        }

        private List<Polygon> Split(List<Vector2d> p, double c, bool below)
        {
            var output = new List<Polygon>();
            Assert.That(_splitter.Split(p, c, below, output), Is.True, "parcours cohérent");
            foreach (Polygon q in output)
                Assert.That(Predicates.SignedArea(q), Is.GreaterThan(0), "morceaux anti-horaires");
            return output;
        }

        // ---------- LineSplitter ----------

        [Test]
        public void LineSplitter_SquareInTwoHalves()
        {
            var sq = TestShapes.Square(4);
            var below = Split(sq, 1.5, true);
            var above = Split(sq, 1.5, false);
            Assert.That(below.Count, Is.EqualTo(1));
            Assert.That(above.Count, Is.EqualTo(1));
            Assert.That(TotalArea(below), Is.EqualTo(6).Within(1e-12));
            Assert.That(TotalArea(above), Is.EqualTo(10).Within(1e-12));
        }

        [Test]
        public void LineSplitter_ConcaveShapeGivesSeveralPieces()
        {
            // Deux dents vers le haut : au-dessus de y = 2, deux morceaux ; en dessous, un seul.
            var teethUp = TestShapes.Poly(0, 0, 5, 0, 5, 3, 4, 3, 4, 1, 1, 1, 1, 3, 0, 3);
            var below = Split(teethUp, 2, true);
            var above = Split(teethUp, 2, false);
            Assert.That(below.Count, Is.EqualTo(1));
            Assert.That(above.Count, Is.EqualTo(2));
            Assert.That(TotalArea(below), Is.EqualTo(7).Within(1e-12));
            Assert.That(TotalArea(above), Is.EqualTo(2).Within(1e-12));

            // Deux pieds vers le bas : sous y = 1, deux morceaux.
            var legsDown = TestShapes.Poly(0, 0, 1, 0, 1, 2, 4, 2, 4, 0, 5, 0, 5, 3, 0, 3);
            below = Split(legsDown, 1, true);
            above = Split(legsDown, 1, false);
            Assert.That(below.Count, Is.EqualTo(2));
            Assert.That(above.Count, Is.EqualTo(1));
            Assert.That(TotalArea(below) + TotalArea(above), Is.EqualTo(Predicates.SignedArea(legsDown)).Within(1e-12));
        }

        [Test]
        public void LineSplitter_CombConservesArea()
        {
            var comb = TestShapes.Comb(6);
            double total = Predicates.SignedArea(comb);
            for (double c = -0.3; c < 3.3; c += 0.137)
            {
                double a = TotalArea(Split(comb, c, true)) + TotalArea(Split(comb, c, false));
                Assert.That(a, Is.EqualTo(total).Within(1e-9), "c = " + c);
            }
        }

        [Test]
        public void LineSplitter_NoCrossingKeepsOrDropsTheWholePolygon()
        {
            var sq = TestShapes.Square(4);
            Assert.That(Split(sq, 10, true).Count, Is.EqualTo(1));
            Assert.That(Split(sq, 10, false).Count, Is.EqualTo(0));
            Assert.That(Split(sq, -1, false).Count, Is.EqualTo(1));
        }

        // ---------- Forage de référence : carré 4×4 coupé verticalement en x = 2, w = 1 ----------

        private void SquareDrill(out CutResult cut, out MergeResult merge)
        {
            cut = _cutter.Cut(new Polygon(TestShapes.Square(4)), V(2, 0), V(0, 1), 1);
            Assert.That(cut.IsSuccess, Is.True, cut.Refusal.ToString());
            merge = _merger.Merge(cut);
            Assert.That(merge.IsSuccess && merge.Rejoined, Is.True, merge.Refusal.ToString());
        }

        [Test]
        public void DrillOutcome_LocatesPointsOnBothSidesAndInTheGallery()
        {
            SquareDrill(out CutResult c, out MergeResult m);
            Assert.That(DrillOutcome.Locate(c, m, V(1, 2), out Vector2d left), Is.EqualTo(PointFate.Kept));
            Assert.That(DrillOutcome.Locate(c, m, V(3, 2), out Vector2d right), Is.EqualTo(PointFate.Kept));
            Assert.That(DrillOutcome.Locate(c, m, V(2.2, 2), out _), Is.EqualTo(PointFate.Destroyed));
            Assert.That(left.X, Is.EqualTo(0.5).Within(1e-12), "le côté gauche se rapproche de +w/2");
            Assert.That(right.X, Is.EqualTo(-0.5).Within(1e-12), "le côté droit se rapproche de −w/2");
            Assert.That(left.Y, Is.EqualTo(0).Within(1e-12));
        }

        // ---------- FragmentSet ----------

        [Test]
        public void Fragments_FollowTheirPieceAndCompensateTheirUv()
        {
            SquareDrill(out CutResult c, out MergeResult m);
            var set = new FragmentSet();
            set.Reset(new Polygon(TestShapes.Square(4)));
            set.ApplyDrill(c, m, m.Polygon, 0.01, 150);

            Assert.That(set.Fragments.Count, Is.EqualTo(2));
            double area = 0;
            foreach (Fragment f in set.Fragments)
            {
                area += Predicates.SignedArea(f.Shape);
                // Un point matériel garde la même UV : position + uvOffset est invariant.
                Vector2d shift = f.UvOffset * -1;
                Assert.That(shift.Length, Is.EqualTo(0.5).Within(1e-12));
                foreach (Vector2d v in f.Shape)
                {
                    Vector2d before = v - shift;
                    Assert.That(before.X <= 1.5 + 1e-9 || before.X >= 2.5 - 1e-9, Is.True, "aucune matière de la galerie : " + before);
                }
            }
            Assert.That(area, Is.EqualTo(Predicates.SignedArea(m.Polygon)).Within(1e-9), "les fragments pavent le contour");
            Assert.That(set.Consolidations, Is.EqualTo(0));
        }

        [Test]
        public void Fragments_SeamScarIsAddedOnTheJoinLine()
        {
            SquareDrill(out CutResult c, out MergeResult m);
            var set = new FragmentSet();
            set.Reset(new Polygon(TestShapes.Square(4)));
            set.ApplyDrill(c, m, m.Polygon, 0.01, 150);

            Assert.That(set.Scars.Count, Is.EqualTo(1));
            Scar s = set.Scars[0];
            Assert.That(s.A.X, Is.EqualTo(2).Within(1e-12));
            Assert.That(s.B.X, Is.EqualTo(2).Within(1e-12));
            Assert.That((s.B - s.A).Length, Is.EqualTo(4).Within(1e-12), "toute la hauteur rejointe");
        }

        [Test]
        public void Fragments_ScarsFollowLaterDrills()
        {
            var set = new FragmentSet();
            var sq = new Polygon(TestShapes.Square(4));
            set.Reset(sq);
            SquareDrill(out CutResult c1, out MergeResult m1);
            set.ApplyDrill(c1, m1, m1.Polygon, 0.01, 150);

            // Second forage horizontal en y = 3 : la moitié haute descend de w/2 (cicatrice coupée, milieu en bas).
            Polygon p = m1.Polygon;
            CutResult c2 = _cutter.Cut(p, V(0.5, 3), V(1, 0), 0.4);
            Assert.That(c2.IsSuccess, Is.True, c2.Refusal.ToString());
            MergeResult m2 = _merger.Merge(c2);
            Assert.That(m2.IsSuccess, Is.True, m2.Refusal.ToString());
            set.ApplyDrill(c2, m2, m2.Polygon, 0.01, 150);

            Assert.That(set.Scars.Count, Is.EqualTo(2), "ancienne cicatrice + nouvelle");
            Assert.That(set.Fragments.Count, Is.EqualTo(4));
            Assert.That(TotalArea(Shapes(set)), Is.EqualTo(Predicates.SignedArea(m2.Polygon)).Within(1e-9));
        }

        private static IEnumerable<Polygon> Shapes(FragmentSet set)
        {
            foreach (Fragment f in set.Fragments) yield return f.Shape;
        }

        [Test]
        public void Fragments_AreConsolidatedAboveTheLimit()
        {
            SquareDrill(out CutResult c, out MergeResult m);
            var set = new FragmentSet();
            set.Reset(new Polygon(TestShapes.Square(4)));
            set.ApplyDrill(c, m, m.Polygon, 0.01, 1);

            Assert.That(set.Fragments.Count, Is.EqualTo(1));
            Assert.That(set.Fragments[0].Shape, Is.SameAs(m.Polygon), "le fragment unique est le nouveau contour");
            Assert.That(set.Fragments[0].UvOffset.Length, Is.EqualTo(0.5).Within(1e-12), "uvOffset du plus grand fragment");
            Assert.That(set.Consolidations, Is.EqualTo(1));
        }

        [Test]
        public void Fragments_TinyPartsAreDropped()
        {
            SquareDrill(out CutResult c, out MergeResult m);
            var set = new FragmentSet();
            set.Reset(new Polygon(TestShapes.Square(4)));
            set.ApplyDrill(c, m, m.Polygon, 7, 150); // chaque moitié fait 6 < 7

            Assert.That(set.Fragments.Count, Is.EqualTo(1), "rien ne reste : consolidation sur le contour");
            Assert.That(set.Fragments[0].Shape, Is.SameAs(m.Polygon));
        }

        // ---------- AnchorTransfer ----------

        [Test]
        public void Anchor_OnTheEdgeIsShiftedAndReprojected()
        {
            SquareDrill(out CutResult c, out MergeResult m);
            var old = new Polygon(TestShapes.Square(4));
            // Arête du haut (4,4) → (0,4) : t = 0,125 donne (3,5 ; 4).
            var anchor = new EdgeAnchor(2, 0.125);
            Assert.That(AnchorTransfer.Transfer(old, anchor, c, m, m.Polygon, out EdgeAnchor moved), Is.True);
            Vector2d p = moved.PointOn(m.Polygon);
            Assert.That(p.X, Is.EqualTo(3).Within(1e-9));
            Assert.That(p.Y, Is.EqualTo(4).Within(1e-9));
        }

        [Test]
        public void Anchor_InTheGalleryIsDestroyed()
        {
            SquareDrill(out CutResult c, out MergeResult m);
            var old = new Polygon(TestShapes.Square(4));
            Assert.That(AnchorTransfer.Transfer(old, new EdgeAnchor(2, 0.5), c, m, m.Polygon, out _), Is.False);
        }

        [Test]
        public void Anchor_PositionReceivesTheTranslationOfItsSide()
        {
            SquareDrill(out CutResult c, out MergeResult m);
            Assert.That(AnchorTransfer.Transfer(V(1, 2), c, m, out Vector2d p), Is.True);
            Assert.That(p.X, Is.EqualTo(1.5).Within(1e-12));
            Assert.That(AnchorTransfer.Transfer(V(2, 2), c, m, out _), Is.False);
        }

        // ---------- Planet : forage en deux temps ----------

        [Test]
        public void Planet_PlanThenApplyMovesCoreFragmentsAndScars()
        {
            var go = new GameObject("planet");
            var cfg = ScriptableObject.CreateInstance<GameConfig>();
            var level = ScriptableObject.CreateInstance<LevelData>();
            foreach (var v in TestShapes.Square(4)) level.initialContour.Add(new Vector2((float)v.X, (float)v.Y));
            level.hasCore = true;
            level.coreAnchor = new Vector2(1, 2);
            try
            {
                var planet = go.AddComponent<Planet>();
                Assert.That(planet.Configure(cfg, level), Is.True);
                Polygon before = planet.Shape.Contour;
                DrillPlan received = null;
                planet.Drilled += d => received = d;

                DrillPlan plan = planet.PlanDrill(V(2, 0), V(0, 1), 1);
                Assert.That(plan.IsAccepted, Is.True, plan.Refusal.ToString());
                Assert.That(planet.Shape.Contour, Is.SameAs(before), "le calcul ne modifie rien");

                Assert.That(planet.ApplyDrill(plan), Is.True);
                Assert.That(received, Is.SameAs(plan));
                Assert.That(planet.LastDrill, Is.SameAs(plan));
                Assert.That(planet.Shape.Contour, Is.SameAs(plan.Merge.Polygon));
                Assert.That(planet.CorePoint.Value.X, Is.EqualTo(1.5).Within(1e-12));
                Assert.That(planet.Fragments.Fragments.Count, Is.EqualTo(2));

                Mesh mesh = go.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh.subMeshCount, Is.EqualTo(4), "face, parois, cicatrices, ombre de bord");
                Assert.That(mesh.GetTriangles(2).Length, Is.EqualTo(6), "une cicatrice = un quad");

                Assert.That(planet.ApplyDrill(plan), Is.False, "un plan périmé n'est pas réappliqué");
                Assert.That(Planet.Describe(plan), Does.StartWith("w=1 E=2,0 d=0,1 P=0,0,4,0"));
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(cfg);
                Object.DestroyImmediate(level);
            }
        }
            // ---------- Endurance : forages enchaînés avec fragments ----------

        /// <summary>
        /// 3 000 forages enchaînés (repli Clipper fourni, comme dans les tests de géométrie) : les fragments pavent
        /// le contour (écart d'aire dû seulement à l'arrondi du contour et aux miettes supprimées), restent sous la
        /// limite, et se triangulent tous.
        /// </summary>
        [Test]
        public void Fragments_ChainedDrillsKeepTilingTheContour()
        {
            var rng = new System.Random(3);
            var settings = new DrillSettings { Fallback = new Topiaire.Core.Boolean.ClipperBooleanOps() };
            var set = new FragmentSet();
            var builder = new PlanetMeshBuilder();
            Mesh mesh = PlanetMeshBuilder.CreateDynamicMesh("test");
            Polygon p = null;
            int successes = 0, sinceReset = 0, maxFragments = 0;
            double worst = 0;
            var reasons = new Dictionary<string, int>();
            try
            {
                for (int i = 0; i < 3000; i++)
                {
                    if (p == null || sinceReset > 40 || Predicates.SignedArea(p) < 3)
                    {
                        p = PolygonUtils.Clean(TestShapes.RandomStar(rng, 40), GeometryConstants.Epsilon);
                        if (!PolygonUtils.Validate(p).IsValid) { p = null; continue; }
                        set.Reset(p);
                        sinceReset = 0;
                    }
                    sinceReset++;
                    int e = rng.Next(p.Count);
                    Vector2d a = p[e], b = p.At(e + 1);
                    Vector2d entry = a + (b - a) * (0.15 + 0.7 * rng.NextDouble());
                    CutResult c = _cutter.Cut(p, entry, PolygonUtils.InwardNormal(p, e), 0.2 + 0.4 * rng.NextDouble(), settings);
                    if (!c.IsSuccess) continue;
                    MergeResult m = _merger.Merge(c);
                    if (!m.IsSuccess) continue;

                    set.ApplyDrill(c, m, m.Polygon, 0.01, 150);
                    if (set.LastConsolidationReason != null)
                    {
                        reasons.TryGetValue(set.LastConsolidationReason, out int n);
                        reasons[set.LastConsolidationReason] = n + 1;
                    }
                    p = m.Polygon;
                    successes++;
                    maxFragments = System.Math.Max(maxFragments, set.Fragments.Count);
                    double area = Predicates.SignedArea(p);
                    double err = System.Math.Abs(TotalArea(Shapes(set)) - area) / area;
                    worst = System.Math.Max(worst, err);
                    Assert.That(err, Is.LessThan(0.02), "forage " + i + " : les fragments ne pavent plus le contour");
                    Assert.That(builder.Build(mesh, set, p, 1f, 0.3f, 0.05f), Is.True, "forage " + i);
                    Assert.That(builder.LastSkippedFragments, Is.EqualTo(0), "forage " + i + " : fragment non triangulé");
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
            Assert.That(successes, Is.GreaterThan(1000), "garde-fou : le test doit appliquer assez de forages pour avoir un sens");
            Assert.That(maxFragments, Is.LessThanOrEqualTo(150));
            Debug.Log("[Fragments] " + successes + " forages, " + set.Consolidations + " consolidations, " +
                      "max " + maxFragments + " fragments, écart d'aire relatif max " + worst.ToString("E2") + ", causes : " +
                      string.Join(", ", System.Linq.Enumerable.Select(reasons, kv => kv.Key + " " + kv.Value)));
        }
    }
}
