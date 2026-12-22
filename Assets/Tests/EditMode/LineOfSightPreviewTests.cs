using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Ligne de vue depuis une case de destination (aperçu des lignes de vue pendant un déplacement) :
    /// même règle que le tir (portée de l'arme, rayons arrêtés par les obstacles).
    /// </summary>
    public sealed class LineOfSightPreviewTests
    {
        private const int DefaultLayerMask = 1; // calque "Default", celui du mur de test
        private GameObject wall;

        [TearDown]
        public void TearDown()
        {
            if (wall != null)
            {
                Object.DestroyImmediate(wall);
            }
        }

        /// <summary>Grille plate de 30 × 3 cases de 1 m, sans obstacle.</summary>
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
        public void CanSeeFrom_UsesTheWeaponRange()
        {
            TacticalGrid grid = BuildFlatGrid();
            var from = new GridPosition(0, 1);

            Assert.IsTrue(TargetFinder.CanSeeFrom(grid, from, new GridPosition(20, 1), 20f, 0), "20 cases comprises.");
            Assert.IsFalse(TargetFinder.CanSeeFrom(grid, from, new GridPosition(21, 1), 20f, 0), "Au-delà de la portée.");
            Assert.IsFalse(TargetFinder.CanSeeFrom(grid, from, new GridPosition(13, 1), 12f, 0), "Arme de poing : 12 cases.");
        }

        [Test]
        public void CanSeeFrom_WallBlocksTheView()
        {
            TacticalGrid grid = BuildFlatGrid();
            var from = new GridPosition(0, 1);
            var target = new GridPosition(6, 1);
            Assert.IsTrue(TargetFinder.CanSeeFrom(grid, from, target, 20f, DefaultLayerMask), "Sans mur : vue dégagée.");

            // Mur haut et large entre les deux cases : aucun des 9 rayons ne passe.
            wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = grid.GridToWorld(new GridPosition(3, 1)) + Vector3.up * 2f;
            wall.transform.localScale = new Vector3(0.5f, 4f, 3f);
            Physics.SyncTransforms();

            Assert.IsFalse(TargetFinder.CanSeeFrom(grid, from, target, 20f, DefaultLayerMask));
            Assert.IsTrue(TargetFinder.CanSeeFrom(grid, from, target, 20f, 0), "Calque non bloquant : le mur ne compte pas.");
        }
    }
}
