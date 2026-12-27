using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Tableau d'honneur (étape 160) : une campagne finie à la base se retrouve dans le menu principal, avec son bilan complet.</summary>
    public sealed class HallOfFamePlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator AFinishedCampaign_IsListedInTheMenu_WithItsFullReport()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            state.campaignId = 4;
            state.day = 61;
            state.campaignLost = true;
            state.lossReason = CampaignLossReason.Invasion;
            Object.FindAnyObjectByType<FundingReportHud>().Show();
            Assert.AreEqual("CAMPAGNE PERDUE", GameObject.Find("FundingReportTitle").GetComponent<Text>().text);

            yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
            yield return null;
            Press("HallOfFameButton");
            var window = Object.FindAnyObjectByType<HallOfFameWindow>();
            Assert.IsTrue(window.IsOpen);
            string row = GameObject.Find("HallRow0").GetComponentInChildren<Text>().text;
            StringAssert.Contains("PERDUE", row);
            StringAssert.Contains("après 61 jours", row);
            StringAssert.Contains("la Terre envahie", row);
            Assert.IsNull(GameObject.Find("HallRow1"));
            Assert.IsNull(GameObject.Find("HallNext"), "une seule page");

            Press("HallRow0");
            StringAssert.Contains("Durée : 61 jours", GameObject.Find("CampaignEpilogueText_1").GetComponent<Text>().text);
            var defects = new List<string>();
            yield return null;
            Canvas.ForceUpdateCanvases();
            TextFitChecker.Collect("BILAN", defects);
            Press("CampaignEpilogueCloseButton");
            Canvas.ForceUpdateCanvases();
            TextFitChecker.Collect("TABLEAU D'HONNEUR", defects);
            Assert.IsEmpty(defects, string.Join("\n", defects));
            Press("HallBackButton");
            Assert.IsFalse(window.IsOpen);
        }

        private static void Press(string button)
        {
            GameObject found = GameObject.Find(button);
            Assert.IsNotNull(found, "bouton absent : " + button);
            found.GetComponent<Button>().onClick.Invoke();
        }
    }
}
