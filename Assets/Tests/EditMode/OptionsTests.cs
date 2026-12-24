using System.Collections.Generic;
using System.IO;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Core;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Menu des options (étape 44) : préférences, fichier, réglages proposés, liste des touches, bord de l'écran.</summary>
    public sealed class OptionsTests
    {
        private string folder;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "DoorToHeavenOptionsTests_" + System.Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true); // dossier temporaire créé par ce test
            }
        }

        [Test]
        public void File_KeepsTheChoices_AndMissingValuesKeepTheirDefault()
        {
            string path = Path.Combine(folder, "options.json");
            var options = new GameOptions { combatStartSpeed = 4, pauseOnHealed = true, edgeScrolling = true, cameraZoomPercent = 150, masterVolume = 30 };
            Assert.IsTrue(GameOptionsStore.Write(options, path));
            GameOptions read = GameOptionsStore.Read(path);
            Assert.AreEqual(4, read.combatStartSpeed);
            Assert.IsTrue(read.pauseOnHealed);
            Assert.IsTrue(read.edgeScrolling);
            Assert.AreEqual(150, read.cameraZoomPercent);
            Assert.AreEqual(30, read.masterVolume);

            File.WriteAllText(path, "{ \"pauseOnHealed\": true }");
            read = GameOptionsStore.Read(path);
            Assert.IsTrue(read.pauseOnHealed);
            Assert.IsTrue(read.pauseOnAddressFound);
            Assert.AreEqual(100, read.cameraMovePercent);
        }

        [Test]
        public void MissingOrUnreadableFile_GivesTheDefaults()
        {
            string path = Path.Combine(folder, "options.json");
            Assert.AreEqual(1, GameOptionsStore.Read(path).combatStartSpeed);

            Directory.CreateDirectory(folder);
            File.WriteAllText(path, "pas du JSON");
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Préférences illisibles"));
            GameOptions read = GameOptionsStore.Read(path);
            Assert.AreEqual(1, read.combatStartSpeed);
            Assert.IsTrue(read.fullscreen);
        }

        [Test]
        public void Sanitize_BringsBackWrongValues()
        {
            var options = new GameOptions
            {
                combatStartSpeed = 9, cameraMovePercent = 5000, cameraDragPercent = -3, cameraZoomPercent = 104, masterVolume = 250,
                frameLimit = 77, resolutionWidth = 12, resolutionHeight = 4000
            };
            options.Sanitize();
            Assert.AreEqual(4, options.combatStartSpeed);
            Assert.AreEqual(GameOptions.MaxCameraPercent, options.cameraMovePercent);
            Assert.AreEqual(GameOptions.MinCameraPercent, options.cameraDragPercent);
            Assert.AreEqual(100, options.cameraZoomPercent);
            Assert.AreEqual(100, options.masterVolume);
            Assert.AreEqual(0, options.frameLimit);
            Assert.AreEqual(0, options.resolutionWidth);
            Assert.AreEqual(0, options.resolutionHeight);
        }

        [Test]
        public void EveryEntry_ChangesItsValue_AndStaysValid()
        {
            var resolutions = new List<Vector2Int> { new Vector2Int(1280, 720), new Vector2Int(1920, 1080) };
            foreach (OptionEntry entry in OptionCatalog.Create(resolutions))
            {
                Assert.AreNotEqual(OptionTab.Controls, entry.Tab);
                Assert.IsNotEmpty(entry.Label);
                Assert.IsNotEmpty(entry.Help);
                var options = new GameOptions();
                string before = entry.Format(options);
                entry.Step(options, -1);
                Assert.AreNotEqual(before, entry.Format(options), entry.Label);
                for (int i = 0; i < 40; i++)
                {
                    entry.Step(options, 1);
                }
                string after = JsonUtility.ToJson(options);
                options.Sanitize();
                Assert.AreEqual(after, JsonUtility.ToJson(options), entry.Label);
            }
        }

        [Test]
        public void Resolution_GoesThroughTheScreenSizes_AndBackToTheNativeOne()
        {
            var resolutions = OptionCatalog.GetScreenResolutions(new[]
            {
                new Resolution { width = 1920, height = 1080 }, new Resolution { width = 640, height = 480 },
                new Resolution { width = 1280, height = 720 }, new Resolution { width = 1920, height = 1080 }
            });
            CollectionAssert.AreEqual(new[] { new Vector2Int(1280, 720), new Vector2Int(1920, 1080) }, resolutions);

            OptionEntry entry = OptionCatalog.Create(resolutions).Find(candidate => candidate.Label == "Résolution");
            Assert.IsTrue(entry.ChangesWindow);
            var options = new GameOptions();
            Assert.AreEqual("Celle de l'écran", entry.Format(options));
            entry.Step(options, 1);
            Assert.AreEqual("1280 × 720", entry.Format(options));
            entry.Step(options, 1);
            Assert.AreEqual("1920 × 1080", entry.Format(options));
            entry.Step(options, 1);
            Assert.AreEqual("Celle de l'écran", entry.Format(options));
        }

        [Test]
        public void Window_FitsInTheScreen()
        {
            var options = new GameOptions();
            Assert.AreEqual(new Vector2Int(2560, 1440), GameOptionsStore.GetWindowSize(options, 2560, 1440));
            options.fullscreen = false;
            Assert.AreEqual(new Vector2Int(2048, 1152), GameOptionsStore.GetWindowSize(options, 2560, 1440));
            options.resolutionWidth = 1280;
            options.resolutionHeight = 720;
            Assert.AreEqual(new Vector2Int(1280, 720), GameOptionsStore.GetWindowSize(options, 2560, 1440));
        }

        [Test]
        public void EdgeScrolling_OnlyAtTheBordersOfTheWindow()
        {
            Assert.AreEqual(Vector2.zero, CameraController.GetEdgeDirection(new Vector2(960f, 540f), 1920f, 1080f));
            Assert.AreEqual(Vector2.left, CameraController.GetEdgeDirection(new Vector2(2f, 540f), 1920f, 1080f));
            Assert.AreEqual(Vector2.up, CameraController.GetEdgeDirection(new Vector2(960f, 1079f), 1920f, 1080f));
            Assert.AreEqual(1f, CameraController.GetEdgeDirection(new Vector2(1919f, 1079f), 1920f, 1080f).magnitude, 0.001f);
            Assert.AreEqual(Vector2.zero, CameraController.GetEdgeDirection(new Vector2(-40f, 540f), 1920f, 1080f));
        }

        [Test]
        public void Controls_AllExistInTheProjectActions()
        {
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            Assert.IsNotNull(actions);
            for (int i = 0; i < ControlsCatalog.Count; i++)
            {
                string keys = ControlsCatalog.GetKeys(i, actions);
                Assert.IsNotEmpty(keys, ControlsCatalog.GetLabel(i));
                Assert.IsFalse(keys.Contains("?"), ControlsCatalog.GetLabel(i));
            }
            Assert.AreEqual("Clic gauche", ControlsCatalog.DescribeKey("<Mouse>/leftButton"));
            Assert.AreEqual("4", ControlsCatalog.DescribeKey("<Keyboard>/4"));
        }
    }
}
