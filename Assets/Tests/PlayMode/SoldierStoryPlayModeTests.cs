using System.Collections;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Fenêtre PARCOURS (étape 166) : ouverte depuis la fiche, et depuis le mémorial pour un soldat tombé.</summary>
    public sealed class SoldierStoryPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheStory_OpensFromTheSheet_AndFromTheMemorial()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            SoldierRecord fallen = state.soldiers[1];
            SoldierDiaries.Update(state);
            fallen.status = SoldierStatus.Dead;
            fallen.deathDay = 1;

            var personnel = Object.FindAnyObjectByType<PersonnelHud>();
            personnel.Open();
            var sheet = Object.FindAnyObjectByType<SoldierSheetHud>();
            sheet.Open(state.soldiers[0].id);
            sheet.StoryButton.onClick.Invoke();
            Assert.IsTrue(personnel.StoryWindow.IsOpen);
            StringAssert.Contains("Arrivée à la base", personnel.StoryWindow.EventsText);
            Assert.AreEqual(SoldierBiography.Format(state.soldiers[0]), personnel.StoryWindow.BiographyText);
            personnel.StoryWindow.Close();
            sheet.Close();

            GameObject.Find("HistoryTab").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Button memorial = Object.FindObjectsByType<Button>().Single(button => button.name == "MemorialStoryButton");
            memorial.onClick.Invoke();
            Assert.IsTrue(personnel.StoryWindow.IsOpen);
            StringAssert.Contains("Mort au combat", personnel.StoryWindow.EventsText);
            personnel.Close();
            Assert.IsFalse(personnel.StoryWindow.IsOpen, "fermée avec la fenêtre du personnel");
            CampaignSession.End();
        }
    }
}
