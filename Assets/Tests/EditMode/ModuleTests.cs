using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Pièces d'armes (étape 100) : fichiers, armurerie, trouvaille en mission, effets.</summary>
    public sealed class ModuleTests
    {
        private CampaignSettings settings;
        private CampaignState state;
        private ArmoryRules armory;
        private readonly List<Object> created = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            armory = settings.ArmoryRules;
            state = CampaignRules.CreateNew(settings);
            CampaignArmory.EnsureArmory(state, armory);
        }

        [TearDown]
        public void TearDown()
        {
            created.ForEach(Object.DestroyImmediate);
            created.Clear();
        }

        private WeaponModuleData NewModule(ModuleEffect effect, int value)
        {
            var module = ScriptableObject.CreateInstance<WeaponModuleData>();
            module.Configure("Essai", effect, value);
            created.Add(module);
            return module;
        }

        private GameObject NewSoldier(WeaponModuleData module)
        {
            var soldier = new GameObject("Soldier", typeof(Unit));
            created.Add(soldier);
            UnitWeaponModule.Mount(soldier, module);
            return soldier;
        }

        private static MissionReport Report(params (string key, int count)[] enemies)
        {
            var report = new MissionReport { victory = true };
            foreach ((string key, int count) in enemies)
            {
                DefeatedEnemy.Add(report.defeatedEnemies, key, count);
            }
            return report;
        }

        [Test]
        public void TheCatalogue_HasOneModuleOfEachEffect_NotForSale()
        {
            List<ArmoryOffer> modules = armory.Offers.Where(offer => offer.Slot == EquipmentSlot.Module).ToList();
            var effects = modules.Select(offer => ((WeaponModuleData)settings.ArmoryCatalog.FindItem(offer.Id)).Effect).ToList();
            CollectionAssert.AreEquivalent(System.Enum.GetValues(typeof(ModuleEffect)), effects);
            foreach (ArmoryOffer module in modules)
            {
                Assert.IsFalse(module.ForSale);
                Assert.IsNotEmpty(module.Stats);
                Assert.IsFalse(CampaignArmory.IsListed(state, module, string.Empty), "cachée tant que la base n'en a pas");
            }
            CollectionAssert.AreEquivalent(modules.Select(offer => offer.Id), settings.ModuleRules.Ids);
        }

        [Test]
        public void ASoldier_MountsAModule_AndGivesItBack()
        {
            SoldierRecord soldier = state.soldiers[0];
            Assert.AreEqual(EquipCheck.NotInStock, CampaignArmory.TryEquip(state, soldier.id, EquipmentSlot.Module, "Module_Scope", armory, true));
            CampaignArmory.AddStock(state, "Module_Scope", 1);
            CampaignArmory.AddStock(state, "Module_Stock", 1);
            Assert.AreEqual(EquipCheck.UnknownItem, CampaignArmory.TryEquip(state, soldier.id, EquipmentSlot.Item, "Module_Scope", armory, true));
            Assert.AreEqual(EquipCheck.Ok, CampaignArmory.TryEquip(state, soldier.id, EquipmentSlot.Module, "Module_Scope", armory, true));
            Assert.AreEqual(1, CampaignModules.CountOwned(state, "Module_Scope"));
            StringAssert.StartsWith("Pièce d'arme : Lunette de précision", CampaignArmory.FormatSlotLine(soldier, EquipmentSlot.Module, armory));
            StringAssert.EndsWith(" · Lunette de précision", CampaignArmory.FormatEquipment(soldier, armory));
            Assert.AreEqual(EquipCheck.Ok, CampaignArmory.TryEquip(state, soldier.id, EquipmentSlot.Module, "Module_Stock", armory, true));
            Assert.AreEqual(1, CampaignArmory.GetStock(state, "Module_Scope"), "l'ancienne retourne à l'armurerie");
            CampaignState copy = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.AreEqual("Module_Stock", copy.soldiers[0].moduleId);
            CampaignArmory.ReturnEquipment(state, soldier);
            Assert.AreEqual(1, CampaignArmory.GetStock(state, "Module_Stock"));
            Assert.IsEmpty(soldier.moduleId);
        }

        [Test]
        public void BestEquipment_MountsTheSpareModules()
        {
            CampaignArmory.EnsureSquad(state, 4);
            CampaignSquadSetup.EquipBest(state, armory, true, out _);
            Assert.IsFalse(CampaignSquadSetup.HasBetterGear(state, armory));
            CampaignArmory.AddStock(state, "Module_Loader", 1);
            Assert.IsTrue(CampaignSquadSetup.HasBetterGear(state, armory));
            Assert.AreEqual(1, CampaignSquadSetup.EquipBest(state, armory, true, out int borrowed));
            Assert.AreEqual(0, borrowed);
            Assert.AreEqual(1, state.soldiers.Count(soldier => soldier.moduleId == "Module_Loader"));
        }

        [Test]
        public void OfficersAndCaches_LeaveModules()
        {
            ModuleRules rules = settings.ModuleRules;
            Assert.AreEqual(0, CampaignModules.GetChance(Report(("jaffa", 5)), rules));
            Assert.AreEqual(rules.OfficerChance, CampaignModules.GetChance(Report(("jaffa", 5), ("officier", 1)), rules));
            Assert.AreEqual(100, CampaignModules.GetChance(Report(("ashrak", 1)), rules));
            MissionReport looted = Report();
            looted.cacheNaquadah = 3;
            looted.cacheTrinium = 3;
            Assert.AreEqual(rules.CacheChance * 2, CampaignModules.GetChance(looted, rules));

            // Aussi souvent que le réglage, toujours pareil pour une même mission, et d'abord les pièces que la base n'a pas.
            int found = 0;
            CampaignArmory.AddStock(state, "Module_Scope", 1);
            for (int seed = 0; seed < 2000; seed++)
            {
                string id = CampaignModules.Draw(state, looted, rules, seed);
                Assert.AreEqual(id, CampaignModules.Draw(state, looted, rules, seed));
                Assert.AreNotEqual("Module_Scope", id);
                found += id.Length > 0 ? 1 : 0;
            }
            Assert.AreEqual(rules.CacheChance * 2, found / 20f, 4f);
            Assert.IsEmpty(CampaignModules.Draw(state, Report(("jaffa", 5)), rules, 3));
        }

        [Test]
        public void Effects_BelongToTheMainWeapon()
        {
            GameObject scout = NewSoldier(NewModule(ModuleEffect.LongRangeAim, 10));
            Unit unit = scout.GetComponent<Unit>();
            Assert.AreEqual(0, UnitWeaponModule.GetAimBonus(unit, 10f, out _));
            Assert.AreEqual(10, UnitWeaponModule.GetAimBonus(unit, 10.5f, out string label));
            Assert.AreEqual("Essai", label);
            Assert.AreEqual(0, UnitWeaponModule.Get(unit, ModuleEffect.Critical));

            var main = ScriptableObject.CreateInstance<WeaponData>();
            var pistol = ScriptableObject.CreateInstance<WeaponData>();
            created.Add(main);
            created.Add(pistol);
            scout.AddComponent<Combatant>().Configure(main, 70);
            UnitSidearm.Equip(scout, main, pistol);
            Assert.IsTrue(scout.GetComponent<UnitSidearm>().TrySwap());
            Assert.AreEqual(0, UnitWeaponModule.GetAimBonus(unit, 15f, out _), "l'arme de poing est en main");
        }

        [Test]
        public void FreeReloads_AreCounted()
        {
            GameObject soldier = NewSoldier(NewModule(ModuleEffect.FreeReload, 2));
            Unit unit = soldier.GetComponent<Unit>();
            Assert.AreEqual(0, ReloadController.GetCost(unit));
            Assert.IsTrue(UnitWeaponModule.TryUseFreeReload(unit));
            Assert.AreEqual(1, UnitWeaponModule.GetFreeReloads(unit));
            Assert.IsTrue(UnitWeaponModule.TryUseFreeReload(unit));
            Assert.IsFalse(UnitWeaponModule.TryUseFreeReload(unit));
            Assert.AreEqual(ReloadController.ReloadActionCost, ReloadController.GetCost(unit));
            soldier.GetComponent<UnitWeaponModule>().RestoreState(1);
            Assert.AreEqual(1, UnitWeaponModule.GetFreeReloads(unit));
            UnitWeaponModule.Mount(soldier, null);
            Assert.AreEqual(0, UnitWeaponModule.GetFreeReloads(unit));
        }

        [Test]
        public void ShotTexts_SayGrazeOrCritical()
        {
            var miss = new ShotResult(false, 0, 88);
            ShotResult graze = miss.AsGraze(1);
            Assert.IsTrue(graze.IsHit);
            Assert.IsTrue(graze.IsGraze);
            Assert.AreEqual("Éraflure −1", FloatingTextView.FormatShotText(graze));
            ShotResult execution = new ShotResult(true, 3, 12).AsExecution(9);
            Assert.AreEqual(9, execution.HealthDamage);
            Assert.IsTrue(execution.IsCritical);
        }
    }
}
