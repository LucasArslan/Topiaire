using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
using Topiaire.Core;

namespace Topiaire.Tests.EditMode
{
    /// <summary>
    /// Tests aléatoires à graine fixe (CdC §1.5 étapes 3 et 7, condition de passage J2).
    /// Chaque test écrit ses chiffres dans Logs/GeometryStats_*.txt pour GEOMETRY_REPORT.md.
    /// </summary>
    public class DrillRandomTests
    {
        private readonly PlanetCutter _cutter = new PlanetCutter();
        private readonly PlanetMerger _merger = new PlanetMerger();
        private DrillSettings _settings; // null : réglages par défaut, sans repli
        private string _statsSuffix = "";

        [TearDown]
        public void ResetSettings()
        {
            _settings = null;
            _statsSuffix = "";
        }

        /// <summary>Statistiques d'une série de forages.</summary>
        private sealed class Stats
        {
            public int Attempts, Successes;
            public readonly Dictionary<DrillRefusal, int> Refusals = new Dictionary<DrillRefusal, int>();
            public double MaxRawRelativeError, MaxFinalRelativeError, SumFinalRelativeError;
            public int MaxVertices;
            public int SimpleOverlaps, GeneralCuts, Notches, Rejoined, FallbackUses, Debris;
            public readonly SortedDictionary<string, int> ComplexReasons = new SortedDictionary<string, int>();

            public void Refuse(DrillRefusal r)
            {
                Refusals.TryGetValue(r, out int n);
                Refusals[r] = n + 1;
            }

            public int Count(DrillRefusal r) => Refusals.TryGetValue(r, out int n) ? n : 0;

            public string Format(string title)
            {
                var sb = new StringBuilder();
                sb.AppendLine(title);
                sb.AppendLine("forages tentés      : " + Attempts);
                sb.AppendLine("réussis             : " + Successes);
                foreach (DrillRefusal r in Enum.GetValues(typeof(DrillRefusal)))
                    if (Count(r) > 0) sb.AppendLine("refus " + r.ToString().PadRight(19) + ": " + Count(r));
                sb.AppendLine("écart d'aire brut max (avant arrondi)  : " + MaxRawRelativeError.ToString("E2", CultureInfo.InvariantCulture));
                sb.AppendLine("écart d'aire final max (après arrondi) : " + MaxFinalRelativeError.ToString("E2", CultureInfo.InvariantCulture));
                sb.AppendLine("écart d'aire final moyen               : " +
                              (Successes > 0 ? SumFinalRelativeError / Successes : 0).ToString("E2", CultureInfo.InvariantCulture));
                sb.AppendLine("sommets max                            : " + MaxVertices);
                if (GeneralCuts > 0 || Notches > 0)
                    sb.AppendLine("GeneralCut : " + GeneralCuts + " ; entailles / éjections sans rassemblement : " + Notches +
                                  " ; rassemblements : " + Rejoined + " ; repli Clipper2 : " + FallbackUses + " ; débris éjectés : " + Debris);
                foreach (var kv in ComplexReasons) sb.AppendLine("  ComplexCase — " + kv.Key + " : " + kv.Value);
                return sb.ToString();
            }
        }

        private static void WriteStats(string name, string text)
        {
            Directory.CreateDirectory("Logs");
            File.WriteAllText(Path.Combine("Logs", "GeometryStats_" + name + ".txt"), text, Encoding.UTF8);
            TestContext.Out.WriteLine(text);
        }

