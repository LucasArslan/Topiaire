using NUnit.Framework;
using Topiaire.Core;
using Topiaire.Gameplay;
using Topiaire.Gameplay.Config;
using UnityEngine;

namespace Topiaire.Tests.EditMode
{
    /// <summary>
    /// Zones mortelles intermittentes (CdC §4.2) : cycle Dormant → Alerte → Actif, arc curviligne, transfert après
    /// forage, et refus d'un forage dont l'entrée ou la sortie tombe en zone Active.
    /// </summary>
    public class HazardZoneTests
    {
        private static Vector2d V(double x, double y) => new Vector2d(x, y);

        [Test]
        public void Cycle_FollowsDormantAlertActiveAndLoops()
        {
            var cycle = new HazardZoneCycle(2.0, 0.8, 1.5, 0.0); // période 4,3 s
            Assert.That(cycle.StateAt(0.0), Is.EqualTo(HazardState.Dormant));
            Assert.That(cycle.StateAt(1.99), Is.EqualTo(HazardState.Dormant));
            Assert.That(cycle.StateAt(2.01), Is.EqualTo(HazardState.Alert));
            Assert.That(cycle.StateAt(2.79), Is.EqualTo(HazardState.Alert));
            Assert.That(cycle.StateAt(2.81), Is.EqualTo(HazardState.Active));
            Assert.That(cycle.StateAt(4.29), Is.EqualTo(HazardState.Active));
            Assert.That(cycle.StateAt(4.31), Is.EqualTo(HazardState.Dormant));
        }

        [Test]
        public void Cycle_AppliesPhaseOffset()
        {
            var cycle = new HazardZoneCycle(2.0, 0.8, 1.5, 2.9);
            // À t = 0, phase = 2,9 ∈ [2,8 ; 4,3[ → déjà Active.
            Assert.That(cycle.StateAt(0.0), Is.EqualTo(HazardState.Active));
            Assert.That(cycle.StateAt(1.5), Is.EqualTo(HazardState.Dormant));
        }

        [Test]
        public void ArcZone_ContainsStandardAndWrappingIntervals()
        {
            var standard = new ContourArcZone(2.0, 5.0, 16.0);
            Assert.That(standard.ContainsArc(3.5), Is.True);
            Assert.That(standard.ContainsArc(1.0), Is.False);
            Assert.That(standard.ContainsArc(6.0), Is.False);

            // Arc qui franchit l'origine s = 0 : de 14 à 18 (= 2 modulo 16), longueur 4.
            var wrapped = new ContourArcZone(14.0, 18.0, 16.0);
            Assert.That(wrapped.Span, Is.EqualTo(4.0).Within(1e-9));
            Assert.That(wrapped.ContainsArc(15.0), Is.True);
            Assert.That(wrapped.ContainsArc(0.5), Is.True);
            Assert.That(wrapped.ContainsArc(1.9), Is.True);
            Assert.That(wrapped.ContainsArc(8.0), Is.False);
        }

        [Test]
        public void ArcZone_ContainsContourPointChecksBothSurfaceProximityAndArc()
        {
            var sq = new Polygon(TestShapes.Square(4)); // arête 0 : (0,0) → (4,0), longueur 4 ; périmètre 16
            var zone = new ContourArcZone(1.0, 3.0, 16.0);
            Assert.That(zone.ContainsContourPoint(sq, V(2, 0)), Is.True);
            Assert.That(zone.ContainsContourPoint(sq, V(0.5, 0)), Is.False);
            Assert.That(zone.ContainsContourPoint(sq, V(2, 4)), Is.False, "arête opposée");
            Assert.That(zone.ContainsContourPoint(sq, V(2, 1)), Is.False, "à l'intérieur, pas sur le contour");
        }

