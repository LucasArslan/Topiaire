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

                // 2 bis. Combinaisons : une pastille chacune, une seule choisie ; masquées quand les Options sont ouvertes.
                var suits = AssetDatabase.LoadAssetAtPath<SuitPalette>("Assets/Data/SuitPalette.asset");
                controller.BuildSuitSwatches(suits);
                VisualElement swatches = root.Q<VisualElement>("suit-swatches");
                Assert.That(swatches.childCount, Is.EqualTo(suits.suits.Count));
                Assert.That(swatches.Query<Button>(className: "suit-swatch-selected").ToList().Count, Is.EqualTo(1));
                Assert.That(root.Q<VisualElement>("title-suit").ClassListContains("hidden"), Is.False);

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

        [Test]
        public void UIController_ShowsGemsComboVictoryBreakdownAndOptions()
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/TopiaireUI.uxml");
            var go = new GameObject("UITest2");
            try
            {
                var controller = go.AddComponent<TopiaireUIController>();
                VisualElement root = tree.Instantiate();
                controller.BindTree(root);
                controller.ShowHud();

                // Gemmes, aliens et combo
                controller.UpdateHudExtras(1, 3, 2, 4, 2, 3, 0.5f);
                Assert.That(root.Q<Label>("hud-gems").text, Is.EqualTo("♦ 1 / 3"));
                Assert.That(root.Q<Label>("hud-gems").ClassListContains("hidden"), Is.False);
                Assert.That(root.Q<Label>("hud-aliens").text, Does.Contain("2"));
                Assert.That(root.Q<VisualElement>("hud-combo").ClassListContains("hidden"), Is.False);
                Assert.That(root.Q<Label>("hud-combo-label").text, Does.Contain("×2"));
                Assert.That(root.Q<Label>("hud-combo-next").text, Does.Contain("×3"));

                controller.UpdateHudExtras(0, 0, 0, 0, 0, 1, 0f);
                Assert.That(root.Q<Label>("hud-gems").ClassListContains("hidden"), Is.True, "niveau sans gemme");
                Assert.That(root.Q<Label>("hud-aliens").ClassListContains("hidden"), Is.True, "niveau sans alien");
                Assert.That(root.Q<VisualElement>("hud-combo").ClassListContains("hidden"), Is.True, "aucune chaîne ouverte");

                // Victoire : détail du score, record, conditions des étoiles
                controller.ShowVictory(3, 1234f, 6, true);
                controller.ShowVictoryDetails(new VictoryBreakdown
                {
                    AreaScore = 800f, EnemyScore = 150f, GemScore = 200f, BonusScore = 0f, TimeBonus = 84f,
                    BestCombo = 3, GemsCollected = 2, GemsTotal = 3, IsNewRecord = true,
                    Goals = new[] { new StarGoal("Tailler le buisson", true, false), new StarGoal("Sans perdre de vie", false, true) },
                });
                Assert.That(root.Q<Label>("victory-stars").text, Is.EqualTo("★★★"));
                Assert.That(root.Q<Label>("victory-record").ClassListContains("hidden"), Is.False);
                VisualElement breakdown = root.Q<VisualElement>("victory-breakdown");
                Assert.That(breakdown.ClassListContains("hidden"), Is.False);
                string all = string.Join("|", breakdown.Query<Label>().ToList().ConvertAll(l => l.text));
                Assert.That(all, Does.Contain("800").And.Contain("150").And.Contain("2 / 3").And.Contain("×3"));
                Assert.That(root.Q<VisualElement>("victory-goals").Query<Label>().ToList().Count, Is.GreaterThanOrEqualTo(2));

                // Options : réglages présents
                Assert.That(root.Q<Slider>("opt-music"), Is.Not.Null);
                Assert.That(root.Q<Slider>("opt-sfx"), Is.Not.Null);
                Assert.That(root.Q<Toggle>("opt-shake"), Is.Not.Null);
                Assert.That(root.Q<Button>("btn-pause-options"), Is.Not.Null);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
