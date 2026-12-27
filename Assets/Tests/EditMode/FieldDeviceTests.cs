using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.UI;
using DoorToHeaven.Vision;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Objets posés (étape 90) : fumée, leurre holographique et balise de détection.</summary>
    public sealed class FieldDeviceTests
    {
        private static readonly GridPosition Center = new GridPosition(10, 10);

        private static TacticalGrid BuildFlatGrid(int width = 30, int depth = 30)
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

        [Test]
        public void Smoke_CoversItsSquare_AndTwoCloudsDoNotAddUp()
        {
            var devices = new List<FieldDevice>
            {
                new FieldDevice(FieldDeviceKind.Smoke, Center, 2, 20, 3),
                new FieldDevice(FieldDeviceKind.Smoke, new GridPosition(12, 10), 2, 15, 3),
                new FieldDevice(FieldDeviceKind.Scanner, Center, 8, 0, 3)
            };
            Assert.AreEqual(20, FieldDeviceRules.GetSmokePenalty(devices, Center));
            Assert.AreEqual(20, FieldDeviceRules.GetSmokePenalty(devices, new GridPosition(12, 12)), "coin : le nuage le plus épais");
            Assert.AreEqual(15, FieldDeviceRules.GetSmokePenalty(devices, new GridPosition(14, 10)), "seulement dans le second");
            Assert.AreEqual(0, FieldDeviceRules.GetSmokePenalty(devices, new GridPosition(10, 13)));
            Assert.AreEqual(0, FieldDeviceRules.GetSmokePenalty(devices, new GridPosition(10, 10, 1)), "pas à l'étage du dessus");
            Assert.IsTrue(devices[2].Covers(new GridPosition(10, 10, 1)), "la balise voit à travers le plancher");
            Assert.AreEqual(0, FieldDevices.GetSmokePenalty(Center), "hors mission : pas de fumée");
        }

        [Test]
        public void Duration_CountsTheTurnOfTheThrow()
        {
            var smoke = new FieldDevice(FieldDeviceKind.Smoke, Center, 2, 20, 5);
            Assert.AreEqual(2, FieldDeviceRules.GetTurnsLeft(smoke, 4), "lancé au tour 4 pour deux tours");
            Assert.AreEqual(1, FieldDeviceRules.GetTurnsLeft(smoke, 5));
            Assert.IsFalse(FieldDeviceRules.IsOver(smoke, 5));
            Assert.IsTrue(FieldDeviceRules.IsOver(smoke, 6));

            var decoy = new FieldDevice(FieldDeviceKind.Decoy, Center, 0, 2, 5);
            decoy.TakeHit();
            Assert.IsFalse(FieldDeviceRules.IsOver(decoy, 4));
            decoy.TakeHit();
            Assert.IsTrue(FieldDeviceRules.IsOver(decoy, 4), "plus aucun tir supporté");
        }

        [Test]
        public void Scanner_ShowsItsSquare_WithoutAnySoldier()
        {
            TacticalGrid grid = BuildFlatGrid();
            var devices = new List<FieldDevice> { new FieldDevice(FieldDeviceKind.Scanner, Center, 8, 0, 3), new FieldDevice(FieldDeviceKind.Smoke, new GridPosition(25, 25), 2, 20, 3) };
            var seen = new bool[grid.CellIndexCount];
            var nobody = new List<GridPosition>();
            Assert.IsTrue(VisionRules.ComputeSeenCells(grid, nobody, 20f, 0, seen, new bool[seen.Length], devices));
            Assert.IsTrue(seen[VisionRules.GetCellIndex(grid, Center)]);
            Assert.IsTrue(seen[VisionRules.GetCellIndex(grid, new GridPosition(18, 2))]);
            Assert.IsFalse(seen[VisionRules.GetCellIndex(grid, new GridPosition(19, 10))]);
            Assert.IsFalse(seen[VisionRules.GetCellIndex(grid, new GridPosition(25, 25))], "la fumée ne montre rien");
            Assert.IsTrue(FieldDeviceRules.IsScanned(devices, new GridPosition(10, 18)));
            Assert.IsTrue(VisionRules.ComputeSeenCells(grid, nobody, 20f, 0, seen, new bool[seen.Length]), "balise éteinte : retour du brouillard");
            Assert.IsFalse(seen[VisionRules.GetCellIndex(grid, Center)]);
        }

        [Test]
        public void Enemies_ChooseTheNearestDecoyInRange()
        {
            TacticalGrid grid = BuildFlatGrid();
            var near = new FieldDevice(FieldDeviceKind.Decoy, new GridPosition(6, 0), 0, 4, 3);
            var far = new FieldDevice(FieldDeviceKind.Decoy, new GridPosition(12, 0), 0, 4, 3);
            var devices = new List<FieldDevice> { far, new FieldDevice(FieldDeviceKind.Smoke, new GridPosition(1, 0), 2, 20, 3), near };
            Assert.AreSame(near, EnemyTurnController.ChooseDecoy(grid, devices, new GridPosition(0, 0), 20f, 0));
            Assert.AreSame(far, EnemyTurnController.ChooseDecoy(grid, devices, new GridPosition(20, 0), 10f, 0));
            Assert.IsNull(EnemyTurnController.ChooseDecoy(grid, devices, new GridPosition(0, 25), 20f, 0), "hors de portée");
        }

        [Test]
        public void Throw_ADecoyNeedsAFreeCell()
        {
            TacticalGrid grid = BuildFlatGrid();
            var decoy = ScriptableObject.CreateInstance<GrenadeData>();
            var smoke = ScriptableObject.CreateInstance<GrenadeData>();
            try
            {
                decoy.ConfigureDevice("Leurre", FieldDeviceKind.Decoy, 0, 12f, 4, 2);
                smoke.ConfigureDevice("Fumée", FieldDeviceKind.Smoke, 2, 10f, 20, 2);
                Assert.IsTrue(decoy.IsDevice);
                Assert.AreEqual(0, decoy.Damage);
                Assert.IsFalse(decoy.DestroysCovers);
                var from = new GridPosition(8, 8);
                var occupant = new Occupant();
                Assert.IsTrue(grid.SetOccupant(Center, occupant));
                Assert.AreEqual(GrenadeTargetStatus.Occupied, GrenadeRules.CheckTarget(grid, from, Center, decoy, 0));
                Assert.AreEqual(GrenadeTargetStatus.Valid, GrenadeRules.CheckTarget(grid, from, Center, smoke, 0));
                Assert.AreEqual(GrenadeTargetStatus.Valid, GrenadeRules.CheckTarget(grid, from, new GridPosition(11, 10), decoy, 0));
                Assert.AreEqual(GrenadeTargetStatus.OutOfRange, GrenadeRules.CheckTarget(grid, from, new GridPosition(25, 8), decoy, 0));
                Assert.AreEqual("Case occupée", GrenadeRules.Describe(GrenadeTargetStatus.Occupied));
            }
            finally
            {
                Object.DestroyImmediate(decoy);
                Object.DestroyImmediate(smoke);
            }
        }

        private sealed class Occupant : IGridOccupant
        {
            public string OccupantName => "Bravo";
        }

        [Test]
        public void Texts_SayWhatTheObjectDoes()
        {
            Assert.AreEqual("−20 pour toucher dans la fumée, zone 5 × 5, 2 tours", FieldDeviceRules.FormatStats(FieldDeviceKind.Smoke, 2, 20, 2));
            Assert.AreEqual("attire 4 tirs ennemis, 2 tours", FieldDeviceRules.FormatStats(FieldDeviceKind.Decoy, 0, 4, 2));
            Assert.AreEqual("montre tout à 8 cases, 1 tour", FieldDeviceRules.FormatStats(FieldDeviceKind.Scanner, 8, 0, 1));
            Assert.AreEqual("LEURRE · 1 tir · 2 tours", FieldDeviceRules.FormatLabel(new FieldDevice(FieldDeviceKind.Decoy, Center, 0, 1, 5), 4));
            Assert.AreEqual("FUMÉE · 1 tour", FieldDeviceRules.FormatLabel(new FieldDevice(FieldDeviceKind.Smoke, Center, 2, 20, 5), 5));
            StringAssert.StartsWith("GRENADE ×1", GrenadeHud.FormatButtonLabel(1));
            StringAssert.StartsWith("FUMIGÈNE ×2", GrenadeHud.FormatButtonLabel(2, FieldDeviceKind.Smoke));
            Assert.AreEqual("Jaffa A tire sur le leurre", EnemyActionAnnouncer.FormatDecoyShot("Jaffa A"));
        }

        [Test]
        public void Data_TwoAreSold_TheDecoyIsMadeAtTheWorkshop()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            ArmoryOffer smoke = settings.ArmoryRules.Find("Device_Smoke");
            Assert.AreEqual(4000, smoke.Price);
            Assert.AreEqual(2, smoke.StartingStock);
            Assert.AreEqual("Grenade fumigène", smoke.DisplayName);
            Assert.AreEqual("−20 pour toucher dans la fumée, zone 5 × 5, 2 tours", smoke.Stats);
            Assert.AreEqual("montre tout à 8 cases, 2 tours", settings.ArmoryRules.Find("Device_Scanner").Stats);
            Assert.IsTrue(settings.ArmoryRules.Find("Device_Scanner").ForSale);
            Assert.IsFalse(settings.ArmoryRules.Find("Device_Decoy").ForSale);
            Assert.IsTrue(Exists(settings, "Device_Decoy"), "fabriqué à l'atelier");
        }

        private static bool Exists(CampaignSettings settings, string productId)
        {
            foreach (WorkshopRecipe recipe in settings.TechnologyRules.Recipes)
            {
                if (recipe.ProductId == productId)
                {
                    return true;
                }
            }
            return false;
        }

        [Test]
        public void Save_KeepsTheDevices_AndAnOldSaveHasNone()
        {
            var snapshot = new MissionSnapshot();
            snapshot.devices.Add(new DeviceSnapshot { kind = 2, cell = new SavedCell(Center), power = 3, lastTurn = 6, owner = "Soldier_1" });
            var copy = JsonUtility.FromJson<MissionSnapshot>(JsonUtility.ToJson(snapshot));
            Assert.AreEqual(1, copy.devices.Count);
            Assert.AreEqual(Center, copy.devices[0].cell.ToPosition());
            Assert.AreEqual("Soldier_1", copy.devices[0].owner);
            Assert.IsEmpty(JsonUtility.FromJson<MissionSnapshot>("{\"turn\":2}").devices);
            Assert.AreEqual(2, (int)FieldDeviceKind.Decoy, "numéros enregistrés");
            Assert.AreEqual(3, (int)FieldDeviceKind.Scanner);
        }
    }
}
