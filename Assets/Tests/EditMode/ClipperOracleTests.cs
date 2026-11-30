using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Clipper2Lib;
using NUnit.Framework;
using Topiaire.Core;

namespace Topiaire.Tests.EditMode
{
    /// <summary>
    /// CdC §1.5, étape 4 : Clipper2 sert d'oracle, dans les tests uniquement. Pour chaque forage réussi, on refait
    /// le calcul avec Clipper2 et on compare :
    /// <list type="bullet">
    /// <item>A = P ∩ {t &lt; −w/2} et B = P ∩ {t &gt; +w/2} (repère de forage) : mêmes aires, un seul morceau chacun ;</item>
    /// <item>fusion = union(A + w/2·t̂, B − w/2·t̂) : un seul contour, et aire(XOR avec notre résultat) ≤ périmètre × grille
    /// (chaque sommet arrondi se déplace d'au plus ½·grille·√2 ; le nettoyage sous ε reste en dessous de cette borne).</item>
    /// </list>
    /// </summary>
    public class ClipperOracleTests
    {
        private const int Precision = 6; // Clipper2 en double : 6 décimales, plus fin que la grille de 0,001.
        private readonly PlanetCutter _cutter = new PlanetCutter();
        private readonly PlanetMerger _merger = new PlanetMerger();

        private static PathD ToPath(IReadOnlyList<Vector2d> pts)
        {
            var path = new PathD(pts.Count);
            for (int i = 0; i < pts.Count; i++) path.Add(new PointD(pts[i].X, pts[i].Y));
            return path;
        }

        private static PathD Rect(double s0, double t0, double s1, double t1) =>
            new PathD { new PointD(s0, t0), new PointD(s1, t0), new PointD(s1, t1), new PointD(s0, t1) };

        private static PathsD One(PathD p) => new PathsD { p };

        private static double Perimeter(IReadOnlyList<Vector2d> p)
        {
            double sum = 0;
            for (int i = 0; i < p.Count; i++) sum += (p[(i + 1) % p.Count] - p[i]).Length;
            return sum;
        }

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

        private sealed class OracleStats
        {
            public int Drills, Compared, GeneralCompared;
            public double MaxPieceAreaError, MaxXorOverBound, MaxXorRelative;
        }

        /// <summary>Compare un forage à l'oracle. Renvoie false si notre forage est refusé (rien à comparer).</summary>
        private bool CompareWithOracle(Polygon p, Vector2d entry, Vector2d direction, double w, OracleStats st)
        {
            st.Drills++;
            var cut = _cutter.Cut(p, entry, direction, w);
            if (!cut.IsSuccess) return false;
            var merged = _merger.Merge(cut);
            if (!merged.IsSuccess) return false;
            st.Compared++;

            var local = new List<Vector2d>(p.Count);
            cut.Frame.ToLocal(p, local);
            PathsD subject = One(ToPath(local));
            const double big = 1e4;

            if (cut.FromGeneralCut || cut.Kind == CutKind.Notch)
            {
                CompareGeneral(cut, subject, local, w, big, st);
                return true;
            }

            PathsD a = Clipper.Intersect(subject, One(Rect(-big, -big, big, -w / 2)), FillRule.NonZero, Precision);
            PathsD b = Clipper.Intersect(subject, One(Rect(-big, w / 2, big, big)), FillRule.NonZero, Precision);
            Assert.That(a.Count, Is.EqualTo(1), "cas simple : A est d'un seul tenant");
            Assert.That(b.Count, Is.EqualTo(1), "cas simple : B est d'un seul tenant");

            double perimeter = Perimeter(local);
            double pieceTolerance = perimeter * 1e-5; // arrondi de Clipper à 1e-6 sur chaque sommet
            double errA = Math.Abs(Clipper.Area(a) - cut.AreaA), errB = Math.Abs(Clipper.Area(b) - cut.AreaB);
            Assert.That(errA, Is.LessThan(pieceTolerance), "aire(A) maison vs Clipper2");
            Assert.That(errB, Is.LessThan(pieceTolerance), "aire(B) maison vs Clipper2");
            st.MaxPieceAreaError = Math.Max(st.MaxPieceAreaError, Math.Max(errA, errB));

            if (!merged.Rejoined) return true; // morceaux déconnectés : le plus petit est éjecté, rien à unir

            PathsD union = Clipper.Union(Clipper.TranslatePaths(a, 0, w / 2), Clipper.TranslatePaths(b, 0, -w / 2),
                                         FillRule.NonZero, Precision);
            Assert.That(union.Count, Is.EqualTo(1), "la fusion donne un seul contour");

            var ours = new List<Vector2d>(merged.Polygon.Count);
            cut.Frame.ToLocal(merged.Polygon, ours);
            double xor = Clipper.Area(Clipper.Xor(union, One(ToPath(ours)), FillRule.NonZero, Precision));
            double bound = Perimeter(ours) * GeometryConstants.SnapGrid;
            Assert.That(xor, Is.LessThanOrEqualTo(bound), "aire(XOR) fusion maison vs Clipper2");
            st.MaxXorOverBound = Math.Max(st.MaxXorOverBound, xor / bound);
            st.MaxXorRelative = Math.Max(st.MaxXorRelative, xor / Clipper.Area(union));
            return true;
        }

