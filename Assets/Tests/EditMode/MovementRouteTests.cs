using System.Collections.Generic;
using DoorToHeaven.Grid;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Points de passage (étape 130) : le trajet passe par eux, et leurs pas comptent dans la distance.</summary>
    public sealed class MovementRouteTests
    {
        private const int StepsPerAction = 4;

        private TacticalGrid grid;
        private GridPathfinder pathfinder;
        private ReachableArea area;
        private MovementRoute route;
        private static readonly GridPosition Start = new GridPosition(5, 5);

        [SetUp]
        public void CreateGrid()
        {
            grid = new TacticalGrid(12, 12, 1f, Vector3.zero, 0.6f);
            for (int x = 0; x < 12; x++)
            {
                for (int z = 0; z < 12; z++)
                {
                    grid.SetCell(new GridCell(new GridPosition(x, z), true, 0f, false));
                }
            }
            pathfinder = new GridPathfinder();
            area = new ReachableArea();
            route = new MovementRoute();
            Compute();
        }

        private void Compute()
        {
            pathfinder.ComputeReachableArea(grid, route.IsEmpty ? Start : route.End, StepsPerAction, 2, area, false, route.Steps);
        }

        private void Add(int x, int z)
        {
            Assert.IsTrue(route.TryAdd(area, new GridPosition(x, z)), $"point ({x}, {z})");
            Compute();
        }

        [Test]
        public void ThePath_GoesThroughEveryPoint_WithoutRepeatingACell()
        {
            Add(5, 7);
            Add(7, 7);
            Assert.AreEqual(4, route.Steps);
            var path = new List<GridPosition>();
            Assert.IsTrue(route.TryGetPath(area, new GridPosition(7, 5), path));
            Assert.AreEqual(Start, path[0]);
            Assert.AreEqual(new GridPosition(7, 5), path[path.Count - 1]);
            Assert.AreEqual(7, path.Count);
            Assert.AreEqual(2, path.IndexOf(new GridPosition(5, 7)));
            Assert.AreEqual(4, path.IndexOf(new GridPosition(7, 7)));
            for (int i = 1; i < path.Count; i++)
            {
                Assert.AreEqual(1, System.Math.Abs(path[i].X - path[i - 1].X) + System.Math.Abs(path[i].Z - path[i - 1].Z), "pas de saut");
            }
        }

        [Test]
        public void TheDetour_CostsItsSteps()
        {
            var near = new GridPosition(7, 5);
            Assert.AreEqual(1, area.GetActionCost(near));
            Add(5, 7);
            Assert.AreEqual(6, area.GetDistance(near));
            Assert.AreEqual(2, area.GetActionCost(near), "le détour passe en zone jaune");
            Assert.AreEqual(1, area.GetActionCost(route.End), "on peut s'arrêter sur le point");
            CollectionAssert.Contains(area.ReachableCells, route.End);
            Assert.IsFalse(area.IsReachable(new GridPosition(5, 0)), "2 pas déjà faits, 7 à refaire : hors d'atteinte");
        }

        [Test]
        public void Points_AreRemovedOneByOne_AndLimited()
        {
            Add(5, 6);
            Add(6, 6);
            Assert.IsTrue(route.RemoveLast());
            Assert.AreEqual(1, route.Steps);
            Assert.AreEqual(new GridPosition(5, 6), route.End);
            Assert.IsTrue(route.RemoveLast());
            Assert.IsTrue(route.IsEmpty);
            Assert.AreEqual(0, route.Steps);
            Assert.IsFalse(route.RemoveLast());
            Compute();

            for (int i = 0; i < MovementRoute.MaxPoints; i++)
            {
                Add(5, i % 2 == 0 ? 6 : 7);
            }
            Assert.IsFalse(route.TryAdd(area, new GridPosition(6, 6)), "assez de points");
            route.Clear();
            Assert.AreEqual(0, route.Steps);
        }

        [Test]
        public void OutOfReach_KeepsTheRouteAlreadyChosen()
        {
            var path = new List<GridPosition>();
            Assert.IsFalse(route.TryGetPath(area, new GridPosition(-1, -1), path));
            Assert.IsEmpty(path);
            Assert.IsFalse(route.TryAdd(area, Start), "la case du soldat");
            Add(5, 7);
            Assert.IsFalse(route.TryGetPath(area, new GridPosition(-1, -1), path));
            Assert.AreEqual(3, path.Count);
            Assert.IsTrue(route.TryGetPath(area, route.End, path), "s'arrêter sur le point");
            Assert.AreEqual(3, path.Count);
        }
    }
}
