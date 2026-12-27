using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DoorToHeaven.Tests
{
    /// <summary>Aucun texte ne sort de sa fenêtre dans les menus et en mission (étape 165) ; même contrôle que TextFitPlayModeTests pour la base.</summary>
    public sealed class TextFitMenusPlayModeTests : MissionPlayModeTestBase
    {
        private readonly List<string> defects = new List<string>();

        private IEnumerator Check(string where)
        {
            yield return null; // la mise en page se fait en fin d'image
            Canvas.ForceUpdateCanvases();
            TextFitChecker.Collect(where, defects);
        }

        private static void Press(string button) => GameObject.Find(button).GetComponent<Button>().onClick.Invoke();

        private IEnumerator CheckOptions(string where)
        {
            foreach (OptionTab tab in Enum.GetValues(typeof(OptionTab)))
            {
                GameObject button = GameObject.Find("Tab_" + tab);
                if (button != null)
                {
                    button.GetComponent<Button>().onClick.Invoke();
                    yield return Check(where + " " + tab);
                }
            }
        }

        [UnityTest]
        public IEnumerator TheMainMenu_HoldsItsTexts()
        {
            defects.Clear();
            GameOptionsStore.UseForTests(new GameOptions { showTips = false });
            CampaignSession.End();
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            yield return Check("MENU PRINCIPAL");
            Press("OptionsButton");
            yield return CheckOptions("OPTIONS");
            Object.FindAnyObjectByType<OptionsPanel>().Close();

            Press("SimulationButton");
            var simulation = Object.FindAnyObjectByType<SimulationWindow>();
            Assert.IsTrue(simulation.IsOpen);
            yield return Check("SIMULATION");
            for (int i = 0; i < 6; i++)
            {
                Press("RandomButton");
                yield return Check("SIMULATION AU HASARD");
            }
            Press("DayButton");
            yield return Check("EXERCICE DU JOUR");
            simulation.Close();

            Press("NewGameButton");
            foreach (string difficulty in new[] { "Rookie", "Legend" })
            {
                Press("DifficultyButton_" + difficulty);
                yield return Check("NOUVELLE CAMPAGNE " + difficulty);
            }
            Press("AdvancedOptionsButton");
            yield return Check("OPTIONS AVANCÉES");
            Assert.IsEmpty(defects, string.Join("\n", defects));
        }

        [UnityTest]
        public IEnumerator TheMission_HoldsItsTexts()
        {
            defects.Clear();
            CampaignState state = BeginCampaign(MissionType.Capture, 4242);
            state.soldiers[0].name = "Maximilien Vandenberghe-Delacroix";
            state.soldiers[0].armorId = "Armor_Scout";
            yield return StartMission(MissionType.Capture, 4242, 6);
            yield return Check("MISSION");
            foreach (Unit soldier in SquadUnits())
            {
                selection.Select(soldier);
                yield return Check("SÉLECTION " + soldier.name);
            }
            var details = Object.FindAnyObjectByType<UnitDetailsHud>();
            details.Open();
            Assert.IsTrue(details.IsOpen);
            yield return Check("FICHE EN MISSION");
            details.Close();

            var log = Object.FindAnyObjectByType<CombatLogHud>();
            Press("CombatLogButton");
            Assert.IsTrue(log.IsOpen);
            yield return Check("JOURNAL DE COMBAT");
            Press("CombatLogButton");

            var pause = Object.FindAnyObjectByType<PauseMenuHud>();
            pause.Open();
            yield return Check("PAUSE");
            Press("OptionsButton");
            yield return CheckOptions("OPTIONS EN MISSION");
            pause.Close();
            Assert.IsEmpty(defects, string.Join("\n", defects));
        }
    }
}
