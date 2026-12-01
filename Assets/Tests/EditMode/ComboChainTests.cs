using System;
using NUnit.Framework;
using Topiaire.Core;

namespace Topiaire.Tests.EditMode
{
    /// <summary>
    /// Chaîne de forages rapprochés (score) : ×1 au premier forage, +1 par forage dans la fenêtre, plafond,
    /// retour à ×1 après une pause trop longue, meilleur multiplicateur conservé.
    /// </summary>
    public class ComboChainTests
    {
        [Test]
        public void BeforeAnyDrill_NoChainIsOpen()
        {
            var c = new ComboChain(3.0, 5);
            Assert.That(c.Multiplier, Is.EqualTo(0));
            Assert.That(c.Best, Is.EqualTo(0));
            Assert.That(c.IsAlive(0.0), Is.False);
            Assert.That(c.Remaining01(0.0), Is.EqualTo(0.0));
            Assert.That(c.NextMultiplier(0.0), Is.EqualTo(1));
        }

        [Test]
        public void FirstDrill_IsTimesOne()
        {
            var c = new ComboChain(3.0, 5);
            Assert.That(c.Register(12.0), Is.EqualTo(1));
            Assert.That(c.Multiplier, Is.EqualTo(1));
            Assert.That(c.Best, Is.EqualTo(1));
        }

        [Test]
        public void DrillsInsideTheWindow_RaiseTheMultiplierByOne()
        {
            var c = new ComboChain(3.0, 5);
            Assert.That(c.Register(0.0), Is.EqualTo(1));
            Assert.That(c.Register(1.0), Is.EqualTo(2));
            Assert.That(c.Register(2.5), Is.EqualTo(3));
            Assert.That(c.Best, Is.EqualTo(3));
        }

        [Test]
        public void Multiplier_IsCappedAtMax()
        {
            var c = new ComboChain(3.0, 3);
            c.Register(0.0);
            c.Register(1.0);
            Assert.That(c.Register(2.0), Is.EqualTo(3));
            Assert.That(c.Register(3.0), Is.EqualTo(3));
            Assert.That(c.NextMultiplier(3.5), Is.EqualTo(3));
            Assert.That(c.Best, Is.EqualTo(3));
        }

        [Test]
        public void GapLongerThanTheWindow_RestartsAtOne_AndKeepsBest()
        {
            var c = new ComboChain(3.0, 5);
            c.Register(0.0);
            c.Register(1.0);
            Assert.That(c.Register(4.5), Is.EqualTo(1), "3,5 s après le précédent : chaîne rompue");
            Assert.That(c.Multiplier, Is.EqualTo(1));
            Assert.That(c.Best, Is.EqualTo(2));
        }

        [Test]
        public void WindowBoundary_IsInclusive()
        {
            var c = new ComboChain(3.0, 5);
            c.Register(0.0);
            Assert.That(c.IsAlive(3.0), Is.True);
            Assert.That(c.Register(3.0), Is.EqualTo(2));
        }

        [Test]
        public void Remaining_DrainsLinearlyAndClosesTheChain()
        {
            var c = new ComboChain(4.0, 5);
            c.Register(10.0);
            Assert.That(c.IsAlive(10.0), Is.True);
            Assert.That(c.Remaining01(10.0), Is.EqualTo(1.0).Within(1e-12));
            Assert.That(c.Remaining01(11.0), Is.EqualTo(0.75).Within(1e-12));
            Assert.That(c.Remaining01(13.0), Is.EqualTo(0.25).Within(1e-12));
            Assert.That(c.NextMultiplier(13.0), Is.EqualTo(2));
            Assert.That(c.IsAlive(14.001), Is.False);
            Assert.That(c.Remaining01(15.0), Is.EqualTo(0.0));
            Assert.That(c.NextMultiplier(15.0), Is.EqualTo(1));
        }

        [Test]
        public void Reset_ClosesTheChainAndForgetsBest()
        {
            var c = new ComboChain(3.0, 5);
            c.Register(0.0);
            c.Register(1.0);
            c.Reset();
            Assert.That(c.Multiplier, Is.EqualTo(0));
            Assert.That(c.Best, Is.EqualTo(0));
            Assert.That(c.IsAlive(1.0), Is.False);
            Assert.That(c.Register(1.5), Is.EqualTo(1), "après Reset, le temps repart de zéro");
        }

        [Test]
        public void InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ComboChain(0.0, 5));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ComboChain(-1.0, 5));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ComboChain(double.NaN, 5));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ComboChain(double.PositiveInfinity, 5));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ComboChain(3.0, 0));

            var c = new ComboChain(3.0, 5);
            Assert.Throws<ArgumentException>(() => c.Register(double.NaN));
            c.Register(5.0);
            Assert.Throws<ArgumentOutOfRangeException>(() => c.Register(4.0), "le temps ne recule pas");
        }
    }
}
