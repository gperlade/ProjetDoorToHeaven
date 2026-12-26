using System.Collections;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Décisions à la base (étape 65), en mode Play : la vraie fenêtre, ses deux boutons, et tous les textes du projet.</summary>
    public sealed class DecisionPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheWindow_WaitsForAChoice_ThenTellsWhatHappened()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            CampaignSettings settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];

            // Tous les textes tiennent dans la fenêtre.
            foreach (CampaignDecisionData decision in settings.Decisions)
            {
                state.storyNews.Clear();
                state.storyNews.Add(new StoryNews { type = StoryNewsType.Decision, detail = decision.name });
                yield return LoadBase(false);
                Canvas.ForceUpdateCanvases();
                Text body = GameObject.Find("FundingReportBody").GetComponent<Text>();
                Assert.LessOrEqual(body.preferredHeight, body.rectTransform.rect.height, decision.name);
                Text label = GameObject.Find("DecisionButton_1").GetComponentInChildren<Text>();
                Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width, decision.name);
            }

            state.storyNews.Clear();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.Decision, detail = "Decision_Refugees" });
            yield return LoadBase(false);
            Assert.IsNull(GameObject.Find("FundingReportContinueButton"), "il faut choisir");
            long budget = state.budget;
            int recruits = state.incomingRecruits.Count;
            GameObject.Find("DecisionButton_1").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(budget - 50000, state.budget);
            Assert.AreEqual(recruits + 1, state.incomingRecruits.Count);
            Assert.IsNull(GameObject.Find("DecisionButton_1"));
            StringAssert.Contains("rejoint la base", GameObject.Find("FundingReportBody").GetComponent<Text>().text);
            StringAssert.Contains(CampaignRules.FormatBudget(state.budget), GameObject.Find("BudgetLabel").GetComponent<Text>().text);
            ContinueNews();
            Assert.IsFalse(Object.FindAnyObjectByType<FundingReportHud>().IsOpen);

            // Sans argent, le choix payant est grisé ; l'autre reste possible.
            state.budget = 100;
            state.storyNews.Add(new StoryNews { type = StoryNewsType.Decision, detail = "Decision_Refugees" });
            yield return LoadBase(false);
            Assert.IsFalse(GameObject.Find("DecisionButton_1").GetComponent<Button>().interactable);
            Assert.IsTrue(GameObject.Find("DecisionButton_2").GetComponent<Button>().interactable);
            CampaignSession.End();
        }
    }
}
