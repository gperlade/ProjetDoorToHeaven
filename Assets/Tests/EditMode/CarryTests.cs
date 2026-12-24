using DoorToHeaven.Grid;
using DoorToHeaven.Objectives;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Porter un soldat à terre (étape 45) : choix de la case où il est posé, ou tombe avec son porteur.</summary>
    public sealed class CarryTests
    {
        [Test]
        public void PutDown_PrefersASide_AndSkipsTakenCells()
        {
            TacticalGrid grid = CreateGrid(5);
            var carrier = new GridPosition(2, 2);
            Assert.IsTrue(CarryRules.TryFindPutDownCell(grid, carrier, out GridPosition cell));
            Assert.AreEqual(1, Mathf.Abs(cell.X - 2) + Mathf.Abs(cell.Z - 2), "un côté avant une diagonale");

            Block(grid, new GridPosition(1, 2));
            Block(grid, new GridPosition(3, 2));
            Block(grid, new GridPosition(2, 1));
            Assert.IsTrue(CarryRules.TryFindPutDownCell(grid, carrier, out cell));
            Assert.AreEqual(new GridPosition(2, 3), cell);
        }

        [Test]
        public void Drop_GoesFurther_WhenEverythingAroundIsTaken()
        {
            TacticalGrid grid = CreateGrid(7);
            var carrier = new GridPosition(3, 3);
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    Block(grid, new GridPosition(3 + dx, 3 + dz));
                }
            }
            Assert.IsFalse(CarryRules.TryFindPutDownCell(grid, carrier, out _));
            Assert.IsTrue(CarryRules.TryFindDropCell(grid, carrier, out GridPosition cell));
            Assert.AreEqual(2, Mathf.Max(Mathf.Abs(cell.X - 3), Mathf.Abs(cell.Z - 3)));
        }

        [Test]
        public void Drop_FailsWithoutCrashing_OnAFullGrid()
        {
            TacticalGrid grid = CreateGrid(2);
            for (int i = 0; i < 4; i++)
            {
                Block(grid, new GridPosition(i % 2, i / 2));
            }
            Assert.IsFalse(CarryRules.TryFindDropCell(grid, new GridPosition(0, 0), out _));
        }

        private static void Block(TacticalGrid grid, GridPosition position)
        {
            grid.SetCell(new GridCell(position, true, 0f, true));
        }

        private static TacticalGrid CreateGrid(int size)
        {
            var grid = new TacticalGrid(size, size, 1f, Vector3.zero, 0.6f);
            for (int i = 0; i < size * size; i++)
            {
                grid.SetCell(new GridCell(new GridPosition(i % size, i / size), true, 0f, false));
            }
            return grid;
        }
    }
}
