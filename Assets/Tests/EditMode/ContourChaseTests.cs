using System;
using NUnit.Framework;
using Topiaire.Core;

namespace Topiaire.Tests.EditMode
{
    /// <summary>Poursuite du robot par les ennemis : chemin le plus court sur le contour fermé, cap stable, inertie.</summary>
    public class ContourChaseTests
    {
        [Test]
        public void SignedDistance_TakesTheShortestWayAroundTheContour()
        {
            Assert.That(ContourChase.SignedDistance(1, 3, 16), Is.EqualTo(2).Within(1e-12));
            Assert.That(ContourChase.SignedDistance(3, 1, 16), Is.EqualTo(-2).Within(1e-12));
            Assert.That(ContourChase.SignedDistance(15, 1, 16), Is.EqualTo(2).Within(1e-12), "passe par l'origine");
            Assert.That(ContourChase.SignedDistance(1, 15, 16), Is.EqualTo(-2).Within(1e-12));
            Assert.That(ContourChase.SignedDistance(0, 8, 16), Is.EqualTo(8).Within(1e-12), "antipode : sens positif");
            Assert.That(ContourChase.SignedDistance(5, 5, 16), Is.EqualTo(0).Within(1e-12));
        }

        [Test]
        public void SignedDistance_RejectsAnEmptyContour()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ContourChase.SignedDistance(0, 1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => ContourChase.SignedDistance(0, 1, double.NaN));
        }

        [Test]
        public void Steer_HeadsTowardTheTarget()
        {
            Assert.That(ContourChase.Steer(3, -1, 0.3, 30), Is.EqualTo(1));
            Assert.That(ContourChase.Steer(-3, 1, 0.3, 30), Is.EqualTo(-1));
        }

        [Test]
        public void Steer_KeepsItsHeadingOnTopOfTheTargetAndAtTheAntipode()
        {
            // Juste sous le robot, ou exactement à l'opposé : pas de demi-tours à chaque image.
            Assert.That(ContourChase.Steer(0.2, -1, 0.3, 30), Is.EqualTo(-1));
            Assert.That(ContourChase.Steer(-0.2, 1, 0.3, 30), Is.EqualTo(1));
            Assert.That(ContourChase.Steer(14.9, -1, 0.3, 30), Is.EqualTo(-1));
            Assert.That(ContourChase.Steer(-14.9, 1, 0.3, 30), Is.EqualTo(1));
            Assert.That(ContourChase.Steer(0.1, 0, 0.3, 30), Is.EqualTo(1), "sans cap : sens positif");
        }

        [Test]
        public void Chaser_AlwaysReachesAStillTarget()
        {
            const double length = 30, dt = 0.02, speed = 1.2;
            for (double start = 0; start < length; start += 0.37)
            {
                double s = start;
                int heading = 1;
                bool reached = false;
                for (double t = 0; t < length / speed && !reached; t += dt)
                {
                    double d = ContourChase.SignedDistance(s, 11, length);
                    heading = ContourChase.Steer(d, heading, 0.3, length);
                    s = ContourPath.Wrap(s + heading * speed * dt, length);
                    reached = Math.Abs(ContourChase.SignedDistance(s, 11, length)) < 0.3;
                }
                Assert.That(reached, Is.True, "départ " + start);
            }
        }

        [Test]
        public void Notices_HasHysteresis()
        {
            Assert.That(ContourChase.Notices(false, 5.9, 6, 1.4), Is.True);
            Assert.That(ContourChase.Notices(false, 6.1, 6, 1.4), Is.False);
            Assert.That(ContourChase.Notices(true, 8.3, 6, 1.4), Is.True, "reste en chasse jusqu'à 8,4");
            Assert.That(ContourChase.Notices(true, 8.5, 6, 1.4), Is.False);
        }

        [Test]
        public void Approach_LimitsTheAcceleration()
        {
            Assert.That(ContourChase.Approach(0, 2, 0.5), Is.EqualTo(0.5).Within(1e-12));
            Assert.That(ContourChase.Approach(1.8, 2, 0.5), Is.EqualTo(2).Within(1e-12));
            Assert.That(ContourChase.Approach(2, -2, 0.5), Is.EqualTo(1.5).Within(1e-12), "freine avant de repartir");
        }

        [Test]
        public void IsBlocked_OnlyBySomeoneCloseAhead()
        {
            Assert.That(ContourChase.IsBlocked(0.5, 1, 1.1), Is.True);
            Assert.That(ContourChase.IsBlocked(-0.5, 1, 1.1), Is.False, "derrière");
            Assert.That(ContourChase.IsBlocked(-0.5, -1, 1.1), Is.True);
            Assert.That(ContourChase.IsBlocked(1.5, 1, 1.1), Is.False, "trop loin");
            Assert.That(ContourChase.IsBlocked(0, 1, 1.1), Is.False, "superposés : on les laisse se séparer");
        }
    }
}
