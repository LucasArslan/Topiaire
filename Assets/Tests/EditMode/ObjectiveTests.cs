using NUnit.Framework;
using Topiaire.Core;

namespace Topiaire.Tests.EditMode
{
    /// <summary>Objectifs de niveau (CdC §3.1 pourcentage, §3.2 cœur), dans Core.</summary>
    public class ObjectiveTests
    {
        private const double Eps = 1e-12;

        // ---------- PercentObjective (CdC §3.1 : progression = (A0 − A) / (A0 − Acible)) ----------

        [Test]
        public void Percent_TargetAreaIsTheInitialAreaMinusThePercent()
        {
            var o = new PercentObjective(40);
            Assert.That(o.TargetArea(100), Is.EqualTo(60).Within(Eps));
            Assert.That(o.TargetPercent, Is.EqualTo(40));
        }

        [Test]
        public void Percent_ProgressFollowsTheFormula()
        {
            var o = new PercentObjective(40);
            Assert.That(o.Progress(new ObjectiveState(100, 100, false)), Is.EqualTo(0).Within(Eps));
            Assert.That(o.Progress(new ObjectiveState(100, 80, false)), Is.EqualTo(0.5).Within(Eps));
            Assert.That(o.Progress(new ObjectiveState(100, 60, false)), Is.EqualTo(1).Within(Eps));
        }

        [Test]
        public void Percent_ProgressIsClampedBetweenZeroAndOne()
        {
            var o = new PercentObjective(40);
            Assert.That(o.Progress(new ObjectiveState(100, 10, false)), Is.EqualTo(1));
            // Repousse au-delà de l'aire initiale : la progression ne devient pas négative.
            Assert.That(o.Progress(new ObjectiveState(100, 120, false)), Is.EqualTo(0));
        }

        [Test]
        public void Percent_IsSatisfiedExactlyAtTheTarget()
        {
            var o = new PercentObjective(40);
            Assert.That(o.IsSatisfied(new ObjectiveState(100, 60.0001, false)), Is.False);
            Assert.That(o.IsSatisfied(new ObjectiveState(100, 60, false)), Is.True);
            Assert.That(o.IsSatisfied(new ObjectiveState(100, 30, false)), Is.True);
            Assert.That(o.IsFailed(new ObjectiveState(100, 30, false)), Is.False);
        }

        [Test]
        public void Percent_ZeroTargetIsSatisfiedAtOnce()
        {
            var o = new PercentObjective(0);
            Assert.That(o.Progress(new ObjectiveState(100, 100, false)), Is.EqualTo(1));
            Assert.That(o.IsSatisfied(new ObjectiveState(100, 100, false)), Is.True);
        }

