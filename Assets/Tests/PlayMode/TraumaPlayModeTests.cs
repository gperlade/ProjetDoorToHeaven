using System.Collections;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Séquelles en mode Play (étape 96) : effets en mission, soins depuis la fiche du soldat.</summary>
    public sealed class TraumaPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator InMission_ATraumaChangesMoveAimAndNerves()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 5101);
            state.missionPlan.timeOfDay = TimeOfDay.Night;
            state.soldiers[0].trauma = SoldierTrauma.NightTerrors;
            state.soldiers[1].hardened = true;
            yield return StartMission(MissionType.Elimination, 5101);
            Unit afraid = SquadUnits().Find(unit => unit.DisplayName == "Essai Un"), hardened = SquadUnits().Find(unit => unit.DisplayName == "Essai Deux");
            var prediction = new ShotPrediction();
            prediction.Compute(grid, afraid, afraid.GetComponent<Combatant>(), LastEnemy());
            Assert.IsTrue(prediction.Modifiers.Any(modifier => modifier.Label == "Peur du noir" && modifier.Value == -10), "écrit dans la fenêtre de visée");
            StringAssert.Contains("précision −10 la nuit", UnitTrauma.Format(afraid));
            Assert.AreEqual(-10, UnitTrauma.GetShakenBonus(hardened));

            var trauma = afraid.GetComponent<UnitTrauma>();
            int range = afraid.GetComponent<UnitMovement>().MovementRange;
            trauma.Configure(SoldierTrauma.OldWound, false, false);
            Assert.AreEqual(range - 1, afraid.GetComponent<UnitMovement>().MovementRange);
            trauma.Configure(SoldierTrauma.ShakyHands, false, false);
            Assert.AreEqual(0, UnitTrauma.GetAimPenalty(afraid, 10f, out _));
            Assert.AreEqual(10, UnitTrauma.GetAimPenalty(afraid, 10.5f, out _));
            trauma.Configure(SoldierTrauma.NightTerrors, false, false);
            Assert.AreEqual(0, UnitTrauma.GetAimPenalty(afraid, 10f, out _), "en plein jour");
            CampaignSession.End();
        }

        [UnityTest]
        public IEnumerator TheSheet_SendsTheSoldierToTheInfirmary()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            SoldierRecord soldier = state.soldiers[0];
            soldier.trauma = SoldierTrauma.FrayedNerves;
            Object.FindAnyObjectByType<PersonnelHud>().Open();
            var sheet = Object.FindAnyObjectByType<SoldierSheetHud>();
            sheet.Open(state.soldiers[1].id);
            Assert.IsFalse(sheet.TreatButton.gameObject.activeSelf, "rien à soigner");
            sheet.Open(soldier.id);
            Assert.IsTrue(sheet.TreatButton.gameObject.activeInHierarchy);
            StringAssert.Contains("Séquelle, Nerfs à vif", GameObject.Find("SheetInfo").GetComponent<Text>().text);
            long budget = state.budget;
            sheet.TreatButton.onClick.Invoke();
            Assert.AreEqual(budget - 10000, state.budget);
            Assert.AreEqual(SoldierStatus.Wounded, soldier.status);
            Assert.IsFalse(sheet.TreatButton.gameObject.activeSelf);
            StringAssert.Contains("soigne sa séquelle", GameObject.Find("SheetInfo").GetComponent<Text>().text);
            CampaignSession.End();
        }
    }
}
