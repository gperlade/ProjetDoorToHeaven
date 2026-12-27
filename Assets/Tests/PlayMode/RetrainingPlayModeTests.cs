using System.Collections;
using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Personnel (étape 148), en mode Play : le bouton TRI, puis RÉENTRAÎNER et sa confirmation dans la fiche.</summary>
    public sealed class RetrainingPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheListIsSorted_ThenASoldierStartsOver()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            CampaignSettings settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            SoldierRecord soldier = state.soldiers.Last();
            soldier.name = "Zoé Essai";
            soldier.rank = 2;
            while (CampaignProgression.TryChooseSkill(soldier, true, settings.ProgressionRules))
            {
            }
            if (!CampaignTactics.HasRoom(state, settings.TechnologyRules))
            {
                state.facility.rooms.RemoveAll(room => room.type == RoomType.Laboratory); // de quoi l'alimenter
                state.facility.rooms.Add(new BaseRoomRecord(RoomType.TrainingCenter, 2, 3, 1));
            }

            var personnel = Object.FindAnyObjectByType<PersonnelHud>();
            personnel.Open();
            Button sort = GameObject.Find("SoldierSortButton").GetComponent<Button>();
            Assert.AreEqual("TRI : ARRIVÉE", sort.GetComponentInChildren<Text>().text);
            StringAssert.DoesNotContain("Zoé", FirstRow());
            sort.onClick.Invoke();
            yield return null;
            Assert.AreEqual("TRI : GRADE", sort.GetComponentInChildren<Text>().text);
            StringAssert.Contains("Zoé", FirstRow());

            var sheet = Object.FindAnyObjectByType<SoldierSheetHud>();
            sheet.Open(soldier.id);
            Assert.IsTrue(sheet.RetrainButton.isActiveAndEnabled && sheet.RetrainButton.interactable, "rien d'autre à choisir");
            Canvas.ForceUpdateCanvases();
            Text details = GameObject.Find("SkillDetails").GetComponent<Text>();
            StringAssert.Contains("Réentraîner", details.text);
            Assert.LessOrEqual(details.preferredHeight, details.rectTransform.rect.height);
            long budget = state.budget;
            sheet.RetrainButton.onClick.Invoke();
            Assert.AreEqual(budget, state.budget, "un clic ne suffit pas");
            StringAssert.Contains("CONFIRMER", sheet.RetrainButton.GetComponentInChildren<Text>().text);
            sheet.RetrainButton.onClick.Invoke();
            Assert.AreEqual(budget - settings.RetrainRules.Cost, state.budget);
            Assert.AreEqual(2, CampaignProgression.GetPendingChoices(soldier));
            Assert.IsFalse(sheet.RetrainButton.gameObject.activeSelf, "CHOISIR a repris la place");
            Assert.IsNotNull(GameObject.Find("ChooseSkillButton"));
            CampaignSession.End();
        }

        [UnityTest]
        public IEnumerator EverySkillDetail_FitsAboveTheButtons()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            CampaignSettings settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            ProgressionRules rules = settings.ProgressionRules;
            state.budget = 0; // la ligne la plus longue : ce qu'il manque
            SoldierRecord soldier = state.soldiers[0];
            soldier.extraSkills.Clear();
            Object.FindAnyObjectByType<PersonnelHud>().Open();
            var sheet = Object.FindAnyObjectByType<SoldierSheetHud>();
            var tooLong = new System.Collections.Generic.List<string>();
            foreach (string classId in new[] { "Class_Soldat", "Class_Scientifique", "Class_Archeologue", "Class_Jaffa" })
            {
                foreach (bool first in new[] { true, false })
                {
                    soldier.classId = classId;
                    soldier.skills.Clear();
                    soldier.rank = rules.MaxRank;
                    while (CampaignProgression.TryChooseSkill(soldier, first, rules))
                    {
                    }
                    foreach (string id in soldier.skills)
                    {
                        sheet.Open(soldier.id);
                        GameObject.Find("Node_" + id).GetComponent<Button>().onClick.Invoke();
                        Assert.IsTrue(sheet.RetrainButton.gameObject.activeSelf, id);
                        Text details = GameObject.Find("SkillDetails").GetComponent<Text>();
                        if (details.preferredHeight > details.rectTransform.rect.height)
                        {
                            tooLong.Add($"{id} : {details.preferredHeight} sur {details.rectTransform.rect.height}");
                        }
                    }
                }
            }
            Assert.IsEmpty(tooLong, string.Join("\n", tooLong));
            CampaignSession.End();
        }

        private static string FirstRow()
        {
            return Object.FindObjectsByType<PersonnelRow>(FindObjectsInactive.Exclude).OrderBy(row => row.transform.GetSiblingIndex()).First()
                .GetComponentsInChildren<Text>().First(text => text.text.Length > 20).text;
        }
    }
}