        /// <summary>
        /// Oracle des cas complexes (GeneralCut, entailles, éjections) : Clipper2 calcule M* (composante de P ∩ bande
        /// qui contient le milieu de la galerie), puis P − M*. Mêmes aires détruites, même nombre de morceaux, mêmes
        /// aires de morceaux (gardés + éjectés), triées.
        /// </summary>
        private static void CompareGeneral(CutResult cut, PathsD subject, List<Vector2d> local, double w, double big, OracleStats st)
        {
            st.GeneralCompared++;
            PathsD band = Clipper.Intersect(subject, One(Rect(-big, -w / 2, big, w / 2)), FillRule.NonZero, Precision);
            var mid = new Vector2d(cut.SExit / 2, 0);
            PathD mStar = null;
            foreach (PathD path in band)
            {
                var pts = new List<Vector2d>(path.Count);
                foreach (PointD q in path) pts.Add(new Vector2d(q.x, q.y));
                if (Predicates.PointInPolygon(mid, pts)) mStar = path;
            }
            Assert.That(mStar, Is.Not.Null, "Clipper2 trouve la galerie");

            var ours = new List<double>();
            if (cut.Kind == CutKind.Split) { ours.Add(cut.AreaA); ours.Add(cut.AreaB); }
            else ours.Add(cut.AreaA);
            double debris = 0;
            foreach (Polygon d in cut.Debris)
            {
                double a = Predicates.SignedArea(d);
                ours.Add(a);
                debris += a;
            }

            double perimeter = Perimeter(local);
            double tol = perimeter * 2e-5;
            Assert.That(Math.Abs(Clipper.Area(mStar) - (cut.DestroyedArea - debris)), Is.LessThan(tol), "aire de la galerie M*");

            // M* et P partagent des bords (le bord d'entrée, par exemple) : l'arrondi de Clipper2 à 1e-6 peut y laisser un
            // pont d'épaisseur nulle qui relie deux morceaux. On dilate M* de 1e-5 avant la différence pour l'éviter ;
            // les aires bougent alors d'au plus 1e-5 × longueur des cordes, couvert par la tolérance.
            PathsD grown = Clipper.InflatePaths(One(mStar), 1e-5, JoinType.Miter, EndType.Polygon, 2, Precision);
            PathsD rest = Clipper.Difference(subject, grown, FillRule.NonZero, Precision);
            var theirs = new List<double>();
            foreach (PathD path in rest)
            {
                double a = Clipper.Area(path);
                if (a > 1e-9) theirs.Add(a);
            }
            ours.Sort();
            theirs.Sort();
            if (theirs.Count != ours.Count)
            {
                var inv = CultureInfo.InvariantCulture;
                var sb = new StringBuilder();
                sb.Append("w=").Append(w.ToString("R", inv)).Append(" sExit=").Append(cut.SExit.ToString("R", inv)).Append(" ours=");
                foreach (double a in ours) sb.Append(a.ToString("R", inv)).Append(';');
                sb.Append(" theirs=");
                foreach (double a in theirs) sb.Append(a.ToString("R", inv)).Append(';');
                sb.Append(" kind=").Append(cut.Kind).Append(" local=");
                foreach (Vector2d v in local) sb.Append(v.X.ToString("R", inv)).Append(',').Append(v.Y.ToString("R", inv)).Append(' ');
                Directory.CreateDirectory("Logs");
                File.AppendAllText(Path.Combine("Logs", "OracleFailures.txt"), sb.AppendLine().ToString(), Encoding.UTF8);
            }
            Assert.That(theirs.Count, Is.EqualTo(ours.Count), "nombre de morceaux");
            for (int i = 0; i < ours.Count; i++)
            {
                Assert.That(Math.Abs(ours[i] - theirs[i]), Is.LessThan(tol), "aire du morceau " + i);
                st.MaxPieceAreaError = Math.Max(st.MaxPieceAreaError, Math.Abs(ours[i] - theirs[i]));
            }
        }

