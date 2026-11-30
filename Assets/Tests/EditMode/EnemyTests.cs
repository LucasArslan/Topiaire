using System.Collections.Generic;
using NUnit.Framework;
using Topiaire.Core;
using Topiaire.Gameplay;
using Topiaire.Gameplay.Config;
using UnityEngine;

namespace Topiaire.Tests.EditMode
{
    /// <summary>J4 : abscisse curviligne et sort des corps posés sur (ou sous) la planète après un forage.</summary>
    public class EnemyTests
    {
        private readonly List<Object> _owned = new List<Object>();

        /// <summary>Corps de test : accès à la hauteur, et note s'il a été pris par le forage.</summary>
        private sealed class TestBody : ContourBody
        {
            public bool Swallowed;
            public void SetHeight(float h) => Height = h;
            protected override void OnSwallowed() => Swallowed = true;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _owned)
                if (o != null) Object.DestroyImmediate(o);
            _owned.Clear();
        }

        private Planet Square4()
        {
            var cfg = ScriptableObject.CreateInstance<GameConfig>();
            var level = ScriptableObject.CreateInstance<LevelData>();
            foreach (var v in TestShapes.Square(4)) level.initialContour.Add(new Vector2((float)v.X, (float)v.Y));
            level.drillWidth = 1f;
            var go = new GameObject("planet");
            _owned.Add(go);
            _owned.Add(cfg);
            _owned.Add(level);
            var planet = go.AddComponent<Planet>();
            Assert.That(planet.Configure(cfg, level), Is.True);
            return planet;
        }

        private TestBody Body(Planet planet, double s, float height = 0f)
        {
            var go = new GameObject("body");
            _owned.Add(go);
            var b = go.AddComponent<TestBody>();
            b.SetHeight(height);
            b.Place(planet, s);
            return b;
        }

        // ---------- ContourPath ----------

        [Test]
        public void ContourPath_PointAtAndArcLengthAreInverse()
        {
            var sq = TestShapes.Square(4);
            Assert.That(ContourPath.Length(sq), Is.EqualTo(16).Within(1e-12));
            Vector2d p = ContourPath.PointAt(sq, 9, out int edge, out double t);
            Assert.That(edge, Is.EqualTo(2));
            Assert.That(t, Is.EqualTo(0.25).Within(1e-12));
            Assert.That(p.X, Is.EqualTo(3).Within(1e-12));
            Assert.That(ContourPath.ArcLengthOf(sq, edge, t), Is.EqualTo(9).Within(1e-12));
            Assert.That(ContourPath.PointAt(sq, -1, out _, out _).Y, Is.EqualTo(1).Within(1e-12), "s négative ramenée modulo L");
        }

        [Test]
        public void ContourPath_DistanceTakesTheShortestWay()
        {
            Assert.That(ContourPath.Distance(1, 15, 16), Is.EqualTo(2).Within(1e-12));
            Assert.That(ContourPath.Distance(3, 7, 16), Is.EqualTo(4).Within(1e-12));
            Assert.That(ContourPath.Wrap(-0.5, 16), Is.EqualTo(15.5).Within(1e-12));
        }

        // ---------- Forage : corps en surface et sous la surface ----------

        // Carré 4×4, forage vertical en x = 2, w = 1 : la moitié droite recule de 0,5 vers la gauche.

        [Test]
        public void SurfaceBody_FollowsItsSideOrIsSwallowed()
        {
            Planet planet = Square4();
            TestBody right = Body(planet, 8.5);   // (3,5 ; 4) sur l'arête du haut
            TestBody inGallery = Body(planet, 10); // (2 ; 4)
            Assert.That(planet.TryDrill(new Vector2(2, -0.5f)), Is.EqualTo(DrillRefusal.None));

            Assert.That(right.Swallowed, Is.False);
            Assert.That(right.transform.position.x, Is.EqualTo(3f).Within(1e-4f));
            Assert.That(right.transform.position.y, Is.EqualTo(4f).Within(1e-4f));
            Assert.That(inGallery.Swallowed, Is.True);
        }

        [Test]
        public void UndergroundBody_TheInteriorPointDecides()
        {
            Planet planet = Square4();
            // Sous le bord du haut, à 0,7 de profondeur : (3,5 ; 3,3) puis (2,2 ; 3,3).
            TestBody right = Body(planet, 8.5, -0.7f);
            TestBody under = Body(planet, 9.8, -0.7f);
            Assert.That(right.transform.position.y, Is.EqualTo(3.3f).Within(1e-4f), "placé sous la surface");

            Assert.That(planet.TryDrill(new Vector2(2, -0.5f)), Is.EqualTo(DrillRefusal.None));

            Assert.That(right.Swallowed, Is.False);
            Assert.That(right.transform.position.x, Is.EqualTo(3f).Within(1e-4f), "suit son côté");
            Assert.That(right.transform.position.y, Is.EqualTo(3.3f).Within(1e-4f), "reste à la même profondeur");
            Assert.That(under.Swallowed, Is.True, "sous la galerie : détruit même sous terre");
        }

        [Test]
        public void UndergroundBody_JustInsideOrJustBesideTheGallery()
        {
            // Galerie : x ∈ [1,5 ; 2,5].
            Planet planet = Square4();
            TestBody b = Body(planet, 9.7, -0.7f); // x = 2,3 : dans la galerie
            TestBody c = Body(planet, 9.4, -0.7f); // x = 2,6 : juste à droite
            Assert.That(planet.TryDrill(new Vector2(2, -0.5f)), Is.EqualTo(DrillRefusal.None));
            Assert.That(b.Swallowed, Is.True);
            Assert.That(c.Swallowed, Is.False);
            Assert.That(c.transform.position.x, Is.EqualTo(2.1f).Within(1e-4f));
        }
    }
}
