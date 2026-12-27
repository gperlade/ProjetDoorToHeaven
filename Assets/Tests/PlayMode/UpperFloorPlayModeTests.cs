using System.Collections;
using System.Linq;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Combat;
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
    /// <summary>Maisons à étage (étape 146), dans une vraie mission : la trappe, les deux échelles, et l'étage affiché selon le soldat et la souris.</summary>
    public sealed class UpperFloorPlayModeTests : PointerPlayModeTestBase
    {
        private MapStructure house;
        private RoofSection floor;

        [TearDown]
        public void RestoreSite()
        {
            MissionMapBuilder.SiteOverrideForTests = null;
        }

        private IEnumerator StartInVillage()
        {
            MissionMapBuilder.SiteOverrideForTests = SiteKind.Village;
            yield return StartMission(MissionType.Elimination, 5150, 1, plan => plan.upperFloors = 100);
            RemoveEnemies(1);
            Object.FindAnyObjectByType<CameraController>().enabled = false;
            view = Camera.main;
            moves = Object.FindAnyObjectByType<UnitMoveController>();
            Assert.Greater(builder.UpperFloorCount, 0);
            house = builder.Layout.Structures.First(structure => structure.HasUpperFloor);
            floor = RoofSection.ActiveRoofs.Single(roof => roof.Above != null && roof.Footprint.position == house.Area.position);
        }

        private static GridPosition Cell(Vector2Int cell, int level) => new GridPosition(cell.x, cell.y, level);

        private GridPosition FreeUpperCell()
        {
            foreach (Vector2Int cell in house.Area.allPositionsWithin)
            {
                var position = Cell(cell, 1);
                if (cell != house.HatchTop && cell != house.LadderTop && grid.TryGetCell(position, out GridCell found) && found.IsWalkable && !found.IsOccupied)
                {
                    return position;
                }
            }
            Assert.Fail("aucune case libre à l'étage");
            return default;
        }

        [UnityTest]
        public IEnumerator ASoldier_ClimbsThroughTheHatch_AndTheViewFollows()
        {
            yield return StartInVillage();
            foreach (MapStructure structure in builder.Layout.Structures.Where(structure => structure.HasUpperFloor))
            {
                Assert.IsTrue(grid.AreLinked(Cell(structure.LadderCell, 0), Cell(structure.LadderTop, 1)), "échelle du dehors");
                Assert.IsTrue(grid.AreLinked(Cell(structure.HatchCell, 0), Cell(structure.HatchTop, 1)), "échelle de la trappe");
                foreach (Vector2Int cell in structure.Area.allPositionsWithin)
                {
                    Assert.AreEqual(structure.HasUpperCell(cell.x, cell.y), grid.HasUpperLevel(cell.x, cell.y), cell.ToString());
                }
                foreach (Vector2Int crate in structure.UpperCrates)
                {
                    Assert.IsTrue(grid.GetCell(Cell(crate, 1)).HasObstacle, "caisse de l'étage");
                }
            }

            // 1. Personne dedans, la souris ailleurs : la maison est fermée ou s'efface ; un soldat au rez-de-chaussée la fait s'ouvrir jusqu'au sol.
            Unit soldier = SquadUnits()[0];
            selection.Select(soldier);
            Assert.IsTrue(soldier.PlaceAt(Cell(house.HatchCell, 0)));
            soldier.GetComponent<UnitActionPoints>().Refill();
            yield return RefreshArea(soldier);
            yield return Frames();
            Assert.IsTrue(floor.IsHidden, "rez-de-chaussée");
            Assert.IsTrue(floor.Above.IsHidden);
            Assert.IsTrue(WallSection.ActiveWalls.Where(wall => wall.IsUpper && floor.transform == wall.transform.parent).All(wall => wall.IsFloorHidden));

            // 2. Il monte par la trappe : on voit l'étage, et le toit reste effacé.
            GridPosition target = FreeUpperCell();
            Assert.IsTrue(moves.CurrentArea.IsReachable(target), "l'étage est accessible ce tour-ci");
            var path = new System.Collections.Generic.List<GridPosition>();
            Assert.IsTrue(moves.CurrentArea.TryGetPath(target, path));
            Assert.IsTrue(soldier.GetComponent<UnitMovement>().StartMove(path));
            yield return WaitUntil(() => !moves.IsAnyUnitMoving && soldier.GridPosition.Level == 1, "le soldat n'est pas monté");
            Assert.AreEqual(target, soldier.GridPosition);
            Assert.AreEqual(grid.GridToWorld(target).y, soldier.transform.position.y, 0.05f);
            yield return Frames();
            Assert.IsFalse(floor.IsHidden, "étage");
            Assert.IsTrue(floor.Above.IsHidden);
            Assert.IsTrue(RoofSection.IsSheltered(soldier.GridPosition), "l'étage a un toit");
            Assert.IsFalse(RoofSection.IsCellHidden(soldier.GridPosition), "sans le toit, on voit l'étage");
        }

        [UnityTest]
        public IEnumerator AnExplosion_StaysOnItsFloor()
        {
            yield return StartInVillage();
            Health upstairs = Prepare(SquadUnits()[0]), downstairs = Prepare(SquadUnits()[1]);
            GridPosition top = FreeUpperCell();
            Assert.IsTrue(SquadUnits()[0].PlaceAt(top));
            GridPosition below = Cell(house.HatchCell, 0);
            Assert.IsTrue(SquadUnits()[1].PlaceAt(below));
            var explosives = Object.FindAnyObjectByType<GrenadeThrower>();
            explosives.Detonate(null, below, 8, 10); // assez large pour toute la maison, et assez fort pour une armure
            Assert.Less(downstairs.Current, 30);
            Assert.AreEqual(30, upstairs.Current, "le plancher arrête l'explosion");
            int left = downstairs.Current;
            explosives.Detonate(null, top, 8, 10);
            Assert.Less(upstairs.Current, 30);
            Assert.AreEqual(left, downstairs.Current, "dans l'autre sens aussi");
        }

        private static Health Prepare(Unit unit)
        {
            var health = unit.GetComponent<Health>();
            health.SetMaxHealth(30);
            return health;
        }

        [UnityTest]
        public IEnumerator TheMouse_ShowsTheNearestFloor_AndAltTheOther()
        {
            yield return StartInVillage();
            Unit soldier = SquadUnits()[0];
            selection.Select(soldier);
            Assert.IsTrue(soldier.PlaceAt(Cell(house.LadderCell, 0))); // au pied de l'échelle du dehors : l'étage est le plus proche
            soldier.GetComponent<UnitActionPoints>().Refill();
            yield return RefreshArea(soldier);
            GridPosition upstairs = FreeUpperCell();
            yield return PointAt(grid.GridToWorld(upstairs));
            Assert.IsFalse(floor.IsHidden, "l'étage reste sous la souris");
            Assert.IsTrue(floor.Above.IsHidden, "sans son toit");
            Assert.AreEqual(upstairs, PreviewEnd());
            var controller = Object.FindAnyObjectByType<RoofVisibilityController>();
            var hint = GameObject.Find("FloorHint").GetComponent<UnityEngine.UI.Text>();
            Assert.AreEqual(controller.HasFloorChoice, hint.enabled);
            if (hint.enabled)
            {
                Assert.AreEqual(FloorHintHud.UpperFloorText, hint.text);
            }
            Press(Key.LeftAlt);
            yield return Frames();
            Assert.IsTrue(floor.IsHidden, "Alt gauche : le rez-de-chaussée");
            Press();
            yield return Frames();
            Assert.IsFalse(floor.IsHidden);
        }
    }
}
