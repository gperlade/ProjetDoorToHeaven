using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Soldat capturé (étape 63), en mode Play : laissé à terre pendant un repli, il est emmené ; plus tard, une mission le ramène.</summary>
    public sealed class CaptivityPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator LeftOnTheGround_HeIsCaptured_ThenFreedWithHisSkills()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 4280);
            SoldierRecord lost = state.soldiers[1];
            lost.nickname = "Boussole";
            lost.rank = 2;
            lost.xp = 60;
            yield return StartMission(MissionType.Elimination, 4280);
            RemoveEnemies(1);
            List<Unit> squad = SquadUnits();
            PlaceNextTo(squad[1], new GridPosition(builder.Layout.DialDeviceCell.x, builder.Layout.DialDeviceCell.y));
            Health health = squad[1].GetComponent<Health>();
            health.TakeDamage(health.Max);
            Assert.IsTrue(squad[1].IsDowned);
            yield return OpenGate(squad[0]);
            // Il était tombé près du DHD, hors de la zone d'arrivée : l'autre rentre sans lui.
            Assert.IsFalse(extraction.IsInArrivalZone(squad[1]));
            yield return LeaveThroughGate(squad[0]);
            Assert.AreEqual(MissionEndReason.Withdrawn, mission.EndReason);
            Time.timeScale = 20f;
            yield return WaitUntil(() => !CampaignSession.IsMissionInProgress, "le bilan n'est pas arrivé");
            Time.timeScale = 1f;
            Assert.AreEqual(SoldierStatus.Captured, lost.status);
            Assert.AreEqual(1, state.captives.Count);
            CollectionAssert.IsEmpty(state.lastMission.deadSoldierIds);

            // Sa trace est trouvée : la mission est un sauvetage, et le prisonnier de la carte, c'est lui.
            state.captives[0].address = new DiscoveredAddress { designation = "G4K-731", description = "Forêt. " + CampaignCaptivity.Detail };
            state.captives[0].hoursLeft = 100;
            MissionPlan plan = MissionPlanner.CreatePlan(state.captives[0].address, false, 4244, MissionAssignment.GetType(state, state.captives[0].address));
            CampaignCaptivity.PreparePlan(state, state.captives[0].address, plan);
            CampaignSession.BeginMission(new[] { 1 }, "G4K-731", MissionScene, plan);
            yield return StartMission(MissionType.Rescue, 4244, configure: used => used.captiveSoldierId = plan.captiveSoldierId);
            var rescue = (CaptiveObjective)builder.Objective;
            Assert.AreEqual(lost.id, rescue.Identity.SoldierId);
            Assert.AreEqual("Boussole", rescue.Captive.DisplayName);
            Assert.AreEqual(2, rescue.Captive.GetComponent<UnitRank>().Rank);
            StringAssert.Contains("Boussole", rescue.Describe());
            squad = SquadUnits();
            PlaceNextTo(squad[0], rescue.Cell);
            selection.Select(squad[0]);
            Assert.IsTrue(interact.TryInteract());
            yield return OpenGate(squad[0]);
            yield return LeaveThroughGate(rescue.Captive);
            yield return LeaveThroughGate(squad[0]);
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
            Time.timeScale = 20f;
            yield return WaitUntil(() => !CampaignSession.IsMissionInProgress, "le second bilan n'est pas arrivé");
            Assert.AreEqual(2, state.soldiers.Count);
            Assert.IsTrue(lost.IsInService);
            Assert.AreEqual(CaptiveOutcome.Freed, state.lastMission.captiveOutcome);
            Assert.AreEqual(0, state.captives.Count);
        }
    }
}
