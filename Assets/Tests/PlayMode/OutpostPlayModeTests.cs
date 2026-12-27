using System.Collections;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>L'avant-poste des Anciens (étape 147), en mode Play : les nouvelles, le choix, l'adresse à la porte, puis la mission.</summary>
    public sealed class OutpostPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheNewsFit_TheGateOffersTheOutpost_AndTheChoiceIsMade()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            CampaignSettings settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            OutpostRules rules = settings.StoryRules.Outpost;

            yield return ShowNews(state, new StoryNews { type = StoryNewsType.DronesFired, detail = "G4K-731" });
            yield return ShowNews(state, new StoryNews { type = StoryNewsType.OutpostFound, detail = "G4K-731" });
            state.storyNews.Clear();
            CampaignOutpost.Find(state, rules, settings.DiscoveryRules);
            yield return LoadBase();
            Object.FindAnyObjectByType<GateScreenHud>().Open();
            yield return null;
            Assert.IsTrue(Object.FindObjectsByType<Text>(FindObjectsInactive.Exclude).Any(text => text.text.Contains("AVANT-POSTE DES ANCIENS")), "l'adresse est marquée");

            state.storyNews.Clear();
            CampaignOutpost.Recover(state, rules);
            yield return LoadBase(false);
            CheckTexts("OutpostTaken");
            Assert.IsNull(GameObject.Find("FundingReportContinueButton"), "il faut choisir");
            GameObject.Find("DecisionButton_2").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(CampaignOutpost.HasChair(state));
            Assert.IsFalse(Object.FindAnyObjectByType<FundingReportHud>().IsOpen);
            CampaignSession.End();
        }

        private static IEnumerator ShowNews(CampaignState state, StoryNews news)
        {
            state.storyNews.Clear();
            state.storyNews.Add(news);
            yield return LoadBase(false);
            CheckTexts(news.type.ToString());
        }

        private static void CheckTexts(string label)
        {
            Canvas.ForceUpdateCanvases();
            Text body = GameObject.Find("FundingReportBody").GetComponent<Text>();
            Assert.LessOrEqual(body.preferredHeight, body.rectTransform.rect.height, label);
            foreach (string name in new[] { "DecisionButton_1", "DecisionButton_2" })
            {
                Text button = GameObject.Find(name) != null ? GameObject.Find(name).GetComponentInChildren<Text>() : null;
                Assert.IsTrue(button == null || button.preferredWidth <= button.rectTransform.rect.width, name);
            }
        }

        [UnityTest]
        public IEnumerator TheOutpost_LiesInSnowyRuins_BehindAGoauld()
        {
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1 };
            var rules = new StoryRules(new StoryChapterData[0], 6, 12, 10, 1) { Outpost = new OutpostRules() };
            CampaignOutpost.Find(state, rules.Outpost, new DiscoveryRules(240, null), new System.Random(3));
            yield return StartMission(MissionType.Recovery, 5170, 3, plan =>
            {
                plan.environmentId = EnvironmentResolver.Resolve(state.outpost.address.description).EnvironmentId;
                CampaignOutpost.PreparePlan(state, state.outpost.address, rules, plan);
            });
            Assert.AreEqual(SiteKind.RuinedTemple, builder.Layout.Site);
            Assert.AreEqual(1, Enemies().Count(unit => UnitEnemyType.GetData(unit).Key == "goauld"));
            CampaignSession.End();
        }
    }
}
