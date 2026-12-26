using System.Collections;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests.PlayMode
{
    /// <summary>Onglets du JOURNAL (étape 116) : histoire, fiches des ennemis vaincus, bilan.</summary>
    public sealed class ArchivesPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Journal_ShowsDefeatedEnemies_AndTheSummary()
        {
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            DefeatedEnemy.Add(state.defeatedEnemies, "jaffa", 3);
            DefeatedEnemy.Add(state.defeatedEnemies, "kull", 1);
            Text journal = GameObject.Find("StoryJournalButton").GetComponentInChildren<Text>();
            var hud = Object.FindAnyObjectByType<StoryHud>();
            Assert.AreEqual("JOURNAL", journal.text);
            hud.SendMessage("RefreshBanner"); // le bandeau suit l'horloge de la base
            Assert.AreEqual("JOURNAL (2)", journal.text);
            hud.Open();
            yield return null;
            Text details = GameObject.Find("StoryDetails").GetComponent<Text>();
            string chapter = details.text;

            hud.EnemyTab.onClick.Invoke();
            Assert.AreEqual("Guerrier jaffa", GameObject.Find("StoryName").GetComponent<Text>().text);
            StringAssert.Contains("CONSEIL", details.text);
            Assert.AreEqual("JOURNAL (1)", journal.text, "la fiche ouverte est lue");
            foreach (PersonnelRow row in Object.FindObjectsByType<PersonnelRow>())
            {
                if (row.Label.text.Contains("Super-soldat"))
                {
                    StringAssert.Contains("NOUVEAU", row.Label.text);
                    row.PrimaryButton.onClick.Invoke();
                    break;
                }
            }
            Assert.AreEqual("Super-soldat", GameObject.Find("StoryName").GetComponent<Text>().text);
            Assert.AreEqual("JOURNAL", journal.text);

            hud.SummaryTab.onClick.Invoke();
            Assert.IsNotNull(GameObject.Find("CampaignEpilogueWindow"));
            StringAssert.Contains("Guerrier jaffa : 3", GameObject.Find("CampaignEpilogueText_1").GetComponent<Text>().text);
            GameObject.Find("CampaignEpilogueCloseButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsNull(GameObject.Find("CampaignEpilogueWindow"));
            Assert.IsTrue(hud.IsOpen, "RETOUR ramène au journal");

            hud.StoryTab.onClick.Invoke();
            Assert.AreEqual(chapter, details.text);
        }
    }
}
