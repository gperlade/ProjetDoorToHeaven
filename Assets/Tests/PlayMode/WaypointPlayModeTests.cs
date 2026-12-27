using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Points de passage en mode Play (étape 130) : Maj + clic droit pose un point, le soldat fait le détour, Échap annule.</summary>
    public sealed class WaypointPlayModeTests : PointerPlayModeTestBase
    {
        /// <summary>Case libre à côté de l'allée, d'où l'on revient sur elle : le coin du détour.</summary>
        private GridPosition FindCorner(List<GridPosition> lane, ReachableArea area)
        {
            foreach (int side in new[] { 1, -1 })
            {
                var corner = new GridPosition(lane[1].X, lane[1].Z + side);
                if (grid.IsInside(corner) && area.IsReachable(corner) && !grid.HasUpperLevel(corner.X, corner.Z))
                {
                    return corner;
                }
            }
            Assert.Fail("aucune case libre à côté de l'allée");
            return default;
        }

        private IEnumerator ShiftRightClick()
        {
            Press(Key.LeftShift);
            yield return Frames();
            yield return RightClick();
            Press();
            yield return Frames();
        }

        [UnityTest]
        public IEnumerator TheSoldier_GoesThroughTheChosenCell()
        {
            yield return StartMission(MissionType.Elimination, 5170, 1, plan => plan.site = SiteKind.None);
            Object.FindAnyObjectByType<CameraController>().enabled = false;
            view = Camera.main;
            moves = Object.FindAnyObjectByType<UnitMoveController>();
            RemoveEnemies(1);
            Unit soldier = SquadUnits()[0];
            List<GridPosition> lane = FindOpenLane(6);
            Assert.IsTrue(soldier.PlaceAt(lane[0]));
            soldier.GetComponent<UnitActionPoints>().Refill();
            yield return RefreshArea(soldier);
            GridPosition corner = FindCorner(lane, moves.CurrentArea);
            int direct = moves.CurrentArea.GetDistance(lane[2]);

            // Un point posé : personne ne bouge, le reste de la zone repart de lui.
            yield return PointAt(grid.GridToWorld(corner));
            yield return ShiftRightClick();
            Assert.AreEqual(1, moves.Waypoints.Count);
            Assert.IsFalse(moves.IsAnyUnitMoving);
            Assert.AreEqual(corner, PreviewEnd());
            Assert.IsNotNull(GameObject.Find("Waypoint_1"));
            yield return PointAt(grid.GridToWorld(lane[2]));
            Assert.AreEqual(lane[2], PreviewEnd());
            CollectionAssert.Contains(moves.PreviewPath, corner);
            Assert.GreaterOrEqual(moves.CurrentArea.GetDistance(lane[2]), direct);

            // Échap le retire sans ouvrir le menu pause.
            Press(Key.Escape);
            yield return Frames();
            Press();
            yield return Frames();
            Assert.AreEqual(0, moves.Waypoints.Count);
            Assert.IsFalse(Object.FindAnyObjectByType<PauseMenuHud>().IsOpen, "Échap a déjà servi");
            Assert.IsNull(GameObject.Find("Waypoint_1"));
            Assert.AreEqual(direct, moves.CurrentArea.GetDistance(lane[2]));

            // Le même clic sur le dernier point le retire aussi ; puis le détour est fait pour de vrai.
            yield return PointAt(grid.GridToWorld(corner));
            yield return ShiftRightClick();
            Assert.AreEqual(1, moves.Waypoints.Count);
            yield return ShiftRightClick();
            Assert.AreEqual(0, moves.Waypoints.Count);
            yield return ShiftRightClick();
            yield return PointAt(grid.GridToWorld(lane[2]));
            var crossed = new List<GridPosition>();
            soldier.GetComponent<UnitMovement>().CellReached += (movement, cell) => crossed.Add(cell);
            yield return RightClick();
            yield return WaitUntil(() => !moves.IsAnyUnitMoving && soldier.GridPosition == lane[2], "le soldat n'est pas arrivé");
            CollectionAssert.Contains(crossed, corner);
            yield return Frames();
            Assert.AreEqual(0, moves.Waypoints.Count, "un nouveau trajet se choisit à neuf");
        }
    }
}
