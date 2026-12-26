using System.Collections;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Mission de capture (étape 81), en mode Play : le chef, sa limite de tours, sa capture à bout de forces, son départ.</summary>
    public sealed class LeaderPlayModeTests : MissionPlayModeTestBase
    {
        private LeaderObjective Leader => (LeaderObjective)builder.Objective;

        [UnityTest]
        public IEnumerator Leader_GuardsTheSite_AndIsCapturedWhenExhausted_ThenBroughtHome()
        {
            CampaignState state = BeginCampaign(MissionType.Capture, 7310);
            yield return StartMission(MissionType.Capture, 7310);
            Unit target = Leader.Target, soldier = SquadUnits()[0], other = SquadUnits()[1];
            StringAssert.IsMatch("officier|goauld", target.GetComponent<UnitEnemyType>().Data.Key);
            Assert.AreEqual(EnemyGroupBehavior.Post, target.GetComponent<EnemyGroupMember>().Behavior);
            Assert.AreEqual(1, target.GetComponent<EnemyGroupMember>().GroupId);
            Assert.That(Leader.TurnLimit, Is.InRange(MissionTypeRules.MinTurns, MissionTypeRules.MaxTurns));
            Assert.AreEqual("CIBLE ?", Leader.MarkerText);
            Assert.AreEqual(target.GridPosition, Leader.Cell);
            StringAssert.StartsWith("Capturer " + target.DisplayName, Leader.Describe());

            // En pleine forme, il ne se laisse pas prendre ; à 2 points de vie, si.
            PlaceNextTo(soldier, target.GridPosition);
            soldier.GetComponent<UnitActionPoints>().Refill();
            selection.Select(soldier);
            Object.FindAnyObjectByType<Vision.SquadVision>().Refresh();
            yield return null;
            Assert.AreEqual("CIBLE", Leader.MarkerText);
            Assert.AreNotEqual(CaptureInteraction.ActionLabel, interact.Available?.Label);
            Health health = target.GetComponent<Health>();
            health.TakeDamage(health.Current - CaptureInteraction.SurrenderHealth, soldier);
            yield return WaitUntil(() => interact.CanInteract, "réaction à l'attaque sans fin");
            Assert.AreEqual(CaptureInteraction.ActionLabel, interact.Available.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(Leader.IsCaptured);
            Assert.IsTrue(mission.IsObjectiveDone);
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome, "il reste ses gardes, ou la porte");
            Assert.AreEqual(0, Leader.TurnsLeft);
            Assert.IsEmpty(Leader.MarkerText);

            // Départ par la porte : le prisonnier suit le soldat qui l'a pris.
            RemoveEnemies(1);
            yield return OpenGate(other);
            yield return LeaveThroughGate(soldier);
            yield return LeaveThroughGate(other);
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
            yield return WaitUntil(() => state.missionReportPending, "le bilan n'est pas arrivé");
            Assert.IsTrue(state.lastMission.leaderCaptured);
            Assert.AreEqual(60000, state.lastMission.rewardMoney);
            Assert.AreEqual(1, state.lastMission.capturedEnemies.Count);
        }

        [UnityTest]
        public IEnumerator Leader_LeavesAtTheLastTurn_AndTheObjectiveIsLost()
        {
            yield return StartMission(MissionType.Capture, 7311);
            Unit target = Leader.Target;
            foreach (Unit enemy in Enemies())
            {
                if (enemy != target)
                {
                    enemy.MarkEliminated();
                }
            }
            while (turns.TurnNumber < Leader.TurnLimit)
            {
                yield return EndTurn();
                Assert.IsFalse(Leader.HasEscaped, "tour " + turns.TurnNumber);
            }
            Assert.AreEqual(1, Leader.TurnsLeft);
            Assert.IsTrue(turns.EndTurn());
            yield return WaitUntil(() => Leader.HasEscaped, "il devait partir");
            Assert.IsTrue(mission.IsObjectiveFailed);
            Assert.AreEqual(MissionOutcome.Defeat, mission.Outcome, "plus d'ennemi, et l'objectif est perdu");
            Assert.AreEqual(MissionEndReason.ObjectiveFailed, mission.EndReason);
            StringAssert.StartsWith("Trop tard", Leader.Describe());
            yield return WaitUntil(() => !target.gameObject.activeSelf, "il est encore là");
        }
    }
}
