using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Expéditions (étape 59) dans la vraie base : choix de l'équipe, départ, absence, puis compte rendu au retour.</summary>
    public sealed class ExpeditionPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Base_SendsATeam_WhichComesBackWithAReport()
        {
            CampaignSession.End();
            yield return LoadBase();
            Assert.IsFalse(GameObject.Find("ExpeditionButton").GetComponent<Button>().interactable);
            CampaignState state = CampaignSession.Current;
            var settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            state.day = 8;
            CampaignExpedition.Progress(state, 1, settings.StoryRules, new System.Random(3));
            yield return LoadBase();

            var window = Object.FindAnyObjectByType<ExpeditionHud>();
            GameObject.Find("ExpeditionButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(window.IsOpen);
            Assert.IsTrue(Object.FindAnyObjectByType<BaseClock>().IsPaused);
            var launch = GameObject.Find("ExpeditionStartButton").GetComponent<Button>();
            Assert.IsFalse(launch.interactable, "pas encore d'équipe");

            // Deux soldats qui sont dans l'équipe de mission : ils en sortent en partant.
            var squad = new List<int>();
            CampaignArmory.GetSquad(state, squad);
            window.ToggleSoldier(squad[0]);
            window.ToggleSoldier(squad[1]);
            Assert.IsTrue(launch.interactable);
            launch.onClick.Invoke();
            Assert.IsTrue(CampaignExpedition.IsActive(state));
            Assert.IsFalse(launch.interactable);
            Assert.AreEqual(SoldierStatus.Away, state.FindSoldier(squad[0]).status);
            CollectionAssert.DoesNotContain(state.squadSlots, squad[0]);
            StringAssert.Contains("Expédition sur " + state.expedition.active.world, GameObject.Find("ProjectsLabel").GetComponent<Text>().text);
            window.Close();

            // Le temps passe jusqu'au retour : une fenêtre raconte l'expédition.
            CampaignRules.AdvanceHours(state, state.expedition.hoursLeft, null, story: settings.StoryRules);
            Assert.IsTrue(state.FindSoldier(squad[0]).IsAlive);
            Assert.AreNotEqual(SoldierStatus.Away, state.FindSoldier(squad[0]).status);
            yield return LoadBase(false);
            Assert.AreEqual(StoryNewsType.ExpeditionBack, state.storyNews[0].type);
            var texts = new System.Text.StringBuilder();
            foreach (Text text in GameObject.Find("FundingReportPanel").GetComponentsInChildren<Text>())
            {
                texts.AppendLine(text.text);
            }
            StringAssert.Contains("RETOUR D'EXPÉDITION", texts.ToString());
            StringAssert.Contains(state.FindSoldier(squad[0]).name, texts.ToString());
            ContinueNews();
        }
    }
}
