using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Tests de l'atelier (étape 47) : conditions et prix, file de fabrication, annulation, énergie des générateurs, ennemi à étudier,
    /// articles montrés à l'armurerie, textes et données du projet.
    /// </summary>
    public sealed class WorkshopTests
    {
        private readonly List<Object> created = new List<Object>();
        private Dictionary<RoomType, RoomData> rooms;
        private ResearchData alloys;
        private ResearchData generator;
        private WeaponData staff;
        private WorkshopRecipe vest;
        private WorkshopRecipe grenades;

        [SetUp]
        public void SetUp()
        {
            rooms = new Dictionary<RoomType, RoomData>();
            foreach (RoomType type in System.Enum.GetValues(typeof(RoomType)))
            {
                var data = Create<RoomData>("Room_" + type);
                data.Configure(type, type.ToString(), "Rôle.", 0, string.Empty, type == RoomType.Generator ? 20 : -2, Color.gray, null);
                rooms[type] = data;
            }
            alloys = Create<ResearchData>("Alloys");
            alloys.Configure(ResearchBranch.Laboratory, "Alliages", "Texte.", 0, 0, 0, 1);
            generator = Create<ResearchData>("Reactor");
            generator.Configure(ResearchBranch.Laboratory, "Réacteur", "Texte.", 0, 0, 0, 1);
            generator.ConfigureEffects(new[] { new ResearchEffect(ResearchEffectType.GeneratorEnergy, 7) });

            staff = Create<WeaponData>("Staff");
            staff.Configure("Lance", 4, 6, 15f);
            var armor = Create<ArmorData>("Vest");
            armor.Configure("Gilet", 2, "Texte.");
            var bomb = Create<GrenadeData>("Bomb");
            bomb.Configure("Bombe", 5, 1, 10f, false, true);
            vest = Create<WorkshopRecipe>("Recipe_Vest");
            vest.ConfigureProduct(armor, 1, "Texte.");
            vest.ConfigureCost(1000, 0, 5, staff, 2, alloys);
            grenades = Create<WorkshopRecipe>("Recipe_Bombs");
            grenades.ConfigureProduct(bomb, 2, "Texte.");
            grenades.ConfigureCost(500, 2, 0, null, 1);
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (Object asset in created)
            {
                Object.DestroyImmediate(asset);
            }
            created.Clear();
        }

        private T Create<T>(string name) where T : ScriptableObject
        {
            T asset = ScriptableObject.CreateInstance<T>();
            asset.name = name;
            created.Add(asset);
            return asset;
        }

        private TechnologyRules Rules() => new TechnologyRules(new[] { alloys, generator }, type => rooms[type], recipes: new[] { vest, grenades });

        private static CampaignState NewState(int workshops = 1)
        {
            CampaignState state = CampaignRules.CreateNew(10000, 2027, 1, 1, new List<(string, string)> { ("Alpha", "Soldier") });
            state.naquadah = 10;
            state.trinium = 10;
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Generator, 1, 5, 1));
            for (int i = 0; i < workshops; i++)
            {
                state.facility.rooms.Add(new BaseRoomRecord(RoomType.Workshop, 1, i, 1));
            }
            return state;
        }

        [Test]
        public void Order_NeedsResearchRoomWeaponAndMaterials_AndPaysNow()
        {
            TechnologyRules rules = Rules();
            CampaignState state = NewState();
            Assert.AreEqual(ProductionCheck.MissingResearch, CampaignWorkshop.Check(state, vest, rules));
            state.research.Add(new ResearchProgress { id = alloys.Id, completed = true });
            Assert.AreEqual(ProductionCheck.MissingWeapon, CampaignWorkshop.Check(state, vest, rules));
            CampaignArmory.AddStock(state, "Staff", 1);
            state.trinium = 4;
            Assert.AreEqual(ProductionCheck.NotEnoughMaterials, CampaignWorkshop.TryOrder(state, vest, rules));
            Assert.AreEqual(10000, state.budget, "Rien n'est pris si la commande est refusée.");
            state.trinium = 10;
            Assert.AreEqual(ProductionCheck.Ok, CampaignWorkshop.TryOrder(state, vest, rules));
            Assert.AreEqual(9000, state.budget);
            Assert.AreEqual(5, state.trinium);
            Assert.AreEqual(0, CampaignArmory.GetStock(state, "Staff"));

            Assert.AreEqual(ProductionCheck.NoRoom, CampaignWorkshop.Check(NewState(0), grenades, rules));
            state.budget = 499;
            Assert.AreEqual(ProductionCheck.NotEnoughBudget, CampaignWorkshop.Check(state, grenades, rules));
        }

        [Test]
        public void Queue_AdvancesOneAfterTheOther_AndFillsTheArmory()
        {
            TechnologyRules rules = Rules();
            CampaignState state = NewState();
            CampaignWorkshop.TryOrder(state, grenades, rules);
            CampaignWorkshop.TryOrder(state, grenades, rules);
            Assert.AreEqual(24, CampaignWorkshop.GetRemainingHours(state, 0, rules));
            Assert.AreEqual(48, CampaignWorkshop.GetRemainingHours(state, 1, rules));

            var results = new TechnologyResults();
            CampaignWorkshop.Progress(state, 23, rules, results);
            Assert.IsTrue(results.IsEmpty);
            Assert.AreEqual("1. 2 × Bombe — 1 h", WorkshopText.FormatOrder(state, 0, rules));
            // Une longue avance (mission) termine les deux, sans perdre de temps entre elles.
            CampaignRules.AdvanceHours(state, 25, null, technology: rules, finished: results);
            Assert.AreEqual(2, results.Produced.Count);
            Assert.IsEmpty(state.production);
            Assert.AreEqual(4, CampaignArmory.GetStock(state, "Bomb"));
        }

        [Test]
        public void TwoWorkshops_WorkTwiceAsFast_AndAStoppedOneWaits()
        {
            TechnologyRules rules = Rules();
            CampaignState state = NewState(2);
            CampaignWorkshop.TryOrder(state, grenades, rules);
            Assert.AreEqual(12, CampaignWorkshop.GetRemainingHours(state, 0, rules));
            rooms[RoomType.Generator].Configure(RoomType.Generator, "G", "Rôle.", 0, string.Empty, 1, Color.gray, null); // plus assez d'énergie
            Assert.AreEqual(-1, CampaignWorkshop.GetRemainingHours(state, 0, rules));
            CampaignWorkshop.Progress(state, 100, rules);
            Assert.AreEqual(1, state.production.Count);
            StringAssert.Contains("arrêté", WorkshopText.FormatProgressLine(state, rules));
        }

        [Test]
        public void Cancel_GivesEverythingBack_AndTheQueueIsLimited()
        {
            TechnologyRules rules = Rules();
            CampaignState state = NewState();
            state.research.Add(new ResearchProgress { id = alloys.Id, completed = true });
            CampaignArmory.AddStock(state, "Staff", 1);
            CampaignWorkshop.TryOrder(state, vest, rules);
            CampaignWorkshop.Progress(state, 10, rules);
            Assert.IsTrue(CampaignWorkshop.Cancel(state, 0, rules));
            Assert.AreEqual(10000, state.budget);
            Assert.AreEqual(10, state.trinium);
            Assert.AreEqual(1, CampaignArmory.GetStock(state, "Staff"));
            Assert.IsFalse(CampaignWorkshop.Cancel(state, 0, rules));

            state.naquadah = 100;
            for (int i = 0; i < CampaignWorkshop.MaxOrders; i++)
            {
                Assert.AreEqual(ProductionCheck.Ok, CampaignWorkshop.TryOrder(state, grenades, rules));
            }
            Assert.AreEqual(ProductionCheck.QueueFull, CampaignWorkshop.TryOrder(state, grenades, rules));
        }

        [Test]
        public void Reactor_GivesEnergyToEveryGenerator_EvenNewOnes()
        {
            TechnologyRules rules = Rules();
            CampaignState state = NewState();
            BaseRules.GetEnergy(state.facility.rooms, type => rooms[type], out int before, out _);
            state.research.Add(new ResearchProgress { id = generator.Id, completed = true });
            CampaignResearch.RefreshBonuses(state, rules);
            BaseRules.GetEnergy(state.facility.rooms, type => rooms[type], out int after, out _);
            Assert.AreEqual(before + 14, after, "deux générateurs, +7 chacun");

            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Generator, 2, 0, 1));
            CampaignRules.AdvanceHours(state, 1, null, technology: rules);
            BaseRules.GetEnergy(state.facility.rooms, type => rooms[type], out after, out _);
            Assert.AreEqual(before + 20 + 21, after);
        }

        [Test]
        public void EnemyStudy_NeedsADefeatedEnemy()
        {
            var kull = AssetDatabase.LoadAssetAtPath<EnemyTypeData>("Assets/Data/Enemies/EnemyType_Kull.asset");
            Assert.AreEqual(EnemyTypeData.SuperSoldierKey, kull.Key);
            alloys.SetRequiredEnemy(kull);
            state = NewState();
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Laboratory, 0, 0, 1));
            TechnologyRules rules = Rules();
            Assert.AreEqual(ResearchCheck.EnemyNotDefeated, CampaignResearch.Check(state, alloys, rules));
            StringAssert.Contains(kull.DisplayName, ResearchText.FormatStatus(state, alloys, rules));

            var report = new MissionReport { victory = true };
            report.sentSoldierIds.Add(state.soldiers[0].id);
            DefeatedEnemy.Add(report.defeatedEnemies, "kull", 1);
            DefeatedEnemy.Add(report.defeatedEnemies, "kull", 1);
            CampaignRules.ApplyMissionResult(state, report, 0, technology: rules);
            Assert.AreEqual(2, DefeatedEnemy.Count(state.defeatedEnemies, "kull"));
            Assert.AreEqual(ResearchCheck.Ok, CampaignResearch.Check(state, alloys, rules));
        }

        private CampaignState state;

        [Test]
        public void Armory_HidesWhatCannotBeHadYet()
        {
            CampaignState current = NewState();
            var crafted = new ArmoryOffer("Vest", EquipmentSlot.Armor, "Gilet", 0, 0, default, string.Empty);
            var sold = new ArmoryOffer("Light", EquipmentSlot.Armor, "Léger", 100, 0, default, string.Empty);
            Assert.IsFalse(CampaignArmory.IsListed(current, crafted, string.Empty));
            Assert.IsTrue(CampaignArmory.IsListed(current, crafted, "Vest"), "déjà porté");
            Assert.IsTrue(CampaignArmory.IsListed(current, sold, string.Empty));
            CampaignArmory.AddStock(current, "Vest", 1);
            Assert.IsTrue(CampaignArmory.IsListed(current, crafted, string.Empty));
        }

        [Test]
        public void Save_KeepsTheQueue_AndAnOldSaveStillWorks()
        {
            TechnologyRules rules = Rules();
            CampaignState current = NewState();
            CampaignWorkshop.TryOrder(current, grenades, rules);
            CampaignWorkshop.Progress(current, 5, rules);
            CampaignState copy = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(current));
            Assert.AreEqual(19, CampaignWorkshop.GetRemainingHours(copy, 0, rules));

            CampaignState old = NewState();
            old.production = null;
            old.defeatedEnemies = null;
            CampaignRules.AdvanceHours(old, 1, null, technology: rules);
            Assert.AreEqual(string.Empty, WorkshopText.FormatProgressLine(old, rules));
            Assert.AreEqual(ProductionCheck.Ok, CampaignWorkshop.TryOrder(old, grenades, rules));
        }

        [Test]
        public void Data_EveryRecipeMakesACatalogItem_OpenedByAResearch()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            TechnologyRules rules = settings.TechnologyRules;
            Assert.AreEqual(27, rules.Recipes.Count);
            foreach (WorkshopRecipe recipe in rules.Recipes)
            {
                if (!recipe.IsVehicle && !recipe.IsFighter && !recipe.IsShipStage) // étapes 106, 138 et 164 : pas à l'armurerie
                {
                    ArmoryOffer offer = settings.ArmoryRules.Find(recipe.ProductId);
                    Assert.IsNotNull(offer, recipe.Id);
                    Assert.IsFalse(offer.ForSale, recipe.Id);
                    Assert.IsNotEmpty(offer.Stats, recipe.Id);
                }
                Assert.IsNotEmpty(recipe.Description, recipe.Id);
                Assert.IsNotEmpty(recipe.RequiredResearch, recipe.Id);
                foreach (ResearchData research in recipe.RequiredResearch)
                {
                    Assert.IsNotNull(rules.Find(research.Id), recipe.Id);
                    StringAssert.Contains(recipe.ProductName, ResearchText.FormatEffects(research, rules));
                }
                Assert.Greater(recipe.Naquadah + recipe.Trinium, 0, recipe.Id);
            }
            RoomData room = settings.FindRoom(RoomType.Workshop);
            Assert.AreEqual(-2, room.Energy);
            Assert.Greater(room.BuildCost, 0);
            Assert.IsNotNull(room.InteriorPrefab);
            Assert.AreEqual("+8 % de précision", settings.ArmoryRules.Find("Gear_LaserSight").Stats);
            Assert.AreEqual("assomme, zone 3 × 3", settings.ArmoryRules.Find("Grenade_Stun").Stats);
            Assert.AreEqual("3 dégâts, zone 3 × 3", settings.ArmoryRules.Find("Grenade").Stats);
            Assert.AreEqual("6 dégâts, zone 3 × 3, portée 4 cases, ouvre les murs", settings.ArmoryRules.Find("Grenade_C4").Stats);
            Assert.AreEqual(8000, settings.ArmoryRules.Find("Grenade_C4").Price);
            StringAssert.Contains("+5 contre les super-soldats", settings.ArmoryRules.Find("Weapon_KullDisruptor").Stats);
        }
    }
}
