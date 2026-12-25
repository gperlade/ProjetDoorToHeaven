using System.Collections;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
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

            // Vitesse des missions : ► passe de ×1 à ×2, l'onglet JEU montre 4 réglages.
            int visible = 0;
            foreach (OptionRow row in options.Rows)
            {
                visible += row.gameObject.activeSelf ? 1 : 0;
            }
            Assert.AreEqual(6, visible);
            options.Rows[0].transform.Find("NextButton").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(2, GameOptionsStore.Current.combatStartSpeed);
            Assert.AreEqual("×2", options.Rows[0].transform.Find("Value").GetComponent<Text>().text);

            Click("Tab_Controls");
            Assert.AreEqual(OptionTab.Controls, options.CurrentTab);
            StringAssert.Contains("Entrée", GameObject.Find("Keys_2").GetComponent<Text>().text);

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
