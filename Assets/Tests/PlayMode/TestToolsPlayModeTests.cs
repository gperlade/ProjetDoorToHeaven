using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Campaign.Testing;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.UI.Testing;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests.PlayMode
{
    /// <summary>Fenêtre ESSAIS de la base (étape 117) : à retirer avec les dossiers Testing.</summary>
    public sealed class TestToolsPlayModeTests : MissionPlayModeTestBase
    {
        private static void Click(string buttonName) => GameObject.Find(buttonName).GetComponent<Button>().onClick.Invoke();

        [UnityTest]
        public IEnumerator EveryButton_WorksInTheBase()
        {
            CampaignSession.End();
            yield return LoadBase();
            var hud = Object.FindAnyObjectByType<TestToolsHud>();
            CampaignState state = CampaignSession.Current;
            var tools = new[] { CampaignTestTools.Resources, CampaignTestTools.Soldiers, CampaignTestTools.Events };
            for (int column = 1; column <= tools.Length; column++)
            {
                for (int row = 1; row <= tools[column - 1].Length; row++)
                {
                    if (!hud.IsOpen)
                    {
                        hud.OpenButton.onClick.Invoke();
                    }
                    Assert.IsTrue(hud.IsOpen, tools[column - 1][row - 1].Label);
                    Click($"TestTool_{column}_{row}");
                    Assert.IsNotEmpty(hud.Message);
                    yield return null;
                    string label = tools[column - 1][row - 1].Label;
                    if (label == "Attaque de la base" || label == "Réplicateurs dans la base")
                    {
                        ContinueNews();
                        Assert.IsTrue(CampaignBaseAttack.IsUnderAttack(state));
                        Assert.AreEqual(label != "Attaque de la base", CampaignBaseAttack.IsSwarm(state));
                        Assert.IsTrue(Object.FindAnyObjectByType<SquadPreparationHud>().IsOpen);
                        hud.Open();
                        Assert.IsFalse(hud.IsOpen, "base attaquée : plus d'essais");
                        Object.FindAnyObjectByType<SquadPreparationHud>().Close();
                        state.baseAttack.underAttack = false; // pour essayer le bouton suivant
                        yield return null;
                        continue;
                    }
                    while (state.storyNews.Count > 0 || state.pendingReports.Count > 0)
                    {
                        Assert.IsFalse(hud.IsOpen, "la nouvelle passe devant");
                        ContinueNews();
                    }
                    yield return null;
                }
            }
            Assert.IsTrue(CampaignAlphaSite.IsBaseLost(state), "le dernier bouton fait tomber la base");
            Assert.IsTrue(Object.FindAnyObjectByType<SquadPreparationHud>().IsOpen);
            hud.Open();
            Assert.IsFalse(hud.IsOpen, "base perdue : plus d'essais");
        }

        [UnityTest]
        public IEnumerator PauseMenu_WinsOrLosesTheMission()
        {
            foreach (bool wins in new[] { true, false })
            {
                yield return StartMission(MissionType.Recovery, 5, 3);
                var pause = Object.FindAnyObjectByType<PauseMenuHud>();
                pause.Open();
                Click("TestLastEnemyButton");
                Assert.IsFalse(pause.IsOpen);
                Assert.AreEqual(1, mission.GetStatus().EnemiesAlive);
                Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome);
                Unit soldier = SquadUnits()[0];
                soldier.GetComponent<Health>().TakeDamage(1);
                pause.Open();
                Click("TestRefillButton");
                Assert.AreEqual(soldier.GetComponent<Health>().Max, soldier.GetComponent<Health>().Current);
                pause.Open();
                int drops = builder.Loot.Drops.Count;
                Click("TestLootButton");
                Assert.AreEqual(Mathf.Min(drops + 1, DoorToHeaven.Objectives.LootRules.MaxDrops), builder.Loot.Drops.Count);
                pause.Open();
                Click(wins ? "TestWinButton" : "TestLoseButton");
                Assert.AreEqual(wins ? MissionOutcome.Victory : MissionOutcome.Defeat, mission.Outcome);
            }
        }

        [UnityTest]
        public IEnumerator ChosenMission_IsPlayed()
        {
            CampaignSession.End();
            yield return LoadBase();
            var hud = Object.FindAnyObjectByType<TestToolsHud>();
            CampaignState state = CampaignSession.Current;
            CampaignSettings settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            hud.OpenButton.onClick.Invoke();
            Assert.IsTrue(Object.FindAnyObjectByType<BaseClock>().IsPaused);
            Text type = GameObject.Find("TestChoice_1").GetComponentInChildren<Text>();
            for (int i = 0; i < 20 && !type.text.Contains(MissionTypeRules.GetName(MissionType.Evacuation)); i++)
            {
                Click("TestChoice_1");
            }
            StringAssert.Contains(MissionTypeRules.GetName(MissionType.Evacuation), type.text);
            Click("TestChoice_11"); // infiltré
            StringAssert.Contains("infiltré", hud.Message);
            Assert.AreEqual("MISSION D'ESSAI PRÊTE", hud.OpenButton.GetComponentInChildren<Text>().text);
            Click("TestToolsGateButton");
            Assert.IsFalse(hud.IsOpen);
            Assert.IsTrue(Object.FindAnyObjectByType<GateScreenHud>().IsOpen);
            Object.FindAnyObjectByType<GateScreenHud>().Close();

            var destinations = new List<IGateDestination>();
            settings.GetGateDestinations(state, destinations);
            IGateDestination ordinary = destinations.Find(destination => !MissionPlanner.UsesTestMap(destination)
                && TestMission.IsOrdinary(state, settings, destination, MissionPlanner.CreateCampaignPlan(state, settings, destination)));
            Object.FindAnyObjectByType<SquadPreparationHud>().Open(ordinary, 0);
            Click("LaunchMissionButton");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "CombatTest", "la mission ne s'est pas ouverte");
            yield return null;
            yield return null;
            Assert.AreEqual(MissionType.Evacuation, state.missionPlan.type);
            Assert.Greater(state.missionPlan.infiltrators, 0);
            Assert.IsNull(TestMission.Next);
            CampaignSession.End();
        }
    }
}
