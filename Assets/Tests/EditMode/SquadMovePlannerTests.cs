using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Déplacement de groupe (étape 136) : la place de chacun autour de la case visée.</summary>
    public sealed class SquadMovePlannerTests
    {
        private const int Size = 20;
        private const int Steps = 4;

        private TacticalGrid grid;
        private SquadMovePlanner planner;

        [SetUp]
        public void CreateGrid()
        {
            grid = new TacticalGrid(Size, Size, 1f, Vector3.zero, 0.6f);
            for (int x = 0; x < Size; x++)
            {
                for (int z = 0; z < Size; z++)
                {
                    grid.SetCell(new GridCell(new GridPosition(x, z), true, 0f, false));
                }
            }
            planner = new SquadMovePlanner();
            planner.Clear(grid);
        }

        private void Add(int x, int z, int actions = 2) => planner.Add(null, new GridPosition(x, z), Steps, actions, false);

        private static int Distance(GridPosition a, GridPosition b) => Mathf.Abs(a.X - b.X) + Mathf.Abs(a.Z - b.Z);

        [Test]
        public void Everyone_GathersAroundTheTarget_OnDifferentCells()
        {
            Add(5, 5);
            Add(6, 5);
            Add(5, 6);
            Add(6, 6);
            var target = new GridPosition(9, 6);
            Assert.AreEqual(4, planner.Plan(target));
            List<GridPosition> cells = planner.Members.Select(member => member.Destination).ToList();
            Assert.AreEqual(4, cells.Distinct().Count());
            CollectionAssert.Contains(cells, target);
            foreach (GridPosition cell in cells)
            {
                Assert.LessOrEqual(Distance(cell, target), 3, cell.ToString());
            }
            Assert.IsTrue(planner.Members.All(member => member.ActionCost == 1), "un seul point suffit pour être tout près");
        }

        [Test]
        public void FarTarget_UsesBothActions_AndASinglePointGoesHalfway()
        {
            Add(1, 5);
            Add(1, 8, 1);
            var target = new GridPosition(18, 6);
            Assert.AreEqual(2, planner.Plan(target));
            Assert.AreEqual(2, planner.Members[0].ActionCost);
            Assert.AreEqual(Distance(new GridPosition(1, 5), target) - 2 * Steps, Distance(planner.Members[0].Destination, target));
            Assert.AreEqual(1, planner.Members[1].ActionCost);
            Assert.AreEqual(Distance(new GridPosition(1, 8), target) - Steps, Distance(planner.Members[1].Destination, target));
        }

        [Test]
        public void TheOnesAlreadyThere_Stay_AndTheOthersKeepTheirDistance()
        {
            var target = new GridPosition(10, 10);
            Add(10, 10);
            Add(6, 10);
            Assert.AreEqual(1, planner.Plan(target));
            Assert.IsFalse(planner.Members[0].HasOrder);

            planner.Clear(grid);
            planner.AddStanding(target);
            Add(6, 10);
            Assert.AreEqual(1, planner.Plan(target));
            Assert.AreSame(planner.Members[0], planner.First);
        }

        [Test]
        public void Nobody_WalksTowardsAWall_OrOutsideTheMap()
        {
            grid.SetCell(new GridCell(new GridPosition(8, 8), true, 0f, true));
            Add(5, 5);
            Assert.AreEqual(0, planner.Plan(new GridPosition(8, 8)));
            Assert.AreEqual(0, planner.Plan(new GridPosition(-1, 3)));
            Assert.IsNull(planner.First);
        }

        [Test]
        public void ACellBehindCover_IsPreferred()
        {
            grid.SetCell(new GridCell(new GridPosition(11, 9), true, 0f, true));
            Add(7, 10);
            planner.Plan(new GridPosition(10, 10));
            GridPosition cell = planner.Members[0].Destination;
            Assert.IsTrue(DoorToHeaven.Combat.CoverEvaluator.HasAnyCover(grid, cell), cell.ToString());
            Assert.LessOrEqual(Distance(cell, new GridPosition(10, 10)), 2);
        }
    }
}
