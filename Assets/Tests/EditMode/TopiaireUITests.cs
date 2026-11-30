using NUnit.Framework;
using Topiaire.Gameplay;
using Topiaire.Gameplay.Config;
using Topiaire.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Topiaire.Tests.EditMode
{
    /// <summary>Vérifie le chargement UXML/USS et toutes les vues du contrôleur UI Toolkit (HUD et 5 menus).</summary>
    public class TopiaireUITests
    {
        [Test]
        public void UIController_SwitchesScreensPopulatesLevelCardsAndUpdatesHud()
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/TopiaireUI.uxml");
            Assert.That(tree, Is.Not.Null, "Assets/UI/TopiaireUI.uxml manquant.");

            var go = new GameObject("UITest");
            try
            {
                var controller = go.AddComponent<TopiaireUIController>();
                VisualElement root = tree.Instantiate();
                controller.BindTree(root);

                // 1. HUD
                controller.ShowHud();
                Assert.That(controller.ActiveScreen, Is.EqualTo(TopiaireUIController.ScreenState.Hud));
                controller.UpdateHud("Niveau 1-3 — Cœur de mousse", 2, true, 22f, 45f, 0.49f, true, 350f, 4, true, 87f);
                Assert.That(root.Q<Label>("hud-hearts").text, Is.EqualTo("♥ ♥"));
                Assert.That(root.Q<Label>("hud-invulnerable").ClassListContains("hidden"), Is.False);
                Assert.That(root.Q<Label>("hud-score").text, Is.EqualTo("350"));
                Assert.That(root.Q<Label>("hud-timer").ClassListContains("hidden"), Is.False);

                // 2. Titre
                var progress = new PlayerProgress();
                progress.RecordVictory("1-1", 3, 500f, "1-2");
                controller.ShowTitle(progress);
                Assert.That(controller.ActiveScreen, Is.EqualTo(TopiaireUIController.ScreenState.Title));
                Assert.That(root.Q<VisualElement>("title-overlay").ClassListContains("hidden"), Is.False);
                Assert.That(root.Q<VisualElement>("hud-layer").ClassListContains("hidden"), Is.True);
                Assert.That(root.Q<Label>("title-stars").text, Does.Contain("3"));

                // 3. Sélection de niveau (débloqué vs verrouillé)
                var l11 = AssetDatabase.LoadAssetAtPath<LevelData>("Assets/Data/Levels/Level_1-1.asset");
                var l12 = AssetDatabase.LoadAssetAtPath<LevelData>("Assets/Data/Levels/Level_1-2.asset");
                var l23 = AssetDatabase.LoadAssetAtPath<LevelData>("Assets/Data/Levels/Level_2-3.asset");
                controller.ShowLevelSelect(progress, new[] { l11, l12, l23 });
                Assert.That(controller.ActiveScreen, Is.EqualTo(TopiaireUIController.ScreenState.LevelSelect));
                Assert.That(root.Q<Button>("level-card-1-1").enabledSelf, Is.True);
                Assert.That(root.Q<Button>("level-card-1-2").enabledSelf, Is.True);
                Assert.That(root.Q<Button>("level-card-2-3").enabledSelf, Is.False, "2-3 pas encore débloqué");

                // 4. Pause, Victoire, Défaite
                controller.ShowPause();
                Assert.That(root.Q<VisualElement>("pause-overlay").ClassListContains("hidden"), Is.False);

                controller.ShowVictory(2, 610f, 7, false);
                Assert.That(root.Q<VisualElement>("victory-overlay").ClassListContains("hidden"), Is.False);
                Assert.That(root.Q<Label>("victory-stars").text, Is.EqualTo("★★☆"));
                Assert.That(root.Q<Button>("btn-victory-next").ClassListContains("hidden"), Is.True);

                controller.ShowDefeat("Le noyau a été détruit.");
                Assert.That(root.Q<VisualElement>("defeat-overlay").ClassListContains("hidden"), Is.False);
                Assert.That(root.Q<Label>("defeat-reason").text, Is.EqualTo("Le noyau a été détruit."));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
