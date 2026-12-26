using System.Collections;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Boutons de préparation rapide à la base (étape 92).</summary>
    public sealed class SquadSetupPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheTwoButtons_FillTheSquad_ThenEquipIt()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 5201);
            state.missionSquad.Clear();
            yield return LoadBase();
            Object.FindAnyObjectByType<SquadPreparationHud>().Open();
            CampaignArmory.ClearSlot(state, 0);
            CampaignArmory.ClearSlot(state, 1);
            CampaignArmory.AddStock(state, "Armor_Reinforced", 1);
            Object.FindAnyObjectByType<SquadPreparationHud>().Open(); // les boutons suivent l'équipe
            yield return null;

            Button help = GameObject.Find("SquadHelpButton").GetComponent<Button>(), gear = GameObject.Find("BestGearButton").GetComponent<Button>();
            Assert.AreEqual("COMPLÉTER L'ÉQUIPE", help.GetComponentInChildren<Text>().text);
            Assert.IsTrue(help.interactable);
            help.onClick.Invoke();
            yield return null;
            Assert.Greater(state.squadSlots[0], 0);
            Assert.Greater(state.squadSlots[1], 0);
            Assert.IsFalse(help.interactable, "Plus personne à ajouter, ou équipe pleine.");
            StringAssert.Contains("Dans l'équipe", GameObject.Find("PreparationMessage").GetComponent<Text>().text);

            Assert.IsTrue(gear.interactable);
            gear.onClick.Invoke();
            yield return null;
            Assert.AreEqual("Armor_Reinforced", state.FindSoldier(state.squadSlots[0]).armorId);
            StringAssert.Contains("chang", GameObject.Find("PreparationMessage").GetComponent<Text>().text);
            CampaignSession.End();
        }
    }
}
