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
    }
}
