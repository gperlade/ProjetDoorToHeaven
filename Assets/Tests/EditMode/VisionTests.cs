using System.Collections.Generic;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Brouillard de guerre (GameDesign, section « Brouillard de guerre ») : vision partagée et gardes cachés.</summary>
    public sealed class VisionTests
    {
        private GameObject guardObject;

        [TearDown]
        public void TearDown()
        {
            if (guardObject != null)
            {
                Object.DestroyImmediate(guardObject);
            }
        }

        private static TacticalGrid BuildFlatGrid()
        {
            var grid = new TacticalGrid(30, 3, 1f, Vector3.zero, 0.6f);
            for (int x = 0; x < 30; x++)
            {
                for (int z = 0; z < 3; z++)
                {
                    grid.SetCell(new GridCell(new GridPosition(x, z), true, 0f, false, CoverLevel.None));
                }
            }
            return grid;
        }

        [Test]
        public void SharedVision_OneSoldierIsEnough()
        {
            TacticalGrid grid = BuildFlatGrid();
            var guard = new GridPosition(25, 1);
            var farSoldier = new List<GridPosition> { new GridPosition(0, 1) };              // 25 cases : trop loin
            var squad = new List<GridPosition> { new GridPosition(0, 1), new GridPosition(6, 1) }; // le second est à 19 cases

            Assert.IsFalse(VisionRules.IsCellSeenByAny(grid, farSoldier, guard, VisionRules.DefaultVisionRangeInCells, 0));
            Assert.IsTrue(VisionRules.IsCellSeenByAny(grid, squad, guard, VisionRules.DefaultVisionRangeInCells, 0));
            Assert.IsFalse(VisionRules.IsCellSeenByAny(grid, new List<GridPosition>(), guard, 20f, 0), "Plus aucun soldat : rien n'est vu.");
        }

        [Test]
        public void SeenCells_RangeAndChanges()
        {
            TacticalGrid grid = BuildFlatGrid();
            var seen = new bool[grid.Width * grid.Depth];
            var scratch = new bool[seen.Length];
            var squad = new List<GridPosition> { new GridPosition(0, 1) };

            Assert.IsTrue(VisionRules.ComputeSeenCells(grid, squad, 20f, 0, seen, scratch), "Premier calcul : changement.");
            Assert.IsTrue(seen[VisionRules.GetCellIndex(grid, new GridPosition(20, 1))], "20 cases comprises.");
            Assert.IsFalse(seen[VisionRules.GetCellIndex(grid, new GridPosition(21, 1))], "Au-delà : brouillard.");
            Assert.IsFalse(VisionRules.ComputeSeenCells(grid, squad, 20f, 0, seen, scratch), "Même situation : aucun changement.");

            squad[0] = new GridPosition(9, 1);
            Assert.IsTrue(VisionRules.ComputeSeenCells(grid, squad, 20f, 0, seen, scratch));
            Assert.IsTrue(seen[VisionRules.GetCellIndex(grid, new GridPosition(29, 1))]);

            squad.Clear();
            VisionRules.ComputeSeenCells(grid, squad, 20f, 0, seen, scratch);
            Assert.IsFalse(seen[VisionRules.GetCellIndex(grid, new GridPosition(9, 1))], "Plus aucun soldat : tout est dans le brouillard.");
        }

        [Test]
        public void SeenCells_CellWithoutGroundIsNeverSeen()
        {
            TacticalGrid grid = BuildFlatGrid();
            grid.SetCell(new GridCell(new GridPosition(3, 1), false, 0f, false, CoverLevel.None));
            var seen = new bool[grid.Width * grid.Depth];

            VisionRules.ComputeSeenCells(grid, new List<GridPosition> { new GridPosition(0, 1) }, 20f, 0, seen, new bool[seen.Length]);

            Assert.IsFalse(seen[VisionRules.GetCellIndex(grid, new GridPosition(3, 1))], "Pas de sol : pas de voile non plus (rien à afficher).");
            Assert.IsTrue(seen[VisionRules.GetCellIndex(grid, new GridPosition(4, 1))]);
        }

        [Test]
        public void VisionRange_Is20Cells()
        {
            Assert.AreEqual(20f, VisionRules.DefaultVisionRangeInCells);
        }

        [Test]
        public void UnitVisibility_HidesRenderersAndNotifies()
        {
            guardObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            guardObject.AddComponent<Unit>();
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube); // comme un segment de la barre de vie
            bar.transform.SetParent(guardObject.transform, false);
            UnitVisibility visibility = guardObject.AddComponent<UnitVisibility>();
            int notifications = 0;
            visibility.VisibilityChanged += changed => notifications++;

            Assert.IsTrue(visibility.IsVisible, "Visible tant que la vision n'a rien calculé.");
            visibility.SetVisible(false);
            Assert.IsFalse(visibility.IsVisible);
            Assert.IsFalse(guardObject.GetComponent<Renderer>().enabled);
            Assert.IsFalse(bar.GetComponent<Renderer>().enabled);
            Assert.IsFalse(UnitVisibility.IsVisibleToPlayer(guardObject.transform));

            visibility.SetVisible(false);
            Assert.AreEqual(1, notifications, "Pas de nouvelle notification sans changement.");

            visibility.SetVisible(true);
            Assert.IsTrue(bar.GetComponent<Renderer>().enabled);
            Assert.AreEqual(2, notifications);
        }

        [Test]
        public void Soldiers_AreAlwaysVisible()
        {
            guardObject = new GameObject("Soldier");
            Unit soldier = guardObject.AddComponent<Unit>();

            Assert.IsTrue(UnitVisibility.IsVisibleToPlayer(soldier), "Sans UnitVisibility : toujours visible.");
            Assert.IsFalse(UnitVisibility.IsVisibleToPlayer(null));
        }
    }
}
