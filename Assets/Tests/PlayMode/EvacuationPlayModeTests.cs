using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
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
    /// <summary>Évacuation d'un village en mode Play (étape 105) : sauver en passant à côté, rafle ennemie, explosion, fin de mission, reprise.</summary>
    public sealed class EvacuationPlayModeTests : MissionPlayModeTestBase
    {
        private EvacuationObjective village;

        private IEnumerator StartEvacuation(int seed, int threat = 1)
        {
            yield return StartMission(MissionType.Evacuation, seed, threat);
            village = builder.Objective as EvacuationObjective;
            Assert.IsNotNull(village);
            Time.timeScale = 20f;
        }

        [UnityTest]
        public IEnumerator PassingNextToAVillager_SavesHim_AndFiveAreEnough()
        {
            yield return StartEvacuation(6100);
            Assert.AreEqual(EvacuationRules.VillagerCount, village.Total);
            Assert.IsNull(SquadConcealment.Active, "l'ennemi attend l'escouade");
            Villager first = village.Villagers[0];
            Assert.IsTrue(grid.IsOccupied(first.Cell));

            // Un vrai déplacement qui passe à côté.
            Unit soldier = SquadUnits()[0];
            PlaceNextTo(soldier, first.Cell);
            var movement = soldier.GetComponent<UnitMovement>();
            GridPosition next = soldier.GridPosition;
            GridPosition far = next;
            foreach (GridPosition direction in GridPosition.CardinalDirections)
            {
                GridPosition cell = next + direction;
                if (grid.TryGetEdgeBetween(next, cell, out CellEdge edge) && edge.Kind == default && grid.GetCell(cell).IsWalkable && !grid.IsOccupied(cell))
                {
                    far = cell;
                }
            }
            Assert.AreNotEqual(next, far);
            Assert.IsTrue(soldier.PlaceAt(far));
            Assert.AreEqual(0, village.Saved);
            Assert.IsTrue(movement.StartMove(new List<GridPosition> { far, next }, false));
            yield return WaitUntil(() => !movement.IsMoving, "le soldat n'arrive pas");
            Assert.AreEqual(1, village.Saved);
            Assert.AreEqual(VillagerState.Saved, first.State);
            Assert.IsFalse(grid.IsOccupied(first.Cell), "sa case est libre");
            StringAssert.Contains("Sauvés : 1 / 5", village.Describe());

            for (int i = 1; i < 5; i++)
            {
                Assert.IsFalse(mission.IsObjectiveDone);
                village.ReachFrom(village.Villagers[i].Cell + GridPosition.CardinalDirections[0]);
                if (village.Villagers[i].State == VillagerState.Waiting)
                {
                    PlaceNextTo(soldier, village.Villagers[i].Cell);
                    village.ReachFrom(soldier.GridPosition);
                }
            }
            Assert.GreaterOrEqual(village.Saved, 5);
            Assert.IsTrue(mission.IsObjectiveDone);
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome, "il reste des habitants et des ennemis");
            RemoveEnemies(1);
            Down(LastEnemy());
            yield return WaitUntil(() => mission.Outcome != MissionOutcome.InProgress, "la mission aurait dû se terminer");
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
            Assert.AreEqual(village.Total, village.GetFinalSaved(mission.IsZoneSecured), "les autres sont sauvés avec la zone");
        }

        [UnityTest]
        public IEnumerator TheEnemy_TakesOneVillagerPerTurn_ThenTheVillageIsLost()
        {
            yield return StartEvacuation(6101);
            RemoveEnemies(1);
            Unit raider = LastEnemy();
            foreach (Unit soldier in SquadUnits())
            {
                soldier.GetComponent<Health>().SetMaxHealth(60);
            }
            var taken = new List<Unit>();
            Object.FindAnyObjectByType<EnemyTurnController>().VillagerTakenAnnounced += taken.Add;
            yield return EndTurn();
            yield return EndTurn();
            Assert.AreEqual(0, village.Lost, "deux tours de répit");
            for (int turn = 0; turn < 6 && village.Lost == 0; turn++)
            {
                yield return EndTurn();
            }
            Assert.AreEqual(1, village.Lost);
            Assert.AreEqual(1, taken.Count);
            Assert.AreSame(raider, taken[0]);
            int before = village.Lost;
            yield return EndTurn();
            Assert.LessOrEqual(village.Lost, before + 1, "un seul par tour au niveau 1");

            // Une explosion à côté d'un habitant le tue.
            Villager victim = null;
            foreach (Villager villager in village.Villagers)
            {
                victim = villager.State == VillagerState.Waiting ? villager : victim;
            }
            before = village.Lost;
            var thrower = Object.FindAnyObjectByType<GrenadeThrower>();
            Assert.AreEqual("<color=#FF8A70>ATTENTION : 1 villageois serait tué</color>", EvacuationObjective.FormatBlastWarning(village, new[] { victim.Cell }));
            Assert.IsEmpty(EvacuationObjective.FormatBlastWarning(null, new[] { victim.Cell }), "pas une évacuation");
            thrower.Detonate(raider, victim.Cell, 0, 1);
            Assert.AreEqual(before, village.Lost, "une grenade sans dégâts ne tue personne");
            thrower.Detonate(raider, victim.Cell, 1, 1);
            Assert.AreEqual(0, village.CountInBlast(new[] { victim.Cell }), "il n'est plus là");
            Assert.Greater(village.Lost, before);
            Assert.AreEqual(VillagerState.Lost, victim.State);

            foreach (Villager villager in village.Villagers)
            {
                if (!mission.IsObjectiveFailed)
                {
                    village.Take(villager);
                }
            }
            Assert.IsTrue(mission.IsObjectiveFailed);
            Assert.AreEqual(8, village.Lost);
            Assert.IsTrue(village.ShouldLeave);
            StringAssert.Contains("se replier", village.Describe());
        }

        [UnityTest]
        public IEnumerator ASavedMission_KeepsTheFateOfEachVillager()
        {
            yield return StartEvacuation(6102);
            village.Take(village.Villagers[2]);
            Unit soldier = SquadUnits()[0];
            PlaceNextTo(soldier, village.Villagers[4].Cell);
            village.ReachFrom(soldier.GridPosition);
            var saved = new ObjectiveSnapshot();
            village.Capture(saved);
            saved = JsonUtility.FromJson<ObjectiveSnapshot>(JsonUtility.ToJson(saved));
            int savedCount = village.Saved;

            yield return StartEvacuation(6102);
            Assert.AreEqual(0, village.Saved + village.Lost);
            village.RestoreState(saved, _ => null);
            Assert.AreEqual(savedCount, village.Saved);
            Assert.AreEqual(1, village.Lost);
            Assert.AreEqual(VillagerState.Lost, village.Villagers[2].State);
            Assert.IsFalse(grid.IsOccupied(village.Villagers[2].Cell));
            yield return null;
        }
    }
}
