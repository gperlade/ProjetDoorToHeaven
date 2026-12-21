using System.Collections.Generic;
using DoorToHeaven.Grid;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Tests de la recherche de chemin et de l'occupation des cases, sur de petites grilles
    /// construites à la main (sans scène).
    ///
    /// Les grilles s'écrivent comme les plans de cartes : la première ligne est le nord.
    ///   '0' à '3' = niveau de la case (1 m par niveau)
    ///   'r'       = rampe (surface à 0,5 m, entre le niveau 0 et le niveau 1)
    ///   '#'       = obstacle
    ///   'O'       = case occupée par un autre soldat
    /// </summary>
    public sealed class GridPathfinderTests
    {
        private const float MaxStepHeight = 0.6f;

        private sealed class TestOccupant : IGridOccupant
        {
            public string OccupantName => "Test";
        }

        private static TacticalGrid BuildGrid(params string[] rows)
        {
            int depth = rows.Length;
            int width = rows[0].Length;
            var grid = new TacticalGrid(width, depth, 1f, Vector3.zero, MaxStepHeight);
            var occupant = new TestOccupant();

            for (int row = 0; row < depth; row++)
            {
                int z = depth - 1 - row;
                for (int x = 0; x < width; x++)
                {
                    char symbol = rows[row][x];
                    float height = symbol == 'r' ? 0.5f : char.IsDigit(symbol) ? symbol - '0' : 0f;
                    var position = new GridPosition(x, z);
                    grid.SetCell(new GridCell(position, true, height, symbol == '#'));
                    if (symbol == 'O')
                    {
                        grid.SetOccupant(position, occupant);
                    }
                }
            }
            return grid;
        }

        private static ReachableArea Compute(TacticalGrid grid, int originX, int originZ, int stepsPerAction, int actions)
        {
            return new GridPathfinder().ComputeReachableArea(grid, new GridPosition(originX, originZ), stepsPerAction, actions);
        }

        [Test]
        public void FlatGround_ReachesEveryCellWithinRange_WithoutDiagonals()
        {
            TacticalGrid grid = BuildGrid(
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000000000000",
                "000000000000000");

            ReachableArea area = Compute(grid, 7, 7, 7, 1);

            // Cases à 7 pas au plus (distance "en ville", sans diagonale) : 2 × 7 × 8 = 112, départ exclu.
            Assert.AreEqual(112, area.ReachableCells.Count);
            Assert.AreEqual(7, area.GetDistance(new GridPosition(14, 7)));
            Assert.AreEqual(7, area.GetDistance(new GridPosition(10, 11)));
            Assert.IsFalse(area.IsReachable(new GridPosition(11, 11)), "4 + 4 = 8 pas : hors de portée");
        }

        [Test]
        public void ActionCost_IsOneUpToRange_ThenTwoUpToDoubleRange()
        {
            TacticalGrid grid = BuildGrid("0000000000000000");

            ReachableArea area = Compute(grid, 0, 0, 7, 2);

            Assert.AreEqual(1, area.GetActionCost(new GridPosition(1, 0)));
            Assert.AreEqual(1, area.GetActionCost(new GridPosition(7, 0)));
            Assert.AreEqual(2, area.GetActionCost(new GridPosition(8, 0)));
            Assert.AreEqual(2, area.GetActionCost(new GridPosition(14, 0)));
            Assert.IsFalse(area.IsReachable(new GridPosition(15, 0)));
            Assert.AreEqual(0, area.GetActionCost(new GridPosition(15, 0)));
        }

        [Test]
        public void OneAction_OnlyReachesFirstRange()
        {
            TacticalGrid grid = BuildGrid("0000000000000000");

            ReachableArea area = Compute(grid, 0, 0, 7, 1);

            Assert.IsTrue(area.IsReachable(new GridPosition(7, 0)));
            Assert.IsFalse(area.IsReachable(new GridPosition(8, 0)));
        }

        [Test]
        public void Cliff_BlocksPassage()
        {
            TacticalGrid grid = BuildGrid(
                "0010",
                "0010",
                "0010");

            ReachableArea area = Compute(grid, 0, 0, 7, 2);

            for (int z = 0; z < 3; z++)
            {
                Assert.IsFalse(area.IsReachable(new GridPosition(2, z)), "falaise de 1 m");
                Assert.IsFalse(area.IsReachable(new GridPosition(3, z)), "derrière la falaise");
            }
        }

        [Test]
        public void Ramp_AllowsClimbingOneLevel()
        {
            TacticalGrid grid = BuildGrid("0r11");

            ReachableArea area = Compute(grid, 0, 0, 7, 1);

            Assert.AreEqual(1, area.GetDistance(new GridPosition(1, 0)));
            Assert.AreEqual(2, area.GetDistance(new GridPosition(2, 0)));
            Assert.AreEqual(3, area.GetDistance(new GridPosition(3, 0)));
        }

        [Test]
        public void Obstacle_BlocksItsCell()
        {
            TacticalGrid grid = BuildGrid("0#0");

            ReachableArea area = Compute(grid, 0, 0, 7, 2);

            Assert.IsFalse(area.IsReachable(new GridPosition(1, 0)));
            Assert.IsFalse(area.IsReachable(new GridPosition(2, 0)));
        }

        [Test]
        public void OccupiedCell_CannotBeCrossedNorReached()
        {
            TacticalGrid grid = BuildGrid("0O0");

            ReachableArea area = Compute(grid, 0, 0, 7, 2);

            Assert.IsFalse(area.IsReachable(new GridPosition(1, 0)));
            Assert.IsFalse(area.IsReachable(new GridPosition(2, 0)));
        }

        [Test]
        public void Origin_IsNotADestination()
        {
            TacticalGrid grid = BuildGrid("000");

            ReachableArea area = Compute(grid, 1, 0, 7, 1);

            Assert.AreEqual(0, area.GetDistance(new GridPosition(1, 0)));
            Assert.IsFalse(area.IsReachable(new GridPosition(1, 0)));
        }

        [Test]
        public void Path_GoesAroundObstacles_AndEveryStepIsValid()
        {
            TacticalGrid grid = BuildGrid(
                "00000",
                "0###0",
                "00000");
            var path = new List<GridPosition>();

            ReachableArea area = Compute(grid, 0, 1, 7, 2);
            bool found = area.TryGetPath(new GridPosition(4, 1), path);

            Assert.IsTrue(found);
            Assert.AreEqual(new GridPosition(0, 1), path[0], "le chemin commence sur la case de départ");
            Assert.AreEqual(new GridPosition(4, 1), path[path.Count - 1], "le chemin finit sur la destination");
            Assert.AreEqual(area.GetDistance(new GridPosition(4, 1)) + 1, path.Count, "chemin le plus court");
            Assert.AreEqual(6, area.GetDistance(new GridPosition(4, 1)), "contournement par le haut ou par le bas");
            for (int i = 1; i < path.Count; i++)
            {
                Assert.IsTrue(grid.CanMoveBetween(path[i - 1], path[i]), $"pas {path[i - 1]} -> {path[i]}");
            }
        }

        [Test]
        public void Path_ToUnreachableCell_IsEmpty()
        {
            TacticalGrid grid = BuildGrid("0#0");
            var path = new List<GridPosition> { new GridPosition(9, 9) };

            ReachableArea area = Compute(grid, 0, 0, 7, 2);

            Assert.IsFalse(area.TryGetPath(new GridPosition(2, 0), path));
            Assert.AreEqual(0, path.Count);
        }

        [Test]
        public void ReusedArea_IsFullyResetBetweenComputations()
        {
            TacticalGrid grid = BuildGrid("00000");
            var pathfinder = new GridPathfinder();

            ReachableArea area = pathfinder.ComputeReachableArea(grid, new GridPosition(0, 0), 7, 1);
            pathfinder.ComputeReachableArea(grid, new GridPosition(4, 0), 1, 1, area);

            Assert.AreEqual(1, area.ReachableCells.Count);
            Assert.IsTrue(area.IsReachable(new GridPosition(3, 0)));
            Assert.IsFalse(area.IsReachable(new GridPosition(1, 0)), "reste de l'ancien calcul");
        }

        [Test]
        public void Occupancy_RefusesSecondOccupant_AndOnlyOwnerCanClear()
        {
            TacticalGrid grid = BuildGrid("00");
            var first = new TestOccupant();
            var second = new TestOccupant();
            var cell = new GridPosition(0, 0);

            Assert.IsTrue(grid.SetOccupant(cell, first));
            Assert.IsFalse(grid.SetOccupant(cell, second), "case déjà prise");

            grid.ClearOccupant(cell, second);
            Assert.IsTrue(grid.IsOccupied(cell), "un autre occupant ne peut pas libérer la case");

            grid.ClearOccupant(cell, first);
            Assert.IsFalse(grid.IsOccupied(cell));
        }

        [Test]
        public void Occupancy_RefusesObstacleCell()
        {
            TacticalGrid grid = BuildGrid("#");

            Assert.IsFalse(grid.SetOccupant(new GridPosition(0, 0), new TestOccupant()));
        }
    }
}
