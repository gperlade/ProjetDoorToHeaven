using System.Collections;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using DoorToHeaven.Deployment;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Menus (étape 44) : les options s'ouvrent depuis le menu principal, la base et la mission, et leurs réglages s'appliquent.
    /// La base lancée directement est une partie d'essai : rien n'est sauvegardé.
    /// </summary>
    public sealed class MenuPlayModeTests
    {
        [SetUp]
        public void SetUp()
        {
            CampaignSession.End();
            GameOptionsStore.UseForTests(new GameOptions { showTips = false });
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            GameOptionsStore.UseForTests(new GameOptions { showTips = false }); // les touches de départ pour les tests suivants
            CampaignSession.End();
        }

        [UnityTest]
        public IEnumerator MainMenu_NewCampaign_ChoosesTheDifficulty()
        {
            yield return Load("MainMenu");
            Click("NewGameButton");
            Text help = GameObject.Find("DifficultyDescription").GetComponent<Text>();
            StringAssert.StartsWith("La difficulté normale.", help.text);
            Click("DifficultyButton_Legend");
            StringAssert.Contains("PV des ennemis +1", help.text);
            Click("DifficultyButton_Rookie");
            StringAssert.Contains("visée des ennemis −10", help.text);
            Color chosen = GameObject.Find("DifficultyButton_Rookie").GetComponent<Image>().color;
            Assert.AreNotEqual(chosen, GameObject.Find("DifficultyButton_Legend").GetComponent<Image>().color);
            // COMMENCER n'est pas essayé ici : il écrirait une vraie sauvegarde.
        }

        [UnityTest]
        public IEnumerator MainMenu_OpensTheOptions()
        {
            yield return Load("MainMenu");
            var options = Object.FindAnyObjectByType<OptionsPanel>();
            Assert.IsFalse(options.IsOpen);
            Click("OptionsButton");
            Assert.IsTrue(options.IsOpen);
            Assert.AreEqual(OptionTab.Game, options.CurrentTab);

            // Vitesse des missions : ► passe de ×1 à ×2, l'onglet JEU montre 10 réglages.
            int visible = 0;
            foreach (OptionRow row in options.Rows)
            {
                visible += row.gameObject.activeSelf ? 1 : 0;
            }
            Assert.AreEqual(10, visible);
            options.Rows[0].transform.Find("NextButton").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(2, GameOptionsStore.Current.combatStartSpeed);
            Assert.AreEqual("×2", options.Rows[0].transform.Find("Value").GetComponent<Text>().text);

            Click("Tab_Controls");
            Assert.AreEqual(OptionTab.Controls, options.CurrentTab);
            var page = Object.FindAnyObjectByType<ControlsPage>();
            Assert.AreEqual(KeyBindings.Commands.Count, page.Rows.Count);

            // Recharger passe sur la touche de la grenade : les deux commandes échangent leurs touches.
            Click("Control_Tactical_Reload/KeyButton");
            Assert.IsTrue(page.IsListening);
            page.Assign("<Keyboard>/escape"); // réservée : l'attente continue
            Assert.IsTrue(page.IsListening);
            page.Assign("<Keyboard>/5");
            Assert.IsFalse(page.IsListening);
            Assert.AreEqual("5", KeyOf("Tactical_Reload"));
            Assert.AreEqual("4", KeyOf("Tactical_Grenade"));
            Assert.AreEqual("<Keyboard>/5", InputSystem.actions.FindAction("Tactical/Reload").bindings[0].effectivePath);

            // Ici, VALEURS DE DÉPART ne remet que les touches.
            Click("ResetButton");
            Assert.AreEqual("4", KeyOf("Tactical_Reload"));
            Assert.AreEqual(0, GameOptionsStore.Current.keys.Count);
            Assert.AreEqual(2, GameOptionsStore.Current.combatStartSpeed);

            Click("Tab_Game");
            Click("ResetButton");
            Assert.AreEqual(1, GameOptionsStore.Current.combatStartSpeed);
            options.Close();
            Assert.IsFalse(options.IsOpen);
        }

        [UnityTest]
        public IEnumerator Base_OpensTheOptions_FromThePauseMenu()
        {
            yield return Load("Base");
            var pause = Object.FindAnyObjectByType<PauseMenuHud>();
            var options = Object.FindAnyObjectByType<OptionsPanel>();
            pause.Open();
            Click("OptionsButton");
            Assert.IsTrue(options.IsOpen);
            Assert.IsTrue(pause.IsOpen);
            pause.Close();
            Assert.IsFalse(options.IsOpen);
        }

        [UnityTest]
        public IEnumerator Mission_StartsAtTheChosenSpeed_AndThePauseMenuGivesItBack()
        {
            GameOptionsStore.UseForTests(new GameOptions { combatStartSpeed = 2, showTips = false });
            yield return Load("CombatTest");
            Assert.AreEqual(2f, Object.FindAnyObjectByType<GameSpeedController>().CurrentSpeed);
            Assert.AreEqual(2f, Time.timeScale);
            var pause = Object.FindAnyObjectByType<PauseMenuHud>();
            pause.Open();
            Assert.AreEqual(0f, Time.timeScale);
            Click("OptionsButton");
            Assert.IsTrue(Object.FindAnyObjectByType<OptionsPanel>().IsOpen);
            pause.Close();
            Assert.AreEqual(2f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator Mission_ShowsAndUsesTheKeysOfThePlayer()
        {
            GameOptionsStore.UseForTests(new GameOptions
            {
                showTips = false,
                keys = { new KeyOverride { command = "Tactical/HunkerDown", path = "<Keyboard>/g" }, new KeyOverride { command = "Tactical/Skill", path = "<Keyboard>/f2" } }
            });
            yield return Load("CombatTest");
            Assert.IsTrue(Object.FindAnyObjectByType<DeploymentController>().StartMission()); // les boutons d'action sont cachés pendant le placement
            yield return null;
            string g = ControlsCatalog.DescribeKey("<Keyboard>/g");
            StringAssert.Contains($"({g})", TextOf("HunkerButton"));
            StringAssert.Contains("(F2)", TextOf("SkillButton"));

            // Changer en pleine mission (menu pause) réécrit les boutons.
            KeyBindings.Rebind(KeyBindings.Find("Tactical/HunkerDown"), "<Keyboard>/2", GameOptionsStore.Current, InputSystem.actions, out _);
            KeyBindings.Rebind(KeyBindings.Find("Tactical/Skill"), "<Keyboard>/f3", GameOptionsStore.Current, InputSystem.actions, out _);
            yield return null;
            StringAssert.Contains("(2)", TextOf("HunkerButton"));
            StringAssert.Contains($"({g})", TextOf("OverwatchButton"));
            StringAssert.Contains("(F3)", TextOf("SkillButton"));

            // Sans fenêtre active (tests lancés sans écran), Unity ignore le clavier : les appuis simulés sont acceptés pour ce test seulement.
            InputSettings.BackgroundBehavior background = InputSystem.settings.backgroundBehavior;
            InputSettings.EditorInputBehaviorInPlayMode editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

            // La touche choisie déclenche vraiment l'action, et l'ancienne ne fait plus rien.
            InputAction hunker = InputSystem.actions.FindAction("Tactical/HunkerDown");
            Keyboard keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            bool pressed = false;
            hunker.performed += _ => pressed = true;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit3));
            yield return null;
            yield return null;
            Assert.IsFalse(pressed, "ancienne touche");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit2));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorBehavior;
            Assert.IsTrue(pressed, "nouvelle touche");
        }

        private static string KeyOf(string command)
        {
            return GameObject.Find("Control_" + command + "/KeyButton").GetComponentInChildren<Text>().text;
        }

        private static string TextOf(string button)
        {
            return GameObject.Find(button).GetComponentInChildren<Text>().text;
        }

        private static IEnumerator Load(string scene)
        {
            AsyncOperation loading = SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            while (!loading.isDone)
            {
                yield return null;
            }
            yield return null;
            yield return null;
        }

        /// <summary>Clique sur un bouton visible, retrouvé par son nom.</summary>
        private static void Click(string name)
        {
            GameObject target = GameObject.Find(name);
            Assert.IsNotNull(target, name);
            var button = target.GetComponent<Button>();
            Assert.IsTrue(button.interactable, name);
            button.onClick.Invoke();
        }
    }
}
