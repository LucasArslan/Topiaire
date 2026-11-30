using System.IO;
using NUnit.Framework;
using Topiaire.Gameplay;
using UnityEditor;
using UnityEngine.InputSystem;

namespace Topiaire.Tests.EditMode
{
    /// <summary>
    /// Sauvegarde JSON des niveaux débloqués et des étoiles (J5, Application.persistentDataPath) et présence des
    /// bindings clavier (sans manette) dans Topiaire.inputactions.
    /// </summary>
    public class SaveAndInputTests
    {
        private string _tempFile;

        [SetUp]
        public void SetUp()
        {
            _tempFile = Path.Combine(Path.GetTempPath(), "topiaire_test_" + System.Guid.NewGuid().ToString("N") + ".json");
        }

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(_tempFile) && File.Exists(_tempFile)) File.Delete(_tempFile);
        }

        [Test]
        public void Progress_Level1_1IsUnlockedByDefault()
        {
            PlayerProgress p = SaveSystem.Load(_tempFile);
            Assert.That(p.IsUnlocked("1-1"), Is.True);
            Assert.That(p.IsUnlocked("1-2"), Is.False);
            Assert.That(p.GetStars("1-1"), Is.EqualTo(0));
        }

        [Test]
        public void SaveAndLoad_PersistsUnlockedLevelsBestStarsAndBestScore()
        {
            var p = new PlayerProgress();
            p.RecordVictory("1-1", 2, 320f, "1-2");
            // Une seconde partie moins bonne ne fait jamais baisser les étoiles ni le meilleur score.
            p.RecordVictory("1-1", 1, 180f, "1-2");
            p.RecordVictory("1-2", 3, 640f, "1-3");
            SaveSystem.Save(p, _tempFile);

            Assert.That(File.Exists(_tempFile), Is.True);
            PlayerProgress loaded = SaveSystem.Load(_tempFile);
            Assert.That(loaded.IsUnlocked("1-1"), Is.True);
            Assert.That(loaded.IsUnlocked("1-2"), Is.True);
            Assert.That(loaded.IsUnlocked("1-3"), Is.True);
            Assert.That(loaded.IsUnlocked("2-1"), Is.False);
            Assert.That(loaded.GetStars("1-1"), Is.EqualTo(2));
            Assert.That(loaded.GetBestScore("1-1"), Is.EqualTo(320f).Within(1e-3f));
            Assert.That(loaded.GetStars("1-2"), Is.EqualTo(3));
            Assert.That(loaded.TotalStars, Is.EqualTo(5));
        }

        [Test]
        public void Load_CorruptedJson_ReturnsCleanDefaultProgressWithoutThrowing()
        {
            File.WriteAllText(_tempFile, "{ invalid json [[[");
            PlayerProgress loaded = SaveSystem.Load(_tempFile);
            Assert.That(loaded, Is.Not.Null);
            Assert.That(loaded.IsUnlocked("1-1"), Is.True);
            Assert.That(loaded.TotalStars, Is.EqualTo(0));
        }

        [Test]
        public void InputActions_EveryGameplayActionHasKeyboardBindingsOnly()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Input/Topiaire.inputactions");
            Assert.That(asset, Is.Not.Null);
            InputActionMap map = asset.FindActionMap("Gameplay", true);

            foreach (string actionName in new[] { "Move", "Drill", "RocketJump", "Pause", "Restart" })
            {
                InputAction action = map.FindAction(actionName);
                Assert.That(action, Is.Not.Null, "Action manquante : " + actionName);
                bool hasKeyboard = false, hasGamepad = false;
                foreach (InputBinding b in action.bindings)
                {
                    if (b.isComposite) continue;
                    if (b.path != null && b.path.Contains("<Keyboard>")) hasKeyboard = true;
                    if (b.path != null && b.path.Contains("<Gamepad>")) hasGamepad = true;
                }
                Assert.That(hasKeyboard, Is.True, actionName + " n'a pas de touche clavier.");
                Assert.That(hasGamepad, Is.False, actionName + " ne doit plus avoir de binding manette.");
            }
        }
    }
}
