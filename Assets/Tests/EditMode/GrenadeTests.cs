using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Grenades (GameDesign, section « Arsenal ») : zone, portée, cases visées, nombre de grenades.</summary>
    public sealed class GrenadeTests
    {
        /// <summary>Grille plate de width × depth cases de 1 m, toutes avec du sol, sauf celles de noGround.</summary>
        private static TacticalGrid BuildFlatGrid(int width, int depth, params GridPosition[] noGround)
        {
            var grid = new TacticalGrid(width, depth, 1f, Vector3.zero, 0.6f);
            var holes = new HashSet<GridPosition>(noGround);
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    var position = new GridPosition(x, z);
                    grid.SetCell(new GridCell(position, !holes.Contains(position), 0f, false));
                }
            }
            return grid;
        }

        [Test]
        public void GrenadeData_DefaultsMatchTheValidatedRules()
        {
            var data = ScriptableObject.CreateInstance<GrenadeData>();
            try
            {
                Assert.AreEqual(3, data.Damage, "3 dégâts.");
                Assert.AreEqual(1, data.BlastRadius, "Carré de 3 × 3 cases.");
                Assert.AreEqual(10f, data.ThrowRange, "Portée de 10 cases.");
                Assert.AreEqual(1, data.GrenadesPerUnit, "1 grenade par personnage.");
            }
            finally
            {
                Object.DestroyImmediate(data);
            }
        }

        [Test]
        public void Blast_IsASquareOfThreeByThreeCells()
        {
            var center = new GridPosition(5, 5);

            Assert.IsTrue(GrenadeRules.IsInBlast(center, 1, center));
            Assert.IsTrue(GrenadeRules.IsInBlast(center, 1, new GridPosition(4, 4)), "Coin.");
            Assert.IsTrue(GrenadeRules.IsInBlast(center, 1, new GridPosition(6, 5)), "Côté.");
            Assert.IsFalse(GrenadeRules.IsInBlast(center, 1, new GridPosition(7, 5)), "Deux cases plus loin.");
            Assert.IsFalse(GrenadeRules.IsInBlast(center, 1, new GridPosition(4, 7)));
            Assert.IsFalse(GrenadeRules.IsInBlast(center, 1, new GridPosition(5, 5, 1)), "Le plancher arrête l'explosion.");
            Assert.IsTrue(GrenadeRules.IsInSquare(center, 1, new GridPosition(4, 5, 1)), "Une balise voit à travers.");
        }

        [Test]
        public void BlastCells_StayInsideTheGrid()
        {
            TacticalGrid grid = BuildFlatGrid(5, 5);
            var cells = new List<GridPosition>();

            GrenadeRules.GetBlastCells(grid, new GridPosition(2, 2), 1, cells);
            Assert.AreEqual(9, cells.Count, "Au milieu : 9 cases.");

            GrenadeRules.GetBlastCells(grid, new GridPosition(0, 0), 1, cells);
            Assert.AreEqual(4, cells.Count, "Dans un coin : 4 cases seulement.");

            var upstairs = new GridPosition(2, 2, 1);
            grid.SetCell(new GridCell(upstairs, true, 3f, false));
            GrenadeRules.GetBlastCells(grid, new GridPosition(2, 2), 1, cells);
            CollectionAssert.DoesNotContain(cells, upstairs);
            GrenadeRules.GetBlastCells(grid, upstairs, 1, cells);
            CollectionAssert.AreEqual(new[] { upstairs }, cells);
            GrenadeRules.GetBlastCells(grid, new GridPosition(2, 2), 1, cells, cell => cell.X == 2);
            Assert.AreEqual(4, cells.Count, "Tir venu du ciel : tous les étages, mais seulement les cases exposées.");
        }

        [Test]
        public void ThrowRange_IsTenCellsAsTheCrowFlies()
        {
            TacticalGrid grid = BuildFlatGrid(12, 12);
            var from = new GridPosition(0, 0);

            Assert.IsTrue(GrenadeRules.IsInThrowRange(grid, from, new GridPosition(10, 0), 10f), "Exactement 10 cases.");
            Assert.IsFalse(GrenadeRules.IsInThrowRange(grid, from, new GridPosition(11, 0), 10f), "11 cases.");
            Assert.IsTrue(GrenadeRules.IsInThrowRange(grid, from, new GridPosition(7, 7), 10f), "Diagonale d'environ 9,9 cases.");
            Assert.IsFalse(GrenadeRules.IsInThrowRange(grid, from, new GridPosition(8, 8), 10f), "Diagonale d'environ 11,3 cases.");
        }

        [Test]
        public void CheckTarget_RefusesCellsWithoutGroundOrOutOfRange()
        {
            var hole = new GridPosition(3, 0);
            TacticalGrid grid = BuildFlatGrid(12, 12, hole);
            var from = new GridPosition(0, 0);
            LayerMask nothingBlocks = 0; // aucun calque : la vue n'est jamais arrêtée

            Assert.AreEqual(GrenadeTargetStatus.Valid, GrenadeRules.CheckTarget(grid, from, new GridPosition(5, 5), 10f, nothingBlocks));
            Assert.AreEqual(GrenadeTargetStatus.Valid, GrenadeRules.CheckTarget(grid, from, from, 10f, nothingBlocks), "Sur sa propre case.");
            Assert.AreEqual(GrenadeTargetStatus.NoGround, GrenadeRules.CheckTarget(grid, from, hole, 10f, nothingBlocks));
            Assert.AreEqual(GrenadeTargetStatus.NoGround, GrenadeRules.CheckTarget(grid, from, new GridPosition(20, 0), 10f, nothingBlocks), "Hors de la grille.");
            Assert.AreEqual(GrenadeTargetStatus.OutOfRange, GrenadeRules.CheckTarget(grid, from, new GridPosition(11, 0), 10f, nothingBlocks));
            Assert.AreEqual("Hors de portée", GrenadeRules.Describe(GrenadeTargetStatus.OutOfRange));
            Assert.AreEqual(string.Empty, GrenadeRules.Describe(GrenadeTargetStatus.Valid));
        }

        [Test]
        public void UnitGrenades_OneGrenadePerMission()
        {
            var soldier = new GameObject("Soldier");
            var data = ScriptableObject.CreateInstance<GrenadeData>();
            try
            {
                UnitGrenades grenades = soldier.AddComponent<UnitGrenades>();
                Assert.AreEqual(1, grenades.Remaining, "Sans fichier : valeur par défaut.");

                grenades.Configure(data);
                int notifications = 0;
                grenades.Changed += changed => notifications++;

                Assert.IsTrue(grenades.TrySpend());
                Assert.AreEqual(0, grenades.Remaining);
                Assert.IsFalse(grenades.HasGrenade);
                Assert.IsFalse(grenades.TrySpend(), "Plus de grenade.");
                Assert.AreEqual(1, notifications);
            }
            finally
            {
                Object.DestroyImmediate(soldier);
                Object.DestroyImmediate(data);
            }
        }

        [Test]
        public void ModeState_RemembersThePreviousMode()
        {
            var squad = new GameObject("Squad");
            try
            {
                TacticalModeState state = squad.AddComponent<TacticalModeState>();
                state.SetMode(TacticalMode.Grenade);
                state.SetMode(TacticalMode.Move);

                Assert.AreEqual(TacticalMode.Move, state.Current);
                Assert.AreEqual(TacticalMode.Grenade, state.Previous, "Le clic qui lance la grenade ne doit pas sélectionner un soldat.");
            }
            finally
            {
                Object.DestroyImmediate(squad);
            }
        }

        [Test]
        public void GuardGrenade_NeedsTwoSoldiersOrAHardShot()
        {
            var cell = new GridPosition(3, 3);

            Assert.AreEqual(0, EnemyDecisionMaker.ChooseGrenadeTarget(new[] { new GrenadeOption(cell, 2, 0, 80) }, 2, 40),
                "2 soldats : grenade, même si le tir est facile.");
            Assert.AreEqual(0, EnemyDecisionMaker.ChooseGrenadeTarget(new[] { new GrenadeOption(cell, 1, 0, 35) }, 2, 40),
                "1 soldat touché à 35 % au fusil : grenade.");
            Assert.AreEqual(-1, EnemyDecisionMaker.ChooseGrenadeTarget(new[] { new GrenadeOption(cell, 1, 0, 40) }, 2, 40),
                "1 soldat touché à 40 % : il tire.");
            Assert.AreEqual(-1, EnemyDecisionMaker.ChooseGrenadeTarget(new[] { new GrenadeOption(cell, 0, 0, 0) }, 2, 40),
                "Aucun soldat dans la zone.");
            Assert.AreEqual(-1, EnemyDecisionMaker.ChooseGrenadeTarget(new GrenadeOption[0], 2, 40), "Aucune case possible.");
        }

        [Test]
        public void GuardGrenade_NeverHitsAGuardAndPrefersMoreSoldiers()
        {
            var options = new[]
            {
                new GrenadeOption(new GridPosition(1, 1), 3, 1, 50), // 3 soldats mais un garde dans la zone
                new GrenadeOption(new GridPosition(2, 2), 1, 0, 10),
                new GrenadeOption(new GridPosition(3, 3), 2, 0, 70),
                new GrenadeOption(new GridPosition(4, 4), 2, 0, 30),
            };

            Assert.AreEqual(3, EnemyDecisionMaker.ChooseGrenadeTarget(options, 2, 40),
                "2 soldats sans garde ; à égalité, le tir au fusil le plus difficile.");
        }

        [Test]
        public void GuardGrenade_SettingsAndAnnouncement()
        {
            var behavior = ScriptableObject.CreateInstance<EnemyBehaviorData>();
            try
            {
                Assert.AreEqual(2, behavior.GrenadeMinSoldiers);
                Assert.AreEqual(40, behavior.GrenadeLowHitChance);
            }
            finally
            {
                Object.DestroyImmediate(behavior);
            }

            Assert.AreEqual("Garde A lance une grenade (2 soldats visés)", EnemyActionAnnouncer.FormatGrenade("Garde A", 2));
            Assert.AreEqual("Garde A lance une grenade", EnemyActionAnnouncer.FormatGrenade("Garde A", 1));
        }

        [Test]
        public void GrenadeButton_ShowsRemainingGrenades()
        {
            StringAssert.StartsWith("GRENADE ×1", GrenadeHud.FormatButtonLabel(1));
            StringAssert.Contains("(5)", GrenadeHud.FormatButtonLabel(1));
            StringAssert.StartsWith("GRENADE ×0", GrenadeHud.FormatButtonLabel(0));
        }
    }
}
