using System.Collections;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Mission d'escorte (étape 154), en mode Play : l'émissaire arrive avec l'escouade, part par les anneaux, et l'escouade le suit.</summary>
    public sealed class EscortPlayModeTests : MissionPlayModeTestBase
    {
        private EscortObjective escort;

        private IEnumerator StartEscort(int seed)
        {
            yield return StartMission(MissionType.Escort, seed, 2);
            escort = (EscortObjective)builder.Objective;
            Assert.IsNotNull(escort.Envoy, "l'émissaire est là");
        }

        private void PutOnPad(Unit unit, int dx, int dz)
        {
            Assert.IsTrue(unit.PlaceAt(new GridPosition(escort.Cell.X + dx, escort.Cell.Z + dz)), $"{unit.DisplayName} sur la plateforme");
            unit.GetComponent<UnitActionPoints>().Refill();
        }

        [UnityTest]
        public IEnumerator TheEnvoyLeavesByTheRings_ThenTheSquadFollows()
        {
            yield return StartEscort(6120);
            Unit envoy = escort.Envoy, first = SquadUnits()[0];
            CollectionAssert.Contains(selection.Units, envoy, "le joueur le dirige");
            Assert.Greater(escort.TurnsLeft, 0);
            StringAssert.Contains(EscortRules.WithArticle(escort.Kind, envoy.DisplayName), escort.Describe());

            PutOnPad(first, 1, 0);
            selection.Select(first);
            Assert.IsFalse(escort.CanInteract(first), "l'émissaire d'abord");
            PutOnPad(envoy, 0, 0);
            selection.Select(envoy);
            Assert.AreSame(escort, interact.Available);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(escort.IsSafe);
            Assert.IsTrue(envoy.IsEvacuated);
            Assert.IsTrue(mission.IsObjectiveDone);
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome, "l'escouade doit encore rentrer");
            Assert.AreEqual(0, mission.GetStatus().Evacuated, "son départ ne sauve pas les autres");

            foreach (Unit soldier in SquadUnits())
            {
                if (soldier.IsEvacuated)
                {
                    continue;
                }
                PutOnPad(soldier, 0, 1);
                selection.Select(soldier);
                Assert.IsTrue(escort.CanInteract(soldier));
                Assert.IsTrue(interact.TryInteract());
            }
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
            Assert.AreEqual(MissionEndReason.ObjectiveDone, mission.EndReason);
        }

        [UnityTest]
        public IEnumerator ADeadEnvoy_FailsTheMission_AndADownedOneCanBeCarried()
        {
            yield return StartEscort(6121);
            Unit envoy = escort.Envoy, carrier = SquadUnits()[0];
            Down(envoy);
            Assert.IsTrue(envoy.IsDowned);
            Assert.IsFalse(escort.IsLost, "à terre, il peut encore être sauvé");
            PlaceNextTo(carrier, envoy.GridPosition);
            Assert.IsTrue(carrier.PickUp(envoy));
            PutOnPad(carrier, 0, 0);
            selection.Select(carrier);
            Assert.IsTrue(escort.CanInteract(carrier), "porté par un camarade");
            escort.Interact(carrier);
            Assert.IsTrue(escort.IsSafe);
            Assert.IsTrue(envoy.IsEvacuated);
            Assert.IsTrue(carrier.IsEvacuated);

            yield return StartEscort(6122);
            escort.Envoy.MarkEliminated();
            Assert.IsTrue(escort.IsLost);
            Assert.IsTrue(mission.IsObjectiveFailed);
            Assert.IsFalse(escort.CanInteract(SquadUnits()[0]));
            StringAssert.Contains("mort", escort.Describe());
        }

        [UnityTest]
        public IEnumerator TheEnvoyWhoGoesHomeByTheGate_CancelsTheEscort()
        {
            yield return StartEscort(6123);
            yield return OpenGate(SquadUnits()[0]);
            Unit envoy = escort.Envoy;
            Assert.IsTrue(envoy.PlaceAt(FreeArrivalCell()));
            Assert.IsTrue(extraction.Leave(envoy));
            Assert.IsTrue(mission.IsObjectiveFailed);
            StringAssert.Contains("annulée", escort.Describe());
        }
    }
}
