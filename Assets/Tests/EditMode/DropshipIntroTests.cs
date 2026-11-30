using NUnit.Framework;
using Topiaire.Gameplay;
using Topiaire.Gameplay.Config;
using UnityEngine;

namespace Topiaire.Tests.EditMode
{
    /// <summary>Vérifie la machine à états de la séquence d'arrivée du vaisseau en début de manche (DropshipIntro).</summary>
    public class DropshipIntroTests
    {
        [Test]
        public void DropshipIntro_ProgressesThroughSwoopDropDepartAndAllowsSkip()
        {
            var planetGo = new GameObject("PlanetTest");
            var playerGo = new GameObject("PlayerTest");
            var visualGo = new GameObject("Visual");
            visualGo.transform.SetParent(playerGo.transform, false);
            var introGo = new GameObject("DropshipIntroTest");

            var cfg = ScriptableObject.CreateInstance<GameConfig>();
            var lvl = ScriptableObject.CreateInstance<LevelData>();
            lvl.initialContour.AddRange(new[] { new Vector2(0, 0), new Vector2(5, 0), new Vector2(5, 5), new Vector2(0, 5) });

            try
            {
                var planet = planetGo.AddComponent<Planet>();
                Assert.That(planet.Configure(cfg, lvl), Is.True);

                var player = playerGo.AddComponent<PlayerController>();
                player.Place(planet, 2.5);

                var intro = introGo.AddComponent<DropshipIntro>();
                var so = new UnityEditor.SerializedObject(intro);
                so.FindProperty("planet").objectReferenceValue = planet;
                so.FindProperty("player").objectReferenceValue = player;
                so.ApplyModifiedPropertiesWithoutUndo();

                intro.Begin();
                Assert.That(intro.CurrentPhase, Is.EqualTo(DropshipIntro.Phase.Swooping));
                Assert.That(visualGo.activeSelf, Is.False, "Robot caché à bord pendant l'approche");

                intro.Step(0.70f);
                Assert.That(intro.CurrentPhase, Is.EqualTo(DropshipIntro.Phase.Dropping));
                Assert.That(visualGo.activeSelf, Is.True, "Robot visible dans le faisceau tracteur");

                intro.Step(0.60f);
                Assert.That(intro.CurrentPhase, Is.EqualTo(DropshipIntro.Phase.Departing));
                Assert.That(intro.IsDelivering, Is.False, "Le joueur a déjà récupéré le contrôle à l'atterrissage");

                intro.Step(0.80f);
                Assert.That(intro.CurrentPhase, Is.EqualTo(DropshipIntro.Phase.Done));

                // Vérifie aussi le saut immédiat (SkipToTouchdown).
                intro.Begin();
                Assert.That(intro.IsDelivering, Is.True);
                intro.SkipToTouchdown();
                Assert.That(intro.CurrentPhase, Is.EqualTo(DropshipIntro.Phase.Departing));
                Assert.That(visualGo.activeSelf, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(introGo);
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(planetGo);
                Object.DestroyImmediate(cfg);
                Object.DestroyImmediate(lvl);
            }
        }
    }
}
