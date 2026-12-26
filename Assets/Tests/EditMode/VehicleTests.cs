using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>M.A.L.P. armé (étape 106) : fabrication, place dans l'équipe, réparation, perte, abri derrière lui et échelles interdites.</summary>
    public sealed class VehicleTests
    {
        private const int Day = BaseConstruction.HoursPerDay;

        private readonly List<Object> created = new List<Object>();
        private WorkshopRecipe recipe;
        private RoomData workshop;

        [SetUp]
        public void SetUp()
        {
            var data = Create<SoldierClassData>("Class_Test");
            data.Configure("Engin", 8, null);
            recipe = Create<WorkshopRecipe>("Recipe_Test");
            recipe.ConfigureProduct(data, 1, "Texte.");
            recipe.ConfigureCost(1000, 1, 2, null, 2);
            workshop = Create<RoomData>("Room_Workshop");
            workshop.Configure(RoomType.Workshop, "Atelier", "Rôle.", 0, string.Empty, 0, Color.gray, null);
        }

        [TearDown]
        public void Cleanup()
        {
            created.ForEach(Object.DestroyImmediate);
            created.Clear();
        }

        private T Create<T>(string name) where T : ScriptableObject
        {
            T asset = ScriptableObject.CreateInstance<T>();
            asset.name = name;
            created.Add(asset);
            return asset;
        }

        private TechnologyRules Rules() => new TechnologyRules(null, type => workshop, recipes: new[] { recipe });

        private static CampaignState NewStateWithWorkshop()
        {
            CampaignState state = CampaignRules.CreateNew(100000, 2027, 1, 1, new List<(string, string)> { ("Alpha", "Soldier") });
            state.naquadah = 10;
            state.trinium = 10;
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Workshop, 1, 0, 1));
            state.squadSlots = new List<int> { 0, 0 };
            return state;
        }

        private static CampaignState NewState(int slots = 4, params int[] squad)
        {
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1, budget = 100000, naquadah = 10, trinium = 10 };
            state.squadSlots = new List<int>();
            for (int i = 0; i < slots; i++)
            {
                state.squadSlots.Add(i < squad.Length ? squad[i] : 0);
            }
            return state;
        }

        [Test]
        public void Workshop_BuildsOnlyOne_AndPutsItInTheGarage()
        {
            CampaignState state = NewStateWithWorkshop();
            TechnologyRules rules = Rules();
            Assume.That(CampaignWorkshop.GetRate(state, rules), Is.GreaterThan(0));

            Assert.AreEqual(ProductionCheck.Ok, CampaignWorkshop.TryOrder(state, recipe, rules));
            Assert.AreEqual(ProductionCheck.AlreadyOwned, CampaignWorkshop.Check(state, recipe, rules), "déjà commandé");
            Assert.AreEqual(VehicleStatus.None, CampaignVehicles.GetStatus(state));

            var finished = new TechnologyResults();
            CampaignWorkshop.Progress(state, 2 * Day, rules, finished);
            Assert.AreEqual("Engin (garage)", finished.Produced[0].DoneText);
            Assert.AreEqual(VehicleStatus.Ready, CampaignVehicles.GetStatus(state));
            Assert.AreEqual(0, CampaignArmory.GetStock(state, recipe.ProductId), "pas dans les casiers de l'armurerie");
            Assert.AreEqual(ProductionCheck.AlreadyOwned, CampaignWorkshop.Check(state, recipe, rules), "déjà construit");
        }

        [Test]
        public void ItTakesAFreePlace_AndThePlayerMayLeaveIt()
        {
            CampaignState state = NewState(3, 1, 2);
            var plan = new MissionPlan();
            CampaignVehicles.PreparePlan(state, plan);
            Assert.IsFalse(plan.vehicle, "pas encore construit");

            CampaignVehicles.Build(state);
            CampaignVehicles.PreparePlan(state, plan);
            Assert.IsTrue(plan.vehicle);
            StringAssert.Contains("EMMENÉ", CampaignVehicles.FormatButton(state));

            state.squadSlots[2] = 3;
            CampaignVehicles.PreparePlan(state, plan);
            Assert.IsFalse(plan.vehicle, "équipe complète");
            Assert.AreEqual(VehicleStatus.NoRoom, CampaignVehicles.GetStatus(state));

            state.squadSlots[2] = 0;
            Assert.IsTrue(CampaignVehicles.Toggle(state));
            Assert.AreEqual(VehicleStatus.Garage, CampaignVehicles.GetStatus(state));
            CampaignVehicles.PreparePlan(state, plan);
            Assert.IsFalse(plan.vehicle);
            Assert.IsTrue(CampaignVehicles.Toggle(state));
            Assert.AreEqual(VehicleStatus.Ready, CampaignVehicles.GetStatus(state));

            plan.testMap = true;
            CampaignVehicles.PreparePlan(state, plan);
            Assert.IsFalse(plan.vehicle, "carte de test : l'escouade d'essai seulement");
        }

        [Test]
        public void ItComesBackDamaged_OrNotAtAll()
        {
            CampaignState state = NewState(3, 1);
            CampaignVehicles.Build(state);
            var rules = new VehicleRules { RepairDaysPerPoint = 1, WreckTrinium = 4 };
            CampaignVehicles.ApplyMission(state, new MissionReport { vehicleDamage = 3 }, rules);
            Assert.AreEqual(VehicleStatus.Ready, CampaignVehicles.GetStatus(state), "il n'était pas dans cette mission");

            var damaged = new MissionReport { vehicleSent = true, vehicleDamage = 3 };
            CampaignVehicles.ApplyMission(state, damaged, rules);
            Assert.AreEqual(VehicleStatus.Repairing, CampaignVehicles.GetStatus(state));
            StringAssert.Contains("réparation", damaged.vehicleNews);
            Assert.IsNotEmpty(CampaignVehicles.FormatProgressLine(state));
            Assert.IsFalse(CampaignVehicles.Toggle(state));
            CampaignVehicles.Progress(state, 3 * Day - 1);
            Assert.AreEqual(VehicleStatus.Repairing, CampaignVehicles.GetStatus(state));
            CampaignVehicles.Progress(state, 1);
            Assert.AreEqual(VehicleStatus.Ready, CampaignVehicles.GetStatus(state));
            Assert.IsEmpty(CampaignVehicles.FormatProgressLine(state));

            int trinium = state.trinium;
            var lost = new MissionReport { vehicleSent = true, vehicleLost = true, vehicleWreck = true };
            CampaignVehicles.ApplyMission(state, lost, rules);
            Assert.AreEqual(VehicleStatus.None, CampaignVehicles.GetStatus(state));
            Assert.AreEqual(trinium + 4, state.trinium);
            StringAssert.Contains("épave", lost.vehicleNews);
        }

        [Test]
        public void OldSaves_HaveNoVehicle()
        {
            var state = JsonUtility.FromJson<CampaignState>("{\"day\":12}");
            state.vehicle = null;
            Assert.AreEqual(VehicleStatus.None, CampaignVehicles.GetStatus(state));
            CampaignVehicles.Progress(state, 5);
            CampaignVehicles.ApplyMission(state, new MissionReport { vehicleSent = true }, null);
            Assert.IsFalse(CampaignVehicles.Toggle(state));
        }

        private sealed class Shelter : IGridOccupant
        {
            public string OccupantName => "Abri";
            public CoverLevel OccupantCover { get; set; } = CoverLevel.Partial;
        }

        private sealed class Somebody : IGridOccupant
        {
            public string OccupantName => "Quelqu'un";
        }

        [Test]
        public void StandingBehindIt_IsHalfCover_ButNotBehindAPerson()
        {
            var grid = new TacticalGrid(8, 3, 1f, Vector3.zero, 0.6f);
            for (int z = 0; z < 3; z++)
            {
                for (int x = 0; x < 8; x++)
                {
                    grid.SetCell(new GridCell(new GridPosition(x, z), true, 0f, false, CoverLevel.None));
                }
            }
            var soldier = new GridPosition(1, 1);
            var shooter = new GridPosition(6, 1);
            var shelter = new Shelter();
            Assert.AreEqual(CoverLevel.None, CoverEvaluator.GetCover(grid, soldier, shooter));
            grid.SetOccupant(new GridPosition(2, 1), shelter);
            Assert.AreEqual(CoverLevel.Partial, CoverEvaluator.GetCover(grid, soldier, shooter));
            Assert.IsTrue(CoverEvaluator.HasAnyCover(grid, soldier));
            Assert.AreEqual(CoverLevel.None, CoverEvaluator.GetCover(grid, soldier, new GridPosition(0, 1)), "il ne protège que de son côté");

            grid.ClearOccupant(new GridPosition(2, 1), shelter);
            Assert.AreEqual(CoverLevel.None, CoverEvaluator.GetCover(grid, soldier, shooter), "parti ou détruit");
            grid.SetOccupant(new GridPosition(2, 1), new Somebody());
            Assert.AreEqual(CoverLevel.None, CoverEvaluator.GetCover(grid, soldier, shooter));
        }

        [Test]
        public void Project_HasItsRecipe_BehindTriniumAlloys()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            SoldierClassData data = settings.VehicleData;
            Assert.IsNotNull(data);
            Assert.AreEqual("Class_Malp", data.name);
            Assert.IsNull(settings.FindClass(data.name), "ce n'est pas une classe de recrue");
            Assert.AreEqual("M.A.L.P. armé", settings.StoryRules.Vehicle.Name);
            Assert.IsNotNull(data.Weapon);
            StringAssert.Contains("8 points de vie, blindage 2, Mitrailleuses jumelées (3 à 5 dégâts, portée 18)", CampaignVehicles.FormatStats(data));

            WorkshopRecipe malp = settings.TechnologyRules.FindRecipe("Recipe_Malp");
            Assert.IsTrue(malp.IsVehicle);
            Assert.AreEqual("Research_TriniumAlloys", malp.RequiredResearch[0].name);
            string details = WorkshopText.FormatDetails(NewState(), malp, settings.TechnologyRules, settings.ArmoryRules);
            StringAssert.Contains("Caractéristiques", details);
        }
    }
}