        [Test]
        public void ArcZone_TransferAfterDrill_ShortensZoneSplitByGalleryAndDestroysSwallowedZone()
        {
            var sq = new Polygon(TestShapes.Square(6)); // arête 0 : (0,0) → (6,0)
            var cutter = new PlanetCutter();
            var merger = new PlanetMerger();

            // Zone [1, 5] sur l'arête basse (longueur 4). Forage vertical en x = 3, largeur 1 : retire [2.5, 3.5].
            var wide = new ContourArcZone(1.0, 5.0, 24.0);
            CutResult cut = cutter.Cut(sq, V(3, 0), V(0, 1), 1.0);
            MergeResult merge = merger.Merge(cut);
            Assert.That(wide.TransferAfterDrill(sq, cut, merge, merge.Polygon, out ContourArcZone moved), Is.True);
            Assert.That(moved.Span, Is.EqualTo(3.0).Within(0.15));
            Assert.That(moved.ContainsContourPoint(merge.Polygon, V(2.0, 0)), Is.True);

            // Petite zone [2.6, 3.4] entièrement dans la galerie [2.5, 3.5] : détruite.
            var tiny = new ContourArcZone(2.6, 3.4, 24.0);
            Assert.That(tiny.TransferAfterDrill(sq, cut, merge, merge.Polygon, out _), Is.False);
        }

        [Test]
        public void Planet_RefusesDrillWhenEntryOrExitIsInActiveHazardZone()
        {
            var go = new GameObject("PlanetHazardTest");
            var cfg = ScriptableObject.CreateInstance<GameConfig>();
            var lvl = ScriptableObject.CreateInstance<LevelData>();
            // Carré 6×6 : arête basse [0,6] (s ∈ [0,6]), arête haute (6,6)→(0,6) (s ∈ [12,18]).
            lvl.initialContour.AddRange(new[] { new Vector2(0, 0), new Vector2(6, 0), new Vector2(6, 6), new Vector2(0, 6) });
            lvl.drillWidth = 0.5f;
            // Zone mortelle sur l'arête haute autour de x = 3 (s = 15) : [14, 16].
            lvl.hazardZones.Add(new HazardZoneDefinition
            {
                startArcLength = 14f, endArcLength = 16f,
                dormantDuration = 2f, alertDuration = 1f, activeDuration = 2f, phaseOffset = 0f,
            });

            try
            {
                var planet = go.AddComponent<Planet>();
                Assert.That(planet.Configure(cfg, lvl), Is.True);

                // En Dormant (t = 0) et en Alerte (t = 2,5) : forage accepté même si la sortie tombe dans la zone.
                planet.SetHazardTime(0f);
                Assert.That(planet.PlanDrill(V(3, 0), V(0, 1), 0.5).IsAccepted, Is.True, "Dormant : autorisé");
                planet.SetHazardTime(2.5f);
                Assert.That(planet.PlanDrill(V(3, 0), V(0, 1), 0.5).IsAccepted, Is.True, "Alerte : autorisé");

                // En Actif (t = 3,5) : sortie (3, 6) en zone Active → refusé ; entrée (3, 6) en zone Active → refusé.
                planet.SetHazardTime(3.5f);
                DrillPlan exitBlocked = planet.PlanDrill(V(3, 0), V(0, 1), 0.5);
                Assert.That(exitBlocked.Refusal, Is.EqualTo(DrillRefusal.ActiveHazardZone), "sortie en zone Active");

                DrillPlan entryBlocked = planet.PlanDrill(V(3, 6), V(0, -1), 0.5);
                Assert.That(entryBlocked.Refusal, Is.EqualTo(DrillRefusal.ActiveHazardZone), "entrée en zone Active");

                // À côté de la zone (x = 1 → sortie (1, 6), s = 17 ∉ [14, 16]) : accepté même quand la zone est Active.
                DrillPlan clear = planet.PlanDrill(V(1, 0), V(0, 1), 0.5);
                Assert.That(clear.IsAccepted, Is.True, "hors zone : autorisé");
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(cfg);
                Object.DestroyImmediate(lvl);
            }
        }
    }
}
