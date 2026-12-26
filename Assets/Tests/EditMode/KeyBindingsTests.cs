using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using DoorToHeaven.Core;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Tests
{
    /// <summary>Touches choisies par le joueur (étape 62) : changement, échange, touches réservées, pavé numérique, préférences, textes.</summary>
    public sealed class KeyBindingsTests
    {
        private InputActionAsset actions;
        private GameOptions options;

        [SetUp]
        public void SetUp()
        {
            // Une copie : le fichier du projet n'est jamais touché par les tests.
            var project = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            actions = InputActionAsset.FromJson(project.ToJson());
            options = new GameOptions();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(actions);
        }

        [Test]
        public void EveryCommand_ExistsInTheProject_AndNoKeyIsUsedTwice()
        {
            var ids = new HashSet<string>();
            var paths = new HashSet<string>();
            foreach (KeyCommand command in KeyBindings.Commands)
            {
                Assert.IsTrue(ids.Add(command.Id), command.Id);
                string keys = ControlsCatalog.GetKeys(command, actions);
                Assert.IsNotEmpty(keys, command.Label);
                Assert.IsFalse(keys.Contains("?"), command.Label);
                if (command.CanChange)
                {
                    string path = KeyBindings.GetPath(command, options, actions);
                    Assert.IsTrue(paths.Add(path), command.Label + " : " + path);
                    Assert.IsFalse(KeyBindings.IsReserved(path), command.Label);
                }
            }
            // Toutes les touches du clavier utilisées par le jeu sont dans la liste : aucune ne peut être prise en cachette.
            foreach (string map in new[] { "Camera", "Tactical" })
            {
                foreach (InputBinding binding in actions.FindActionMap(map).bindings)
                {
                    if (binding.path.StartsWith("<Keyboard>") && !KeyBindings.IsNumpadBinding(binding))
                    {
                        Assert.IsTrue(paths.Contains(binding.path) || KeyBindings.IsReserved(binding.path), binding.action + " : " + binding.path);
                    }
                }
            }
        }

        [Test]
        public void ANewKey_ReplacesTheOldOne_AndTheNumpadStopsAnswering()
        {
            KeyCommand reload = KeyBindings.Find("Tactical/Reload");
            Assert.AreEqual(RebindResult.Changed, KeyBindings.Rebind(reload, "<Keyboard>/g", options, actions, out KeyCommand swapped));
            Assert.IsNull(swapped);
            CollectionAssert.AreEqual(new[] { "<Keyboard>/g", "" }, Paths("Tactical/Reload"));
            Assert.AreEqual(1, options.keys.Count);
            Assert.AreEqual(RebindResult.SameKey, KeyBindings.Rebind(reload, "<Keyboard>/g", options, actions, out _));

            // Revenir à la touche de départ ne laisse aucune trace dans les préférences.
            KeyBindings.Rebind(reload, "<Keyboard>/4", options, actions, out _);
            Assert.AreEqual(0, options.keys.Count);
            CollectionAssert.AreEqual(new[] { "<Keyboard>/4", "<Keyboard>/numpad4" }, Paths("Tactical/Reload"));
        }

        [Test]
        public void ATakenKey_SwapsTheTwoCommands_WithTheirNumpadKeys()
        {
            KeyCommand reload = KeyBindings.Find("Tactical/Reload");
            Assert.AreEqual(RebindResult.Swapped, KeyBindings.Rebind(reload, "<Keyboard>/5", options, actions, out KeyCommand swapped));
            Assert.AreEqual("Tactical/Grenade", swapped.Id);
            CollectionAssert.AreEqual(new[] { "<Keyboard>/5", "<Keyboard>/numpad5" }, Paths("Tactical/Reload"));
            CollectionAssert.AreEqual(new[] { "<Keyboard>/4", "<Keyboard>/numpad4" }, Paths("Tactical/Grenade"));

            // Une flèche de la caméra : seul ce sens change.
            KeyBindings.Rebind(KeyBindings.Find("Camera/Move.up"), "<Keyboard>/upArrow", options, actions, out _);
            Assert.AreEqual("<Keyboard>/upArrow", KeyBindings.GetPath(KeyBindings.Find("Camera/Move.up"), options, actions));
            Assert.AreEqual("<Keyboard>/s", KeyBindings.GetPath(KeyBindings.Find("Camera/Move.down"), options, actions));
            StringAssert.StartsWith("Flèche haut ", ControlsCatalog.GetKeys("Camera/Move", actions));
        }

        [Test]
        public void Confirm_AlwaysFollowsTheEndOfTurn()
        {
            KeyBindings.Rebind(KeyBindings.Find("Tactical/EndTurn"), "<Keyboard>/space", options, actions, out _);
            CollectionAssert.AreEqual(new[] { "<Keyboard>/space", "" }, Paths("Tactical/EndTurn"));
            CollectionAssert.AreEqual(new[] { "<Keyboard>/space", "" }, Paths("Tactical/Confirm"));
            Assert.AreEqual("tirer : Espace", ControlsCatalog.Format("tirer : {Tactical/Confirm}", actions, false));
        }

        [Test]
        public void ReservedKeys_AreRefused()
        {
            KeyCommand reload = KeyBindings.Find("Tactical/Reload");
            foreach (string path in new[] { "<Keyboard>/escape", "<Keyboard>/f5", "<Keyboard>/f9", "<Keyboard>/leftAlt", "<Keyboard>/numpad4",
                "<Keyboard>/numpadEnter", "<Mouse>/leftButton", "", null })
            {
                Assert.AreEqual(RebindResult.Reserved, KeyBindings.Rebind(reload, path, options, actions, out _), path);
            }
            Assert.AreEqual(RebindResult.Reserved, KeyBindings.Rebind(KeyBindings.Find("Tactical/Select"), "<Keyboard>/g", options, actions, out _));
            Assert.AreEqual(0, options.keys.Count);
            Assert.IsFalse(KeyBindings.IsReserved("<Keyboard>/numpadPlus"));
        }

        [Test]
        public void Keys_AreKeptInThePreferences_AndWrongOnesAreRemoved()
        {
            string folder = Path.Combine(Path.GetTempPath(), "DoorToHeavenKeys_" + System.Guid.NewGuid().ToString("N"));
            string path = Path.Combine(folder, "options.json");
            try
            {
                KeyBindings.Rebind(KeyBindings.Find("Tactical/Reload"), "<Keyboard>/g", options, actions, out _);
                options.keys.Add(new KeyOverride { command = "Tactical/Grenade", path = "<Keyboard>/g" }); // en double
                options.keys.Add(new KeyOverride { command = "Tactical/Disparue", path = "<Keyboard>/h" });
                options.keys.Add(new KeyOverride { command = "Tactical/Melee", path = "<Keyboard>/escape" });
                Assert.IsTrue(GameOptionsStore.Write(options, path));
                GameOptions read = GameOptionsStore.Read(path);
                Assert.AreEqual(1, read.keys.Count);
                KeyBindings.Apply(read, actions);
                Assert.AreEqual("<Keyboard>/g", Paths("Tactical/Reload")[0]);

                KeyBindings.Apply(new GameOptions(), actions);
                Assert.AreEqual("<Keyboard>/4", Paths("Tactical/Reload")[0]);
            }
            finally
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
        }

        [Test]
        public void NoTextOfTheGame_WritesAKeyByHand()
        {
            // « (touche 8) », « <size=16>(4)</size> » : ces textes ne suivraient pas les choix du joueur.
            var written = new Regex(@"\(touche \d\)|<size=\d+>\((\d|Entrée|F1|Tab)\)|ou Entrée :|F1 :");
            foreach (string folder in new[] { "Assets/Scripts", "Assets/Editor" })
            {
                foreach (string file in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories))
                {
                    foreach (string line in File.ReadAllLines(file))
                    {
                        Assert.IsFalse(!line.TrimStart().StartsWith("//") && !line.Contains("[Tooltip(") && written.IsMatch(line), file + " : " + line.Trim());
                    }
                }
            }
        }

        private List<string> Paths(string action)
        {
            var paths = new List<string>();
            foreach (InputBinding binding in actions.FindAction(action).bindings)
            {
                paths.Add(binding.effectivePath);
            }
            return paths;
        }
    }
}
