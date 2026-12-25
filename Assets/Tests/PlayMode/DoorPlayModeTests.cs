using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Ouvrir une porte sans la franchir (étape 50), par un soldat ou par un ennemi, quand quelqu'un est juste derrière.</summary>
    public sealed class DoorPlayModeTests : MissionPlayModeTestBase
    {
        private IGridDoor door;
        private GridPosition outside, inside;

        [TearDown]
        public void ResetSite()
        {
            MissionMapBuilder.SiteOverrideForTests = null;
        }

        /// <summary>Un village, un seul ennemi derrière une porte fermée et un soldat devant.</summary>
        private IEnumerator StartAtTheDoor()
        {
            MissionMapBuilder.SiteOverrideForTests = SiteKind.Village;
            yield return StartMission(MissionType.Elimination, 5150);
            RemoveEnemies(1);
            FindDoor();
            Time.timeScale = 20f;
        }

        private void FindDoor()
        {
            for (int z = 0; z < grid.Depth; z++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var from = new GridPosition(x, z);
                    foreach (GridPosition direction in GridPosition.CardinalDirections)
                    {
                        GridPosition to = from + direction;
                        if (grid.TryGetClosedDoorBetween(from, to, out door) && IsFree(from) && IsFree(to))
                        {
                            outside = from;
                            inside = to;
                            return;
                        }
                    }
                }
            }
            Assert.Fail("aucune porte libre des deux côtés");
        }

        private bool IsFree(GridPosition position)
        {
            return grid.TryGetCell(position, out GridCell cell) && cell.IsWalkable && !cell.IsOccupied;
        }

        [UnityTest]
        public IEnumerator Soldier_OpensADoorWithoutEntering_ForFree_AndSeesTheEnemyBehindIt()
        {
            yield return StartAtTheDoor();
            Unit enemy = LastEnemy();
            Unit soldier = SquadUnits()[0];
            Assert.IsTrue(enemy.PlaceAt(inside));
            Assert.IsTrue(soldier.PlaceAt(outside));
            selection.Select(soldier);
            yield return null;
            var points = soldier.GetComponent<UnitActionPoints>();
            int before = points.Current;
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            Assert.IsFalse(awareness.IsEnemyAlerted(enemy), "la porte fermée le cache");

            Assert.AreEqual("OUVRIR LA PORTE", interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(door.IsOpen);
            Assert.AreEqual(before, points.Current, "ouvrir une porte est gratuit");
            Assert.AreEqual(outside, soldier.GridPosition);
            Assert.AreNotEqual("OUVRIR LA PORTE", interact.Available?.Label);
            Assert.IsTrue(DoorToHeaven.Vision.UnitVisibility.IsVisibleToPlayer(enemy), "la porte ouverte montre l'ennemi");
            Assert.IsTrue(awareness.IsEnemyAlerted(enemy), "et l'ennemi voit le soldat");
        }

        [UnityTest]
        public IEnumerator Enemy_OpensTheDoor_WhenASoldierBlocksIt()
        {
            yield return StartAtTheDoor();
            Unit enemy = LastEnemy();
            Unit soldier = SquadUnits()[0];
            Object.FindAnyObjectByType<EnemyAwareness>().AlertGroupOf(enemy, "essai");
            yield return WaitUntil(() => turns.CanEndTurn, "réaction à l'alerte sans fin"); // il court d'abord se couvrir
            Assert.IsTrue(enemy.GridPosition == inside || enemy.PlaceAt(inside));
            Assert.IsTrue(soldier.PlaceAt(outside));
            Assert.IsFalse(door.IsOpen);
            yield return EndTurn();
            Assert.IsTrue(door.IsOpen, "l'ennemi ouvre la porte bloquée par le soldat");
        }
    }
}
