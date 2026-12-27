using System.Collections;
using System.Collections.Generic;
using System.IO;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Deployment;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Simulation (étape 155) : du menu principal à la mission, recommencer, puis retour au menu avec le résultat.</summary>
    public sealed class SimulationPlayModeTests : MissionPlayModeTestBase
    {
        [TearDown]
        public void ForgetSimulation()
        {
            TrainingSimulation.Last = new SimulationSetup();
            TrainingSimulation.LastResult = string.Empty;
        }

        [UnityTest]
        public IEnumerator Simulation_FromTheMenu_ThenAgain_ThenBackWithItsResult()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
            yield return null;
            Click("SimulationButton");
            var window = Object.FindAnyObjectByType<SimulationWindow>();
            Assert.IsNotNull(window);
            Assert.AreEqual("Au hasard", Value(0));
            Click("Row0_Next");
            Assert.AreEqual("Élimination", Value(0));
            Click("Row1_Next");
            Assert.AreEqual("Forêt", Value(1));
            Click("Row8_Next");
            Assert.AreEqual("M.A.L.P. armé", Value(8));
            int seed = window.Seed;
            Click("StartButton");
            yield return OpenMission();

            Assert.IsTrue(CampaignSession.IsSimulation);
            Assert.AreEqual(MissionType.Elimination, mission.Type);
            Assert.AreEqual(seed, builder.Seed);
            List<Unit> squad = SquadUnits();
            Assert.AreEqual(4, squad.Count, "trois soldats et le M.A.L.P.");
            Assert.AreEqual(1, squad.FindAll(unit => unit.IsVehicle).Count);
            RemoveEnemies(1);
            Down(Enemies()[0]);
            yield return WaitUntil(() => mission.Outcome == MissionOutcome.Victory && GameObject.Find("ReturnToBaseButton") != null, "pas de victoire");
            StringAssert.Contains("aucune perte", GameObject.Find("MissionResultPanel/SubtitleLabel").GetComponent<Text>().text);
            Assert.IsNotNull(GameObject.Find("ReturnToBaseButton"));

            // La même mission, encore.
            Click("RestartButton");
            yield return OpenMission();
            Assert.AreEqual(seed, builder.Seed);
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome);
            Assert.AreEqual(4, SquadUnits().Count);
            foreach (Unit unit in SquadUnits())
            {
                Down(unit);
            }
            yield return WaitUntil(() => mission.Outcome == MissionOutcome.Defeat && GameObject.Find("ReturnToBaseButton") != null, "pas de défaite");
            Click("ReturnToBaseButton");
            yield return null;
            yield return null;
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name);
            Assert.IsFalse(CampaignSession.HasCampaign);
            window = Object.FindAnyObjectByType<SimulationWindow>();
            Assert.IsNotNull(window, "la fenêtre s'ouvre sur le résultat");
            StringAssert.Contains("Échec", GameObject.Find("SimulationWindow/Result").GetComponent<Text>().text);
            Assert.AreEqual("Élimination", Value(0), "les derniers choix sont gardés");
            Assert.IsFalse(Directory.Exists(CampaignSaveSystem.DefaultFolderForTests) && Directory.GetFiles(CampaignSaveSystem.DefaultFolderForTests).Length > 0, "rien sur le disque");
        }

        private static string Value(int row) => GameObject.Find($"SimulationWindow/Row{row}_Value").GetComponent<Text>().text;

        private static void Click(string buttonName)
        {
            GameObject found = GameObject.Find(buttonName);
            Assert.IsNotNull(found, buttonName);
            found.GetComponent<Button>().onClick.Invoke();
        }

        private IEnumerator OpenMission()
        {
            yield return null;
            yield return null;
            yield return null;
            Assert.AreEqual(MissionScene, SceneManager.GetActiveScene().name);
            builder = Object.FindAnyObjectByType<MissionMapBuilder>();
            mission = Object.FindAnyObjectByType<MissionController>();
            selection = Object.FindAnyObjectByType<UnitSelectionController>();
            turns = Object.FindAnyObjectByType<TurnManager>();
            grid = Object.FindAnyObjectByType<GridManager>().Grid;
            Assert.IsTrue(Object.FindAnyObjectByType<DeploymentController>().StartMission());
            yield return null;
        }
    }
}
