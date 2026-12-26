using System.Collections;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Opérations ennemies à la base (étape 67), en mode Play : la nouvelle, la porte, la liste des chantiers et les boutons.</summary>
    public sealed class OperationPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheBase_AnnouncesTheOperation_AndTheGateOffersToStopIt()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            CampaignSettings settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            StoryRules story = settings.StoryRules;
            state.trade = new TradeState { open = true, month = state.CurrentDate.Year * 12 + state.CurrentDate.Month };

            // Tous les textes tiennent dans la fenêtre des nouvelles, à la découverte et au début.
            foreach (EnemyOperation operation in story.Operations.Operations)
            {
                state.storyNews.Clear();
                CampaignOperations.Prepare(state, story.Operations, settings.DiscoveryRules, new Random(4), operation.id);
                yield return LoadBase(false);
                AssertBodyFits(operation.name);
                state.storyNews.Clear();
                CampaignOperations.Progress(state, story.Operations.PrepareDays * 24, story, settings.DiscoveryRules);
                yield return LoadBase(false);
                AssertBodyFits(operation.name);
                state.storyNews.Clear();
                Canvas.ForceUpdateCanvases();
                Text projects = GameObject.Find("ProjectsLabel").GetComponent<Text>();
                StringAssert.Contains(operation.name, projects.text);
                Assert.LessOrEqual(projects.preferredHeight, projects.rectTransform.rect.height, operation.name);
                Assert.AreEqual(!operation.blocksTrade, CampaignTrade.IsOpen(state));
            }

            // À la porte : l'adresse du relais en tête de liste.
            state.storyNews.Clear();
            CampaignOperations.Prepare(state, story.Operations, settings.DiscoveryRules, new Random(4), "alloy");
            yield return LoadBase();
            Object.FindAnyObjectByType<GateScreenHud>().Open();
            yield return null;
            bool listed = false;
            bool explained = false;
            foreach (Text label in Object.FindObjectsByType<Text>())
            {
                listed |= label.text.Contains(state.operation.address.designation) && label.text.Contains("OPÉRATION ENNEMIE");
                explained |= label.text.Contains("« Alliage de guerre »") && label.text.Contains("SABOTAGE");
            }
            Assert.IsTrue(listed, "adresse signalée dans la liste");
            Assert.IsTrue(explained, "opération expliquée sur la fiche");
            CampaignSession.End();
        }

        private static void AssertBodyFits(string operation)
        {
            Canvas.ForceUpdateCanvases();
            Text body = GameObject.Find("FundingReportBody").GetComponent<Text>();
            StringAssert.Contains(operation, body.text);
            Assert.LessOrEqual(body.preferredHeight, body.rectTransform.rect.height, operation);
        }
    }
}
