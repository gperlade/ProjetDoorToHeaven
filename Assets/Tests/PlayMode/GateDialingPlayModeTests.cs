using System.Collections;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Départ en mission par la porte (étape 53) : l'adresse est composée à l'écran, puis la mission s'ouvre.</summary>
    public sealed class GateDialingPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Launch_DialsTheGate_ThenOpensTheMission()
        {
            CampaignSession.End();
            yield return LoadBase();
            GateDialingHud dialing = OpenPreparationAndLaunch();
            Assert.IsTrue(dialing.IsPlaying);
            Assert.IsNotNull(CampaignSession.Current.missionPlan);
            Assert.IsNull(GameObject.Find("PreparationPanel"));
            StringAssert.Contains("G3X-219", GameObject.Find("GateDialingTitle").GetComponent<Text>().text);
            yield return null;
            Assert.IsFalse(Object.FindAnyObjectByType<PauseMenuHud>(FindObjectsInactive.Include).enabled);
            Assert.AreEqual("Base", SceneManager.GetActiveScene().name);

            dialing.Skip();
            yield return WaitForMission();
        }

        [UnityTest]
        public IEnumerator Launch_WithTheAnimationTurnedOff_OpensTheMissionAtOnce()
        {
            CampaignSession.End();
            yield return LoadBase();
            GameOptionsStore.UseForTests(new GameOptions { gateAnimation = false, showTips = false });
            GateDialingHud dialing = OpenPreparationAndLaunch();
            Assert.IsFalse(dialing.IsPlaying);
            yield return WaitForMission();
        }

        private static GateDialingHud OpenPreparationAndLaunch()
        {
            CampaignState state = CampaignSession.Current;
            CampaignArmory.EnsureSquad(state, 4);
            Assert.IsTrue(CampaignArmory.AssignToSlot(state, 0, state.soldiers[0].id));
            var gate = Object.FindAnyObjectByType<GateScreenHud>();
            gate.Open("G3X-219");
            GameObject.Find("GateConfirmButton").GetComponent<Button>().onClick.Invoke();
            Button launch = GameObject.Find("LaunchMissionButton").GetComponent<Button>();
            Assert.IsTrue(launch.interactable);
            launch.onClick.Invoke();
            return Object.FindAnyObjectByType<GateDialingHud>();
        }

        private static IEnumerator WaitForMission()
        {
            float limit = Time.realtimeSinceStartup + 20f;
            while (Object.FindAnyObjectByType<MissionMapBuilder>() == null && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }
            Assert.IsNotNull(Object.FindAnyObjectByType<MissionMapBuilder>(), "La mission ne s'est pas ouverte.");
        }
    }
}