        [Test]
        public void Percent_RejectsAnOutOfRangeTarget()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new PercentObjective(-1));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new PercentObjective(100));
        }

        [Test]
        public void Percent_DestroyedPercentIsMeasuredFromTheInitialArea()
        {
            Assert.That(new ObjectiveState(200, 150, false).DestroyedPercent, Is.EqualTo(25).Within(Eps));
            Assert.That(new ObjectiveState(0, 0, false).DestroyedPercent, Is.EqualTo(0));
        }

        // ---------- CoreObjective (CdC §3.2) ----------

        [Test]
        public void Core_NeedsThePercentAndTheCore()
        {
            var o = new CoreObjective(50, 0.6);
            Assert.That(o.IsSatisfied(new ObjectiveState(100, 50, true)), Is.True);
            Assert.That(o.IsSatisfied(new ObjectiveState(100, 51, true)), Is.False);
            Assert.That(o.IsSatisfied(new ObjectiveState(100, 50, false)), Is.False);
        }

        [Test]
        public void Core_LosingTheCoreFailsTheLevel()
        {
            var o = new CoreObjective(50, 0.6);
            Assert.That(o.IsFailed(new ObjectiveState(100, 90, true)), Is.False);
            Assert.That(o.IsFailed(new ObjectiveState(100, 90, false)), Is.True);
        }

        [Test]
        public void Core_GalleryFarFromTheCoreIsAllowed()
        {
            var o = new CoreObjective(50, 0.6);
            // Galerie de E = (0, 0) vers +x, longueur 4, largeur 1 : bande |y| ≤ 0,5.
            Assert.That(o.GalleryClearsCore(new Vector2d(0, 0), new Vector2d(1, 0), 1, 4, new Vector2d(2, 1.2)), Is.True);
            Assert.That(o.GalleryClearsCore(new Vector2d(0, 0), new Vector2d(1, 0), 1, 4, new Vector2d(4.7, 0)), Is.True);
        }

        [Test]
        public void Core_GalleryWithinTheMarginIsRefused()
        {
            var o = new CoreObjective(50, 0.6);
            Vector2d e = new Vector2d(0, 0), d = new Vector2d(1, 0);
            Assert.That(o.GalleryClearsCore(e, d, 1, 4, new Vector2d(2, 0)), Is.False, "dans la galerie");
            Assert.That(o.GalleryClearsCore(e, d, 1, 4, new Vector2d(2, 1.0)), Is.False, "à 0,5 du bord");
            Assert.That(o.GalleryClearsCore(e, d, 1, 4, new Vector2d(4.5, 0.6)), Is.False, "près du coin de sortie");
            Assert.That(o.GalleryClearsCore(e, d, 1, 4, new Vector2d(-0.5, 0)), Is.False, "juste avant l'entrée");
        }

        [Test]
        public void Core_MarginIsMeasuredAlongAnyDirection()
        {
            var o = new CoreObjective(50, 1);
            // Direction non normalisée et diagonale : même résultat que la direction unitaire.
            Vector2d e = new Vector2d(1, 1), d = new Vector2d(3, 3);
            double r = System.Math.Sqrt(0.5);
            Vector2d side = new Vector2d(-r, r); // perpendiculaire unitaire
            Vector2d mid = e + new Vector2d(r, r) * 2;
            Assert.That(o.GalleryClearsCore(e, d, 1, 4, mid + side * 1.49), Is.False);
            Assert.That(o.GalleryClearsCore(e, d, 1, 4, mid + side * 1.51), Is.True);
        }

        [Test]
        public void Core_RejectsANegativeMargin()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new CoreObjective(50, -0.1));
        }

        // ---------- ObjectiveSet : tous les objectifs doivent être satisfaits (LevelData) ----------

        [Test]
        public void Set_IsSatisfiedOnlyWhenEveryObjectiveIs()
        {
            var set = new ObjectiveSet(new LevelObjective[] { new PercentObjective(30), new CoreObjective(50, 0.6) });
            Assert.That(set.IsSatisfied(new ObjectiveState(100, 60, true)), Is.False);
            Assert.That(set.IsSatisfied(new ObjectiveState(100, 50, true)), Is.True);
        }

        [Test]
        public void Set_FailsAsSoonAsOneObjectiveFails()
        {
            var set = new ObjectiveSet(new LevelObjective[] { new PercentObjective(30), new CoreObjective(50, 0.6) });
            Assert.That(set.IsFailed(new ObjectiveState(100, 90, true)), Is.False);
            Assert.That(set.IsFailed(new ObjectiveState(100, 90, false)), Is.True);
        }

        [Test]
        public void Set_ProgressIsTheLeastAdvancedObjective()
        {
            var set = new ObjectiveSet(new LevelObjective[] { new PercentObjective(20), new PercentObjective(40) });
            Assert.That(set.Progress(new ObjectiveState(100, 80, false)), Is.EqualTo(0.5).Within(Eps));
            Assert.That(set.TargetPercent, Is.EqualTo(40));
        }

        [Test]
        public void Set_EmptyIsNeverSatisfied()
        {
            var set = new ObjectiveSet(new LevelObjective[0]);
            Assert.That(set.IsSatisfied(new ObjectiveState(100, 0, true)), Is.False);
            Assert.That(set.Progress(new ObjectiveState(100, 0, true)), Is.EqualTo(0));
        }

        [Test]
        public void Set_FindsTheCoreObjective()
        {
            var core = new CoreObjective(50, 0.6);
            var set = new ObjectiveSet(new LevelObjective[] { new PercentObjective(30), core });
            Assert.That(set.Core, Is.SameAs(core));
            Assert.That(new ObjectiveSet(new LevelObjective[] { new PercentObjective(30) }).Core, Is.Null);
        }
    }
}
