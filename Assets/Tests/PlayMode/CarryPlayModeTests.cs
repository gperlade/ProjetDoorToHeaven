using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Porter un soldat à terre en mission (étape 45) : prendre, avancer, poser, tomber avec lui, passer la porte.</summary>
    public sealed class CarryPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Carry_SlowsTheCarrier_StopsHisShots_AndTheGateSavesBoth()
        {
            yield return StartMission(MissionType.Elimination, 4270);
            RemoveEnemies(1);
            Time.timeScale = 20f;
            List<Unit> squad = SquadUnits();
            List<GridPosition> lane = FindOpenLane(6);
            Unit carrier = squad[0];
            Unit wounded = squad[1];
            Assert.IsTrue(carrier.PlaceAt(lane[1]));
            Assert.IsTrue(wounded.PlaceAt(lane[2]));
            Down(wounded);
            Assert.IsTrue(wounded.IsDowned);

            selection.Select(carrier);
            var points = carrier.GetComponent<UnitActionPoints>();
            var movement = carrier.GetComponent<UnitMovement>();
            var targeting = Object.FindAnyObjectByType<TargetingController>();
            points.Refill();
            int range = movement.MovementRange;
            Assert.IsTrue(targeting.CanStartAiming);
            Assert.AreEqual("PORTER " + wounded.DisplayName.ToUpperInvariant(), interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.AreEqual(points.Max - 1, points.Current);
            Assert.AreSame(wounded, carrier.Carried);
            Assert.IsFalse(grid.IsOccupied(lane[2]), "la case du blessé est libre");
            Assert.AreEqual(range - Unit.CarryMovementPenalty, movement.MovementRange);
            Assert.IsFalse(targeting.CanStartAiming);
            var downed = wounded.GetComponent<UnitDowned>();
            Assert.IsFalse(downed.CanBeRescued, "porté, il ne peut pas être stabilisé");
            Assert.IsTrue(downed.IsBleeding);

            // Il avance avec lui, le compte à rebours continue, puis le pose gratuitement.
            Assert.IsTrue(movement.StartMove(new[] { lane[1], lane[2], lane[3] }));
            yield return WaitUntil(() => !movement.IsMoving, "le porteur n'est pas arrivé");
            yield return null;
            Assert.Less(Vector3.Distance(wounded.transform.position, carrier.transform.position), 2f);
            int turnsLeft = downed.TurnsLeft;
            Enemies()[0].GetComponent<UnitStun>().TryStun(); // l'ennemi gardé, pris au hasard, ne doit pas abattre le porteur
            yield return EndTurn();
            Assert.AreEqual(turnsLeft - 1, downed.TurnsLeft);
            selection.Select(carrier);
            points.SpendAll();
            Assert.AreEqual("POSER LE BLESSÉ", interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsNull(carrier.Carried);
            Assert.IsTrue(wounded.IsPlacedOnGrid);
            Assert.AreSame(wounded, grid.GetCell(wounded.GridPosition).Occupant);
            Assert.IsTrue(downed.CanBeRescued);
            Assert.AreEqual(range, movement.MovementRange);

            // Il le reprend et passe la porte : les deux sont rentrés.
            yield return OpenGate(squad[2]);
            points.Refill();
            selection.Select(carrier);
            Assert.IsTrue(interact.TryInteract());
            yield return LeaveThroughGate(carrier);
            Assert.IsTrue(wounded.IsEvacuated);
            Assert.IsFalse(wounded.IsEliminated);
            Assert.IsFalse(downed.IsBleeding);
            yield return LeaveThroughGate(squad[2]);
            yield return LeaveThroughGate(squad[3]);
            Assert.AreEqual(MissionEndReason.Withdrawn, mission.EndReason);
            yield return null;
            Assert.IsFalse(wounded.IsEliminated, "sauvé par son porteur");
        }

        [UnityTest]
        public IEnumerator WhenTheCarrierFalls_TheWoundedSoldierLandsNextToHim()
        {
            yield return StartMission(MissionType.Elimination, 4270);
            RemoveEnemies(1);
            List<Unit> squad = SquadUnits();
            List<GridPosition> lane = FindOpenLane(4);
            Assert.IsTrue(squad[0].PlaceAt(lane[1]));
            Assert.IsTrue(squad[1].PlaceAt(lane[2]));
            Down(squad[1]);
            Assert.IsTrue(squad[0].PickUp(squad[1]));
            Down(squad[0]);
            Assert.IsNull(squad[0].Carried);
            Assert.IsTrue(squad[1].IsPlacedOnGrid);
            Assert.IsTrue(squad[1].IsDowned);
            Assert.LessOrEqual(Mathf.Abs(squad[1].GridPosition.X - lane[1].X), 1);
            Assert.LessOrEqual(Mathf.Abs(squad[1].GridPosition.Z - lane[1].Z), 1);
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome);
            yield return null;
        }

        private static void Down(Unit unit)
        {
            Health health = unit.GetComponent<Health>();
            health.TakeDamage(health.Current);
        }
    }
}
