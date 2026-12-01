using NUnit.Framework;
using Topiaire.Gameplay.Config;
using UnityEngine;

namespace Topiaire.Tests.EditMode
{
    /// <summary>Valeurs de départ des ScriptableObject conformes au CdC.</summary>
    public class ConfigTests
    {
        [Test]
        public void GameConfig_DefaultsMatchTheSpecification()
        {
            var c = ScriptableObject.CreateInstance<GameConfig>();
            try
            {
                Assert.That(c.coreMargin, Is.EqualTo(0.6f));         // §3.2
                Assert.That(c.growthInterval, Is.EqualTo(8f));       // §4.1
                Assert.That(c.growthAnnounceDelay, Is.EqualTo(1f));  // §4.1
                Assert.That(c.budSize, Is.EqualTo(0.4f));            // §4.1
                Assert.That(c.diffuseGrowthDelta, Is.EqualTo(0.05f));// §4.1
                Assert.That(c.invulnerabilityDuration, Is.EqualTo(1.5f)); // §4.2
                Assert.That(c.closingDuration, Is.EqualTo(0.25f));   // §5.6
                Assert.That(c.minFragmentArea, Is.EqualTo(0.01f));   // §5.4
                Assert.That(c.maxFragments, Is.EqualTo(150));        // §5.4
                Assert.That(c.defaultLives, Is.EqualTo(3));          // §2
            }
            finally { Object.DestroyImmediate(c); }
        }

        [Test]
        public void GameConfig_ScoringAndFeedbackDefaultsAreUsable()
        {
            var c = ScriptableObject.CreateInstance<GameConfig>();
            try
            {
                Assert.That(c.comboWindow, Is.GreaterThan(0f));
                Assert.That(c.comboMaxMultiplier, Is.GreaterThanOrEqualTo(2));
                Assert.That(c.gemPoints, Is.GreaterThan(0));
                Assert.That(c.gemHoverHeight, Is.GreaterThan(0f));
                Assert.That(c.gemCollectRadius, Is.GreaterThan(0f));
                Assert.That(c.allEnemiesBonus, Is.GreaterThanOrEqualTo(0));
                Assert.That(c.timeBonusPerSecond, Is.EqualTo(5f), "bonus de temps historique (5 points/s)");
                Assert.That(c.timerWarningSeconds, Is.GreaterThan(0f));
                Assert.That(c.sfxVolume, Is.InRange(0.01f, 1f));
            }
            finally { Object.DestroyImmediate(c); }
        }

        [Test]
        public void HazardZone_DefaultDurationsMatchTheSpecification()
        {
            var h = new HazardZoneDefinition();
            Assert.That(h.dormantDuration, Is.EqualTo(2f));   // §4.2
            Assert.That(h.alertDuration, Is.EqualTo(0.8f));
            Assert.That(h.activeDuration, Is.EqualTo(1.5f));
        }

        [Test]
        public void GameConfigAsset_ExistsInTheProject()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Data/GameConfig.asset");
            Assert.That(asset, Is.Not.Null, "Assets/Data/GameConfig.asset est manquant.");
        }

        [Test]
        public void InputActions_DeclareTheFourActionsOfTheSpecification()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(
                "Assets/Input/Topiaire.inputactions");
            Assert.That(asset, Is.Not.Null, "Assets/Input/Topiaire.inputactions est manquant.");
            var map = asset.FindActionMap("Gameplay", throwIfNotFound: true);
            foreach (var name in new[] { "Move", "Drill", "RocketJump", "Pause" })
            {
                var action = map.FindAction(name);
                Assert.That(action, Is.Not.Null, name);
                Assert.That(action.bindings.Count, Is.GreaterThan(0), name + " n'a aucune touche.");
            }
        }

        [Test]
        public void Levels_1_1_To_2_3_ExistAreValidAndChained()
        {
            string[] ids = { "1-1", "1-2", "1-3", "2-1", "2-2", "2-3" };
            var loaded = new LevelData[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                string path = $"Assets/Data/Levels/Level_{ids[i]}.asset";
                loaded[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelData>(path);
                Assert.That(loaded[i], Is.Not.Null, "Asset manquant : " + path);
                Assert.That(loaded[i].levelId, Is.EqualTo(ids[i]));

                var pts = new System.Collections.Generic.List<Topiaire.Core.Vector2d>(loaded[i].initialContour.Count);
                foreach (Vector2 v in loaded[i].initialContour)
                    pts.Add(Topiaire.Core.PolygonUtils.Snap(new Topiaire.Core.Vector2d(v.x, v.y)));
                var poly = new Topiaire.Core.Polygon(pts);
                Assert.That(Topiaire.Core.PolygonUtils.Validate(poly).IsValid, Is.True, "Contour invalide : " + ids[i]);

                if (loaded[i].hasCore)
                {
                    var core = new Topiaire.Core.Vector2d(loaded[i].coreAnchor.x, loaded[i].coreAnchor.y);
                    Assert.That(Topiaire.Core.Predicates.PointInPolygon(core, poly), Is.True, "Noyau hors contour : " + ids[i]);
                }
                foreach (EnemyDefinition e in loaded[i].enemies)
                    Assert.That(e.anchor.edgeIndex, Is.LessThan(poly.Count), "Ancre ennemi hors bornes : " + ids[i]);
                foreach (GrowthSourceDefinition g in loaded[i].growthSources)
                    Assert.That(g.anchor.edgeIndex, Is.LessThan(poly.Count), "Ancre bourgeon hors bornes : " + ids[i]);
                foreach (EdgeAnchor gem in loaded[i].gems)
                    Assert.That(gem.edgeIndex, Is.LessThan(poly.Count), "Ancre gemme hors bornes : " + ids[i]);
            }

            for (int i = 0; i + 1 < loaded.Length; i++)
                Assert.That(loaded[i].nextLevel, Is.SameAs(loaded[i + 1]), "Chaînage rompu après " + ids[i]);
        }

        [Test]
        public void BackgroundMusicClip_ExistsAndIsValid()
        {
            var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Music/Cok Güzel.mp3");
            Assert.That(clip, Is.Not.Null, "Assets/Audio/Music/Cok Güzel.mp3 manquant.");
            Assert.That(clip.length, Is.GreaterThan(1f));
        }
    }
}
