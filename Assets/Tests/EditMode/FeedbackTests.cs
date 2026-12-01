using System;
using NUnit.Framework;
using Topiaire.Core;
using Topiaire.Gameplay;

namespace Topiaire.Tests.EditMode
{
    /// <summary>Retours au joueur : message de chaque refus de forage, sons de synthèse exploitables.</summary>
    public class FeedbackTests
    {
        [Test]
        public void EveryDrillRefusal_HasAFrenchMessage_ExceptNone()
        {
            Assert.That(DrillRefusalText.For(DrillRefusal.None), Is.Empty);
            foreach (DrillRefusal r in (DrillRefusal[])Enum.GetValues(typeof(DrillRefusal)))
            {
                if (r == DrillRefusal.None) continue;
                string text = DrillRefusalText.For(r);
                Assert.That(text, Is.Not.Null.And.Not.Empty, r.ToString());
                Assert.That(text.Length, Is.LessThanOrEqualTo(32), "message trop long pour une bulle : " + r);
            }
        }

        [Test]
        public void SfxSynth_EveryClipIsShortFiniteAudibleAndClickFree()
        {
            const int rate = SfxSynth.SampleRate;
            foreach (SfxId id in (SfxId[])Enum.GetValues(typeof(SfxId)))
            {
                float[] s = SfxSynth.Render(id);
                Assert.That(s, Is.Not.Null, id.ToString());
                Assert.That(s.Length, Is.InRange(rate / 50, rate * 2), id + " : durée hors [20 ms, 2 s]");
                float peak = 0f;
                int invalid = 0;
                foreach (float v in s)
                {
                    if (float.IsNaN(v) || float.IsInfinity(v)) invalid++;
                    else peak = Math.Max(peak, Math.Abs(v));
                }
                Assert.That(invalid, Is.EqualTo(0), id + " : échantillons invalides");
                Assert.That(peak, Is.InRange(0.05f, 1f), id + " : niveau crête");
                Assert.That(Math.Abs(s[0]), Is.LessThan(0.01f), id + " : clic au début");
                Assert.That(Math.Abs(s[s.Length - 1]), Is.LessThan(0.01f), id + " : clic à la fin");
            }
        }

        [Test]
        public void SfxSynth_IsDeterministic()
        {
            float[] a = SfxSynth.Render(SfxId.Drill);
            float[] b = SfxSynth.Render(SfxId.Drill);
            Assert.That(b, Is.EqualTo(a));
        }
    }
}
