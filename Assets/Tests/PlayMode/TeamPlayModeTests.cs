using System.Collections;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests.PlayMode
{
    /// <summary>Équipes SG dans la fenêtre de préparation (étape 126) : former une équipe, la rappeler, revenir à l'équipement.</summary>
    public sealed class TeamPlayModeTests : MissionPlayModeTestBase
    {
        private static void Click(string buttonName)
        {
            GameObject button = GameObject.Find(buttonName);
            Assert.IsNotNull(button, buttonName);
            button.GetComponent<Button>().onClick.Invoke();
        }

        private static PersonnelRow[] Rows() => GameObject.Find("PreparationEquipmentScroll").GetComponentsInChildren<PersonnelRow>();

        [UnityTest]
        public IEnumerator Teams_AreSavedAndCalled_FromThePreparationWindow()
        {
            CampaignState state = BeginCampaign(MissionType.Recovery, 4244);
            state.missionSquad.Clear();
            state.day = 25;
            CampaignRules.AddSoldier(state, "Essai Trois", "Class_Soldat", string.Empty, string.Empty);
            yield return LoadBase();
            var window = Object.FindAnyObjectByType<SquadPreparationHud>();
            window.Open();
            yield return null;
            Click("SquadSlot1");
            yield return null;
            int equipmentRows = Rows().Length;
            Assert.Greater(equipmentRows, 0);
            Click("TeamsButton");
            yield return null;
            PersonnelRow[] rows = Rows();
            Assert.AreEqual(CampaignTeams.Count, rows.Length);
            StringAssert.Contains("SG-1", rows[0].Label.text);
            Assert.IsFalse(rows[0].PrimaryButton.interactable, "pas encore formée");

            // Les soldats choisis deviennent SG-2.
            for (int slot = 0; slot < state.squadSlots.Count; slot++)
            {
                CampaignArmory.ClearSlot(state, slot);
            }
            CampaignArmory.AssignToSlot(state, 0, state.soldiers[0].id);
            CampaignArmory.AssignToSlot(state, 1, state.soldiers[2].id);
            rows[1].SecondaryButton.onClick.Invoke();
            Assert.AreEqual(2, CampaignTeams.Find(state, state.soldiers[2].id));

            // Une autre équipe est choisie, puis SG-2 est rappelée.
            yield return null;
            CampaignArmory.ClearSlot(state, 0);
            CampaignArmory.AssignToSlot(state, 1, state.soldiers[1].id);
            rows = Rows();
            StringAssert.Contains("Essai Trois", rows[1].Label.text);
            Assert.IsTrue(rows[1].PrimaryButton.interactable);
            rows[1].PrimaryButton.onClick.Invoke();
            Assert.AreEqual(state.soldiers[0].id, state.squadSlots[0]);
            Assert.AreEqual(state.soldiers[2].id, state.squadSlots[1]);

            // RETOUR : l'équipement du soldat choisi.
            yield return null;
            Click("SquadSlot1");
            yield return null;
            Assert.AreEqual(equipmentRows, Rows().Length);
            Assert.AreEqual("CHANGER", Rows()[0].PrimaryButton.GetComponentInChildren<Text>().text);
        }
    }
}
