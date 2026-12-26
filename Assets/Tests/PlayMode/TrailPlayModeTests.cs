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
    /// <summary>Pistes à la base (étape 74), en mode Play : chaque texte tient dans la fenêtre, et la porte montre l'étape en cours.</summary>
    public sealed class TrailPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator EveryTrail_FitsTheNewsWindow_AndTheGateShowsItsStep()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            CampaignSettings settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            StoryRules story = settings.StoryRules;
            foreach (TrailData trail in story.Trails.Trails)
            {
                state.storyNews.Clear();
                CampaignTrails.Begin(state, trail, settings.DiscoveryRules, new Random(4));
                for (int i = 0; i <= trail.Steps.Length; i++)
                {
                    yield return LoadBase(false);
                    Canvas.ForceUpdateCanvases();
                    Text body = GameObject.Find("FundingReportBody").GetComponent<Text>();
                    StringAssert.Contains(trail.Title, body.text);
                    Assert.LessOrEqual(body.preferredHeight, body.rectTransform.rect.height, $"{trail.name}, texte {i + 1}");
                    state.storyNews.Clear();
                    if (i < trail.Steps.Length)
                    {
                        var report = new MissionReport { destination = state.trail.address.designation, missionType = trail.Steps[i].mission, victory = true };
                        CampaignTrails.ApplyMission(state, report, story, settings.DiscoveryRules, new Random(4));
                    }
                }
            }

            state.storyNews.Clear();
            CampaignTrails.Begin(state, story.Trails.Trails[0], settings.DiscoveryRules, new Random(4));
            yield return LoadBase();
            StringAssert.Contains(state.trail.title, GameObject.Find("ProjectsLabel").GetComponent<Text>().text);
            Object.FindAnyObjectByType<GateScreenHud>().Open();
            yield return null;
            bool listed = false;
            foreach (PersonnelRow row in Object.FindObjectsByType<PersonnelRow>())
            {
                if (row.Label != null && row.Label.text.Contains(state.trail.address.designation) && row.Label.text.Contains("PISTE"))
                {
                    listed = true;
                    row.PrimaryButton.onClick.Invoke(); // CHOISIR
                    break;
                }
            }
            Assert.IsTrue(listed, "adresse signalée dans la liste");
            yield return null;
            Canvas.ForceUpdateCanvases();
            Text explained = null;
            foreach (Text label in Object.FindObjectsByType<Text>())
            {
                explained = label.text.Contains("étape 1 sur 3") && label.text.Contains("Au bout") ? label : explained;
            }
            Assert.IsNotNull(explained, "étape et récompense expliquées sur la fiche");
            Assert.LessOrEqual(explained.preferredHeight, explained.rectTransform.rect.height, "la fiche tient dans sa zone");
            CampaignSession.End();
        }
    }
}
