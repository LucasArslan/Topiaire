using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using Topiaire.Core;
using Topiaire.Gameplay;
using Topiaire.Gameplay.Config;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;
using EdgeAnchor = Topiaire.Core.EdgeAnchor;

namespace Topiaire.Tests.EditMode
{
    /// <summary>J3 : machine à états du forage, objets ancrés, rejouer, mesure Profiler (CdC §5.6, §10).</summary>
    public class DrillSequenceTests
    {
        private static Vector2d V(double x, double y) => new Vector2d(x, y);
        private readonly List<Object> _owned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _owned)
                if (o != null) Object.DestroyImmediate(o);
            _owned.Clear();
        }

        private Planet NewPlanet(List<Vector2d> contour, bool core = false)
        {
            var cfg = ScriptableObject.CreateInstance<GameConfig>();
            var level = ScriptableObject.CreateInstance<LevelData>();
            foreach (var v in contour) level.initialContour.Add(new Vector2((float)v.X, (float)v.Y));
            level.hasCore = core;
            level.coreAnchor = new Vector2(1, 2);
            var go = new GameObject("planet");
            _owned.Add(go);
            _owned.Add(cfg);
            _owned.Add(level);
            var planet = go.AddComponent<Planet>();
            Assert.That(planet.Configure(cfg, level), Is.True);
            return planet;
        }

        private static DrillPlan AcceptedPlan() => new DrillPlan { Refusal = DrillRefusal.None };

        // ---------- Machine à états ----------

        [Test]
        public void StateMachine_GoesThroughEveryStateInOrder()
        {
            var m = new DrillStateMachine(0.3f, 0.15f, 0.25f);
            var seen = new List<DrillState>();
            DrillPlan completed = null;
            bool impactBeforeCompleted = false;
            m.Entered += s => seen.Add(s);
            m.Impact += _ => impactBeforeCompleted = completed == null;
            m.Completed += p => completed = p;

            DrillPlan plan = AcceptedPlan();
            Assert.That(m.Begin(plan), Is.True);
            Assert.That(m.IsBusy, Is.True);
            Assert.That(m.Begin(AcceptedPlan()), Is.False, "un seul forage à la fois");

            m.Tick(0.2f);
            Assert.That(m.State, Is.EqualTo(DrillState.Drilling));
            Assert.That(m.Progress, Is.EqualTo(0.2f / 0.3f).Within(1e-5f));
            m.Tick(0.2f); // 0,4 : Splitting depuis 0,1 s
            Assert.That(m.State, Is.EqualTo(DrillState.Splitting));
            Assert.That(m.StateTime, Is.EqualTo(0.1f).Within(1e-5f));
            m.Tick(0.1f); // 0,5 : Closing depuis 0,05 s
            Assert.That(m.State, Is.EqualTo(DrillState.Closing));
            Assert.That(completed, Is.Null);
            m.Tick(0.21f); // > 0,7 = 0,3 + 0,15 + 0,25 (marge pour l'arrondi des float)
            Assert.That(m.State, Is.EqualTo(DrillState.Walking));
            Assert.That(completed, Is.SameAs(plan));
            Assert.That(impactBeforeCompleted, Is.True, "secousse puis application");
            CollectionAssert.AreEqual(new[] { DrillState.Drilling, DrillState.Splitting, DrillState.Closing, DrillState.Walking }, seen);
        }

        [Test]
        public void StateMachine_ALongFrameCrossesSeveralStatesWithoutLosingEvents()
        {
            var m = new DrillStateMachine(0.3f, 0.15f, 0.25f);
            var seen = new List<DrillState>();
            int completed = 0;
            m.Entered += s => seen.Add(s);
            m.Completed += _ => completed++;
            m.Begin(AcceptedPlan());
            m.Tick(5f);
            Assert.That(completed, Is.EqualTo(1));
            Assert.That(seen.Count, Is.EqualTo(4));
            Assert.That(m.IsBusy, Is.False);
        }

        [Test]
        public void StateMachine_RefusedPlansDoNotStart()
        {
            var m = new DrillStateMachine(0.3f, 0.15f, 0.25f);
            Assert.That(m.Begin(null), Is.False);
            Assert.That(m.Begin(new DrillPlan { Refusal = DrillRefusal.NoExit }), Is.False);
            Assert.That(m.State, Is.EqualTo(DrillState.Walking));
        }

        [Test]
        public void StateMachine_ClosingEasesIn()
        {
            Assert.That(DrillStateMachine.EaseIn(0f), Is.EqualTo(0f));
            Assert.That(DrillStateMachine.EaseIn(0.5f), Is.EqualTo(0.25f));
            Assert.That(DrillStateMachine.EaseIn(1f), Is.EqualTo(1f));
        }

        [Test]
        public void StateMachine_SkipFinishesImmediately()
        {
            var m = new DrillStateMachine(0.3f, 0.15f, 0.25f);
            DrillPlan done = null;
            m.Completed += p => done = p;
            DrillPlan plan = AcceptedPlan();
            m.Begin(plan);
            m.Skip();
            Assert.That(done, Is.SameAs(plan));
            Assert.That(m.IsBusy, Is.False);
        }

        // ---------- Séquence (hors Play mode : application immédiate) ----------

        [Test]
        public void Sequence_OutsidePlayModeAppliesImmediately()
        {
            Planet planet = NewPlanet(TestShapes.Square(4));
            var seq = planet.gameObject.AddComponent<DrillSequence>();
            DrillPlan plan = planet.PlanDrill(V(2, 0), V(0, 1), 1);
            Assert.That(seq.Run(plan), Is.True);
            Assert.That(planet.Shape.Contour, Is.SameAs(plan.Merge.Polygon));
            Assert.That(seq.LastRefusal, Is.EqualTo(DrillRefusal.None));
        }

        // ---------- PlanetAnchor ----------

        [Test]
        public void Anchor_ObjectFollowsTheContourOrIsDestroyed()
        {
            Planet planet = NewPlanet(TestShapes.Square(4));
            planet.transform.position = new Vector3(10, 0, 0);

            var gem = new GameObject("gem");
            _owned.Add(gem);
            var a = gem.AddComponent<PlanetAnchor>();
            a.Attach(planet, new EdgeAnchor(2, 0.125)); // (3,5 ; 4) en local
            Assert.That(gem.transform.position.x, Is.EqualTo(13.5f).Within(1e-5f));
            Assert.That(gem.transform.up.y, Is.EqualTo(1f).Within(1e-5f), "orienté selon la normale sortante");

            var lost = new GameObject("lost");
            _owned.Add(lost);
            lost.transform.position = new Vector3(12, 4, 0); // sur la galerie
            var b = lost.AddComponent<PlanetAnchor>();
            b.Attach(planet, PlanetAnchor.Mode.OnContour);
            int destroyed = 0;
            b.Destroyed += _ => destroyed++;

            var zone = new GameObject("zone");
            _owned.Add(zone);
            zone.transform.position = new Vector3(11, 2, 0);
            var c = zone.AddComponent<PlanetAnchor>();
            c.Attach(planet, PlanetAnchor.Mode.Inside);

            // Largeur du niveau par défaut : w = 0,5, donc translations de ±0,25.
            Assert.That(planet.TryDrill(new Vector2(12, -0.5f)), Is.EqualTo(DrillRefusal.None));

            Assert.That(gem.transform.position.x, Is.EqualTo(13.25f).Within(1e-5f), "le côté droit s'est rapproché de w/2");
            Assert.That(gem.transform.position.y, Is.EqualTo(4f).Within(1e-5f));
            Assert.That(destroyed, Is.EqualTo(1));
            Assert.That(lost.activeSelf, Is.False);
            Assert.That(zone.transform.position.x, Is.EqualTo(11.25f).Within(1e-5f));
        }

        // ---------- Rejouer ----------

        [Test]
        public void Replay_RestoresTheStateAndGivesTheSameResult()
        {
            Planet planet = NewPlanet(TestShapes.Square(4), core: true);
            Assert.That(planet.TryDrill(new Vector2(2, -0.5f)), Is.EqualTo(DrillRefusal.None));
            DrillPlan first = planet.LastDrill;
            Polygon after = planet.Shape.Contour;

            Assert.That(planet.Restore(first), Is.True);
            Assert.That(planet.Shape.Contour, Is.SameAs(first.Before));
            Assert.That(planet.CorePoint.Value.X, Is.EqualTo(1).Within(1e-12));
            Assert.That(planet.Fragments.Fragments.Count, Is.EqualTo(1));

            DrillPlan again = planet.PlanDrill(first.Entry, first.Direction, first.Width);
            Assert.That(planet.ApplyDrill(again), Is.True);
            Assert.That(planet.Shape.Contour.Count, Is.EqualTo(after.Count));
            for (int i = 0; i < after.Count; i++)
                Assert.That(planet.Shape.Contour[i], Is.EqualTo(after[i]), "déterministe");
        }

        // ---------- Profiler : < 4 ms pour 500 sommets (CdC §10) ----------

        private static List<Vector2d> Blob500()
        {
            var pts = new List<Vector2d>(500);
            for (int k = 0; k < 500; k++)
            {
                double a = 2 * System.Math.PI * k / 500;
                double r = 40 * (1 + 0.15 * System.Math.Sin(5 * a) + 0.07 * System.Math.Cos(11 * a));
                pts.Add(PolygonUtils.Snap(new Vector2d(r * System.Math.Cos(a), r * System.Math.Sin(a))));
            }
            return pts;
        }

        /// <summary>
        /// Forage complet sur la planète (coupe, fusion, fragments, mesh, collider) d'un contour de 500 sommets,
        /// mesuré par le marqueur Profiler « Topiaire.Drill » (coupe + fusion) et par chronomètre pour le total.
        /// </summary>
        [UnityTest]
        public IEnumerator Profiler_DrillOn500Vertices_IsUnder4Ms()
        {
            Planet planet = NewPlanet(Blob500());
            Assert.That(planet.Shape.Contour.Count, Is.EqualTo(500));
            var rng = new System.Random(500);
            var total = new List<double>();
            var marker = new List<double>();
            string[] parts = { "Topiaire.Drill.Fragments", "Topiaire.Drill.Mesh", "Topiaire.Drill.Collider" };
            var partRecorders = new ProfilerRecorder[parts.Length];
            var partValues = new List<double>[parts.Length];
            for (int k = 0; k < parts.Length; k++)
            {
                partRecorders[k] = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, parts[k], 4);
                partValues[k] = new List<double>();
            }
            using (var recorder = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Topiaire.Drill", 4))
            {
                yield return null;
                var sw = new Stopwatch();
                for (int i = 0; i < 40; i++)
                {
                    if (planet.Shape.Contour.Count < 400) planet.LoadFromLevel();
                    Polygon p = planet.Shape.Contour;
                    int e = rng.Next(p.Count);
                    Vector2d entry = p[e] + (p.At(e + 1) - p[e]) * 0.5;
                    Vector2d dir = PolygonUtils.InwardNormal(p, e);
                    sw.Restart();
                    DrillPlan plan = planet.PlanDrill(entry, dir, 0.4);
                    if (plan.IsAccepted) planet.ApplyDrill(plan);
                    sw.Stop();
                    if (i >= 5 && plan.IsAccepted) total.Add(sw.Elapsed.TotalMilliseconds);
                    yield return null;
                    if (recorder.Valid && recorder.LastValue > 0) marker.Add(recorder.LastValue / 1e6);
                    for (int k = 0; k < parts.Length; k++)
                        if (partRecorders[k].Valid && partRecorders[k].LastValue > 0) partValues[k].Add(partRecorders[k].LastValue / 1e6);
                }
            }
            string breakdown = "";
            for (int k = 0; k < parts.Length; k++)
            {
                breakdown += " ; " + parts[k].Substring("Topiaire.Drill.".Length) + " " +
                             (partValues[k].Count > 0 ? Median(partValues[k]).ToString("F3") + " ms" : "?");
                partRecorders[k].Dispose();
            }
            Assert.That(total.Count, Is.GreaterThan(20));
            total.Sort();
            double median = total[total.Count / 2];
            string markerText = marker.Count > 0 ? Median(marker).ToString("F3") + " ms (marqueur, " + marker.Count + " mesures)" : "marqueur non relevé";
            Debug.Log("[Profiler] 500 sommets, forage complet avec mesh : médiane " + median.ToString("F3") + " ms, max " +
                      total[total.Count - 1].ToString("F3") + " ms ; coupe + fusion : " + markerText + breakdown);
            System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "../Logs/GeometryStats_Profiler500.txt"),
                "Forage complet (coupe, fusion, fragments, mesh, collider), 500 sommets, éditeur, " + total.Count +
                " mesures : médiane " + median.ToString("F3") + " ms, max " + total[total.Count - 1].ToString("F3") +
                " ms. Marqueur Profiler Topiaire.Drill (coupe + fusion) : " + markerText + breakdown + ".\n");
            Assert.That(median, Is.LessThan(4.0), "CdC §10 : < 4 ms pour 500 sommets");
        }

        private static double Median(List<double> values)
        {
            var copy = new List<double>(values);
            copy.Sort();
            return copy[copy.Count / 2];
        }
    }
}
