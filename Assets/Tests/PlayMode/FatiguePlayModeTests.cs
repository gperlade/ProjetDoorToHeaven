using System.Collections;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Fatigue en mode Play (étape 86) : malus de visée annoncé en mission, fenêtres de la base.</summary>
    public sealed class FatiguePlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator ATiredSoldier_AimsWorse_AndTheWindowSaysWhy()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 5101);
            state.soldiers[0].fatigueHours = 20 * 24;
            yield return StartMission(MissionType.Elimination, 5101);
            Unit tired = SquadUnits().Find(unit => unit.DisplayName == "Essai Un"), rested = SquadUnits().Find(unit => unit.DisplayName == "Essai Deux");
            Assert.IsTrue(tired.TryGetComponent(out UnitFatigue fatigue));
            Assert.AreEqual(FatigueLevel.Exhausted, fatigue.Level);
            Assert.IsFalse(rested.TryGetComponent(out UnitFatigue _));

            Unit enemy = LastEnemy();
            var prediction = new ShotPrediction();
            prediction.Compute(grid, tired, tired.GetComponent<Combatant>(), enemy);
            bool found = false;
            foreach (HitModifier modifier in prediction.Modifiers)
            {
                found |= modifier.Label == "Épuisé" && modifier.Value == -10;
            }
            Assert.IsTrue(found, "le malus est écrit dans la fenêtre de visée");
            Assert.AreEqual(25, UnitFatigue.GetShakenBonus(tired));
            Assert.AreEqual(0, UnitFatigue.GetShakenBonus(rested));
            StringAssert.Contains("précision −10", UnitFatigue.Format(tired));
            CampaignSession.End();
        }

        [UnityTest]
        public IEnumerator TheBase_ShowsWhoIsTired()
        {
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            state.soldiers[0].fatigueHours = 10 * 24;
            Object.FindAnyObjectByType<SquadPreparationHud>().Open();
            yield return null;
            StringAssert.Contains("fatigué : précision −5", GameObject.Find("SquadSlot1").GetComponentInChildren<UnityEngine.UI.Text>().text);
            CampaignSession.End();
        }
    }
}