        /// <summary>Enregistre un cas refusé inattendu dans Logs/GeometryFailures.txt, pour le rejouer en test unitaire.</summary>
        private static void LogFailure(Polygon p, Vector2d entry, Vector2d direction, double w, DrillRefusal refusal)
        {
            var sb = new StringBuilder();
            sb.Append(refusal).Append(" w=").Append(w.ToString("R", CultureInfo.InvariantCulture))
              .Append(" E=").Append(entry.X.ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(entry.Y.ToString("R", CultureInfo.InvariantCulture))
              .Append(" d=").Append(direction.X.ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(direction.Y.ToString("R", CultureInfo.InvariantCulture))
              .Append(" P=");
            for (int i = 0; i < p.Count; i++)
                sb.Append(i > 0 ? "," : "").Append(p[i].X.ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(p[i].Y.ToString("R", CultureInfo.InvariantCulture));
            Directory.CreateDirectory("Logs");
            File.AppendAllText(Path.Combine("Logs", "GeometryFailures.txt"), sb.AppendLine().ToString(), Encoding.UTF8);
        }

        // ---------- Générateurs (graine fixe) ----------

        /// <summary>Polygone convexe : points sur un cercle, angles aléatoires triés.</summary>
        private static List<Vector2d> RandomConvex(Random rng, int n, double radius)
        {
            var angles = new double[n];
            for (int i = 0; i < n; i++) angles[i] = rng.NextDouble() * 2 * Math.PI;
            Array.Sort(angles);
            var list = new List<Vector2d>(n);
            for (int i = 0; i < n; i++)
                list.Add(PolygonUtils.Snap(new Vector2d(radius * Math.Cos(angles[i]), radius * Math.Sin(angles[i]))));
            return list;
        }

        private static Polygon ValidOrNull(List<Vector2d> pts)
        {
            // Une forme générée peut devenir invalide après arrondi : on la nettoie, puis on la filtre.
            var cleaned = PolygonUtils.Clean(pts, GeometryConstants.Epsilon);
            return PolygonUtils.Validate(cleaned).IsValid ? cleaned : null;
        }

        /// <summary>Point d'entrée aléatoire sur une arête (loin des sommets) et normale entrante.</summary>
        private static void RandomEntry(Random rng, Polygon p, out Vector2d entry, out Vector2d direction)
        {
            int e = rng.Next(p.Count);
            double t = 0.15 + 0.7 * rng.NextDouble();
            Vector2d a = p[e], b = p.At(e + 1);
            entry = a + (b - a) * t;
            direction = PolygonUtils.InwardNormal(p, e);
        }

        /// <summary>
        /// Un forage complet. Vérifie tous les invariants d'un succès ; renvoie le nouveau contour ou null.
        /// Toute exception fait échouer le test (aucun try/catch : CdC §1.5).
        /// </summary>
        private Polygon DrillAndCheck(Polygon p, Vector2d entry, Vector2d direction, double w, Stats s)
        {
            s.Attempts++;
            var cut = _cutter.Cut(p, entry, direction, w, _settings);
            if (!cut.IsSuccess)
            {
                if (cut.Refusal == DrillRefusal.ComplexCase)
                {
                    string reason = _cutter.LastComplexReason ?? "?";
                    s.ComplexReasons.TryGetValue(reason, out int count);
                    s.ComplexReasons[reason] = count + 1;
                }
                s.Refuse(cut.Refusal);
                return null;
            }

            Assert.That(cut.AreaA, Is.GreaterThan(0));
            if (cut.Kind == CutKind.Split) Assert.That(cut.AreaB, Is.GreaterThan(0));
            Assert.That(cut.DestroyedArea, Is.GreaterThan(0), "la galerie retire de la matière");
            if (cut.FromGeneralCut) s.GeneralCuts++;

            var m = _merger.Merge(cut);
            if (!m.IsSuccess)
            {
                if (m.Refusal == DrillRefusal.Overlap && !cut.FromGeneralCut)
                {
                    s.SimpleOverlaps++;
                    LogFailure(p, entry, direction, w, m.Refusal);
                }
                s.Refuse(m.Refusal);
                return null;
            }

            var v = PolygonUtils.Validate(m.Polygon);
            Assert.That(v.IsValid, Is.True, "invariant violé après fusion : " + v);
            Assert.That(m.RawRelativeAreaError, Is.LessThan(GeometryConstants.AreaTolerance), "aire(fusion) = aire(A) + aire(B)");
            double finalError = Math.Abs(m.FinalArea - m.ExpectedArea) / m.ExpectedArea;
            s.MaxRawRelativeError = Math.Max(s.MaxRawRelativeError, m.RawRelativeAreaError);
            s.MaxFinalRelativeError = Math.Max(s.MaxFinalRelativeError, finalError);
            s.SumFinalRelativeError += finalError;
            s.MaxVertices = Math.Max(s.MaxVertices, m.Polygon.Count);
            if (m.Rejoined) s.Rejoined++; else s.Notches++;
            if (m.UsedFallback || cut.UsedFallback) s.FallbackUses++;
            s.Debris += m.Ejected.Count;
            s.Successes++;
            return m.Polygon;
        }

        // ---------- Condition de passage J2 ----------

        [Test]
        public void J2_HundredDrillsOnConvexShapes()
        {
            var rng = new Random(20261201);
            var s = new Stats();
            while (s.Successes < 100)
            {
                Assert.That(s.Attempts, Is.LessThan(150), "trop de refus sur des formes convexes");
                var p = ValidOrNull(RandomConvex(rng, rng.Next(6, 48), 3 + rng.NextDouble() * 5));
                if (p == null) continue;
                RandomEntry(rng, p, out var e, out var d);
                DrillAndCheck(p, e, d, 0.2 + 0.6 * rng.NextDouble(), s);
            }
            // Sur une forme convexe, seuls ces refus sont légitimes (galerie trop courte, droite rasante).
            Assert.That(s.Count(DrillRefusal.InvalidResult), Is.Zero, "résultat invalide");
            Assert.That(s.Count(DrillRefusal.AreaNotConserved), Is.Zero);
            Assert.That(s.Count(DrillRefusal.Overlap), Is.Zero);
            WriteStats("J2_Convex100", s.Format("100 forages réussis sur formes convexes aléatoires (graine 20261201)"));
        }

        [Test]
        public void J2_HundredChainedDrillsOnOneConvexPlanet()
        {
            var rng = new Random(42);
            var pts = new List<Vector2d>(64);
            for (int k = 0; k < 64; k++)
            {
                double a = 2 * Math.PI * k / 64;
                pts.Add(PolygonUtils.Snap(new Vector2d(8 * Math.Cos(a), 8 * Math.Sin(a))));
            }
            var planet = new Polygon(pts);
            var s = new Stats();
            double area = Predicates.SignedArea(planet);
            for (int k = 0; k < 100; k++)
            {
                RandomEntry(rng, planet, out var e, out var d);
                var next = DrillAndCheck(planet, e, d, 0.4, s);
                if (next == null) continue; // refus : l'ancien contour est gardé
                double newArea = Predicates.SignedArea(next);
                Assert.That(newArea, Is.LessThan(area), "chaque forage réussi réduit l'aire");
                area = newArea;
                planet = next;
            }
            Assert.That(s.Count(DrillRefusal.AreaNotConserved), Is.Zero);
            Assert.That(s.Successes, Is.GreaterThanOrEqualTo(30), "le cas simple doit couvrir une bonne part des forages");
            WriteStats("J2_Chained100", s.Format("100 forages enchaînés sur une planète convexe de 64 sommets (graine 42)") +
                                         "aire finale : " + area.ToString("F3", CultureInfo.InvariantCulture) + " (initiale ≈ 200,7)\n");
        }

        // ---------- CdC §1.5 étape 3 ----------

        [Test]
        [Category("Long")]
        public void TenThousandChainedDrills_UntilRefusal_NoInvariantViolated()
        {
            var rng = new Random(1);
            var s = new Stats();
            int chains = 0, longest = 0;
            while (s.Attempts < 10000)
            {
                bool star = rng.Next(2) == 0;
                int n = rng.Next(6, 40);
                var p = ValidOrNull(star ? TestShapes.RandomStar(rng, n, 3, 8) : RandomConvex(rng, n, 3 + rng.NextDouble() * 5));
                if (p == null) continue;
                chains++;
                int length = 0;
                double w = 0.2 + 0.5 * rng.NextDouble();
                while (s.Attempts < 10000)
                {
                    RandomEntry(rng, p, out var e, out var d);
                    var next = DrillAndCheck(p, e, d, w, s);
                    if (next == null) break; // enchaîné jusqu'au refus
                    p = next;
                    length++;
                }
                longest = Math.Max(longest, length);
            }
            Assert.That(s.Count(DrillRefusal.AreaNotConserved), Is.Zero);
            WriteStats("Chained10000" + _statsSuffix, s.Format("10 000 forages enchaînés jusqu'au refus (graine 1)") +
                                        "chaînes : " + chains + ", plus longue : " + longest + " forages réussis\n");
        }

        // ---------- CdC §1.5 étape 7 (protocole du prototype Python, reconstitué) ----------

        [Test]
        [Category("Long")]
        public void PythonProtocol_TwentyThousandConvexOrStarPolygons()
        {
            var rng = new Random(2026);
            var s = new Stats();
            int generated = 0, discarded = 0;
            while (generated < 20000)
            {
                bool star = rng.Next(2) == 0;
                int n = rng.Next(3, 30);
                var p = ValidOrNull(star ? TestShapes.RandomStar(rng, n, 1, 5) : RandomConvex(rng, n, 1 + rng.NextDouble() * 4));
                if (p == null)
                {
                    discarded++;
                    continue;
                }
                generated++;
                RandomEntry(rng, p, out var e, out var d);
                DrillAndCheck(p, e, d, 0.1 + 0.4 * rng.NextDouble(), s);
            }
            Assert.That(s.SimpleOverlaps, Is.Zero, "aucun chevauchement dans le cas simple");
            Assert.That(s.Count(DrillRefusal.AreaNotConserved), Is.Zero);
            WriteStats("PythonProtocol20000" + _statsSuffix, s.Format("Protocole « prototype Python » reconstitué : 20 000 polygones convexes ou étoilés (graine 2026)") +
                                               "formes écartées avant forage (invalides après arrondi) : " + discarded + "\n");
        }

        // ---------- J3 : mêmes séries avec le repli Clipper2 (CdC §1.3, étape 3) ----------

        [Test]
        [Category("Long")]
        public void J3_TenThousandChainedDrills_WithClipperFallback()
        {
            _settings = new DrillSettings { Fallback = new Topiaire.Core.Boolean.ClipperBooleanOps() };
            _statsSuffix = "_Fallback";
            TenThousandChainedDrills_UntilRefusal_NoInvariantViolated();
        }

        [Test]
        [Category("Long")]
        public void J3_PythonProtocol_WithClipperFallback()
        {
            _settings = new DrillSettings { Fallback = new Topiaire.Core.Boolean.ClipperBooleanOps() };
            _statsSuffix = "_Fallback";
            PythonProtocol_TwentyThousandConvexOrStarPolygons();
        }

        // ---------- Mesure de temps (indicative ; mesure officielle au Profiler en J3) ----------

        [Test]
        [Category("Performance")]
        public void CutPlusMerge_500Vertices_TimingIsReported()
        {
            var pts = new List<Vector2d>(500);
            for (int k = 0; k < 500; k++)
            {
                double a = 2 * Math.PI * k / 500;
                pts.Add(PolygonUtils.Snap(new Vector2d(40 * Math.Cos(a), 40 * Math.Sin(a))));
            }
            var planet = new Polygon(pts);
            var e = (planet[0] + planet[1]) * 0.5;
            var d = PolygonUtils.InwardNormal(planet, 0);

            // Échauffement (compilation JIT).
            for (int i = 0; i < 5; i++) _merger.Merge(_cutter.Cut(planet, e, d, 1));

            var times = new double[30];
            var sw = new Stopwatch();
            for (int i = 0; i < times.Length; i++)
            {
                sw.Restart();
                var m = _merger.Merge(_cutter.Cut(planet, e, d, 1));
                sw.Stop();
                Assert.That(m.IsSuccess, Is.True);
                times[i] = sw.Elapsed.TotalMilliseconds;
            }
            Array.Sort(times);
            double median = times[times.Length / 2];
            WriteStats("Timing500", "Coupe + fusion (sans mesh), 500 sommets, éditeur, 30 mesures : médiane " +
                                     median.ToString("F3", CultureInfo.InvariantCulture) + " ms, max " +
                                     times[times.Length - 1].ToString("F3", CultureInfo.InvariantCulture) + " ms\n");
            Assert.That(median, Is.LessThan(4.0), "budget CdC : coupe + fusion + mesh < 4 ms");
        }
    }
}