        [Test]
        public void Oracle_SimpleCases()
        {
            var st = new OracleStats();
            Assert.That(CompareWithOracle(new Polygon(TestShapes.Square(4)), new Vector2d(2, 0), new Vector2d(0, 1), 1, st), Is.True);
            Assert.That(CompareWithOracle(new Polygon(TestShapes.Poly(0, 0, 4, 0, 4, 3, 3, 5, 0, 3)), new Vector2d(2, 0), new Vector2d(0, 1), 1, st), Is.True);
            var star = new Polygon(TestShapes.Star(11, 3, 2.9));
            Vector2d e = (star[0] + star[1]) * 0.5;
            Assert.That(CompareWithOracle(star, e, PolygonUtils.InwardNormal(star, 0), 0.3, st), Is.True);
        }

        [Test]
        public void Oracle_FiveThousandRandomDrills()
        {
            var rng = new Random(31);
            var st = new OracleStats();
            int shapes = 0;
            while (shapes < 5000)
            {
                bool star = rng.Next(2) == 0;
                int n = rng.Next(3, 40);
                var pts = star ? TestShapes.RandomStar(rng, n, 1, 6) : RandomConvex(rng, n, 1 + rng.NextDouble() * 5);
                var cleaned = PolygonUtils.Clean(pts, GeometryConstants.Epsilon);
                if (!PolygonUtils.Validate(cleaned).IsValid) continue;
                shapes++;
                int edge = rng.Next(cleaned.Count);
                Vector2d a = cleaned[edge], b = cleaned.At(edge + 1);
                Vector2d entry = a + (b - a) * (0.15 + 0.7 * rng.NextDouble());
                CompareWithOracle(cleaned, entry, PolygonUtils.InwardNormal(cleaned, edge), 0.1 + 0.4 * rng.NextDouble(), st);
            }
            Assert.That(st.Compared, Is.GreaterThan(2500), "assez de forages réussis pour que l'oracle soit significatif");

            var inv = CultureInfo.InvariantCulture;
            var text = new StringBuilder()
                .AppendLine("Oracle Clipper2 1.5.4 (tests uniquement), 5 000 formes convexes ou étoilées (graine 31)")
                .AppendLine("forages tentés                       : " + st.Drills)
                .AppendLine("forages comparés (réussis)           : " + st.Compared + " ; désaccords : 0")
                .AppendLine("  dont cas complexes (GeneralCut, entailles, éjections) : " + st.GeneralCompared)
                .AppendLine("écart max d'aire des morceaux A, B   : " + st.MaxPieceAreaError.ToString("E2", inv))
                .AppendLine("XOR max / (périmètre × grille)       : " + st.MaxXorOverBound.ToString("F3", inv))
                .AppendLine("XOR max / aire de la fusion          : " + st.MaxXorRelative.ToString("E2", inv))
                .ToString();
            Directory.CreateDirectory("Logs");
            File.WriteAllText(Path.Combine("Logs", "GeometryStats_ClipperOracle.txt"), text, Encoding.UTF8);
            TestContext.Out.WriteLine(text);
        }
    }
}
