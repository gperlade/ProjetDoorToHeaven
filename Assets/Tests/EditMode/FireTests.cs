using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Grenade incendiaire (étape 124) : cases en feu, textes et fichier de données.</summary>
    public sealed class FireTests
    {
        private static TacticalGrid BuildFlatGrid(int width, int depth)
        {
            var grid = new TacticalGrid(width, depth, 1f, Vector3.zero, 0.6f);
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    grid.SetCell(new GridCell(new GridPosition(x, z), true, 0f, false));
                }
            }
            return grid;
        }

        private static void SetOnFire(TacticalGrid grid, GridPosition center, int radius)
        {
            var cells = new List<GridPosition>();
            GrenadeRules.GetBlastCells(grid, center, radius, cells);
            grid.SetBurningCells(cells);
        }

        [Test]
        public void Fire_BlocksACorridor_AndIsWalkedAroundElsewhere()
        {
            TacticalGrid corridor = BuildFlatGrid(9, 3);
            var pathfinder = new GridPathfinder();
            var start = new GridPosition(0, 1);
            var end = new GridPosition(8, 1);
            Assert.IsTrue(pathfinder.ComputeReachableArea(corridor, start, 12, 1).IsReachable(end));
            SetOnFire(corridor, new GridPosition(4, 1), 1);
            Assert.IsTrue(corridor.IsBurning(new GridPosition(5, 2)) && !corridor.IsBurning(new GridPosition(6, 1)));
            ReachableArea area = pathfinder.ComputeReachableArea(corridor, start, 30, 1);
            Assert.IsFalse(area.IsReachable(end), "le couloir est barré");
            Assert.IsFalse(area.IsReachable(new GridPosition(3, 1)), "personne n'entre dans les flammes");
            Assert.IsTrue(area.IsReachable(new GridPosition(2, 1)));

            TacticalGrid field = BuildFlatGrid(9, 9);
            SetOnFire(field, new GridPosition(4, 1), 1);
            area = pathfinder.ComputeReachableArea(field, start, 30, 1);
            Assert.IsTrue(area.IsReachable(end));
            Assert.Greater(area.GetDistance(end), 8, "il faut faire le tour");

            corridor.SetBurningCells(new List<GridPosition>());
            Assert.IsTrue(pathfinder.ComputeReachableArea(corridor, start, 12, 1).IsReachable(end), "le feu est éteint");
        }

        [Test]
        public void WhoeverStandsInTheFire_CanWalkOut()
        {
            TacticalGrid grid = BuildFlatGrid(9, 9);
            SetOnFire(grid, new GridPosition(4, 4), 1);
            ReachableArea area = new GridPathfinder().ComputeReachableArea(grid, new GridPosition(4, 4), 4, 1);
            Assert.IsTrue(area.IsReachable(new GridPosition(4, 5)), "à travers les flammes");
            Assert.IsTrue(area.IsReachable(new GridPosition(4, 6)), "et dehors");
        }

        [Test]
        public void StrongestFire_Counts_AndTextsSayWhatItDoes()
        {
            var cell = new GridPosition(5, 5);
            var weak = new FieldDevice(FieldDeviceKind.Fire, cell, 1, 2, 4);
            var strong = new FieldDevice(FieldDeviceKind.Fire, new GridPosition(6, 5), 1, 3, 4);
            var smoke = new FieldDevice(FieldDeviceKind.Smoke, cell, 2, 20, 4);
            Assert.AreSame(strong, FieldDeviceRules.FindFire(new List<FieldDevice> { weak, smoke, strong }, cell));
            Assert.IsNull(FieldDeviceRules.FindFire(new List<FieldDevice> { smoke }, cell));
            Assert.AreEqual("FEU · 2 tours", FieldDeviceRules.FormatLabel(weak, 3));
            Assert.AreEqual("INCENDIE", FieldDeviceRules.GetButtonName(FieldDeviceKind.Fire));
        }

        [Test]
        public void BestProtectedCell_IsTheFirstAmongEquals()
        {
            var options = new List<CellOption>
            {
                new CellOption(new GridPosition(1, 0), 1, 2, 2, false, 50, 5f, false),
                new CellOption(new GridPosition(2, 0), 1, 1, 0, false, 50, 5f, true),
                new CellOption(new GridPosition(3, 0), 1, 1, 0, false, 50, 5f, true)
            };
            Assert.AreEqual(1, EnemyDecisionMaker.ChooseBestProtectedCell(options));
            Assert.AreEqual(-1, EnemyDecisionMaker.ChooseBestProtectedCell(new List<CellOption>()));
        }

        [Test]
        public void Armory_SellsTheIncendiaryGrenade()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            ArmoryOffer offer = settings.ArmoryRules.Find("Grenade_Incendiary");
            Assert.AreEqual("2 dégâts, zone 3 × 3, puis feu 2 tours (2 dégâts par tour, armure ignorée)", offer.Stats);
            Assert.AreEqual(7000, offer.Price);
            var data = AssetDatabase.LoadAssetAtPath<GrenadeData>("Assets/Data/Items/Grenade_Incendiary.asset");
            Assert.IsTrue(data.LeavesFire);
            Assert.IsFalse(data.IsDevice || data.OpensWalls || data.DestroysCovers, "elle explose comme une grenade, sans rien casser");
        }
    }
}
