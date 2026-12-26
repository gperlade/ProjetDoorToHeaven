using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Seconde arme (étape 82) : changement gratuit, munitions séparées, chargeur unique, armurerie, textes.</summary>
    public sealed class SidearmTests
    {
        private const string Rifle = "Weapon_StandardRifle";
        private const string Pistol = "Weapon_Sidearm";
        private const string Zat = "Weapon_Zat";

        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in created)
            {
                Object.DestroyImmediate(item);
            }
            created.Clear();
        }

        private T Track<T>(T item) where T : Object
        {
            created.Add(item);
            return item;
        }

        private GameObject NewSoldier(WeaponData main)
        {
            GameObject soldier = Track(new GameObject("Soldier"));
            soldier.AddComponent<Unit>();
            soldier.AddComponent<Combatant>().Configure(main, 70);
            soldier.AddComponent<UnitAmmo>();
            return soldier;
        }

        private static void Shoot(UnitAmmo ammo, int shots)
        {
            for (int i = 0; i < shots; i++)
            {
                Assert.IsTrue(ammo.TrySpend());
            }
        }

        [Test]
        public void Swap_KeepsTheRoundsOfEachWeapon_AndTheSidearmCannotBeReloaded()
        {
            WeaponData main = Track(ScriptableObject.CreateInstance<WeaponData>()), pistol = Track(ScriptableObject.CreateInstance<WeaponData>());
            GameObject soldier = NewSoldier(main);
            UnitSidearm.Equip(soldier, main, pistol);
            var arms = soldier.GetComponent<UnitSidearm>();
            var ammo = soldier.GetComponent<UnitAmmo>();
            var combatant = soldier.GetComponent<Combatant>();
            Assert.IsFalse(arms.IsInHand);
            Assert.AreSame(pistol, arms.Stowed);
            Assert.AreEqual(4, arms.StowedRounds);

            Shoot(ammo, 4);
            Assert.IsTrue(ammo.IsReloadable);
            Assert.IsTrue(arms.CanSwap);
            Assert.IsTrue(arms.TrySwap());
            Assert.AreSame(pistol, combatant.Weapon);
            Assert.AreSame(main, arms.Stowed);
            Assert.AreEqual(4, ammo.Current, "l'arme de poing est pleine");
            Assert.AreEqual(0, arms.StowedRounds, "le fusil reste vide");
            Assert.IsFalse(ammo.IsReloadable);

            Shoot(ammo, 3);
            arms.TrySwap();
            Assert.AreSame(main, combatant.Weapon);
            Assert.IsTrue(ammo.IsEmpty);
            ammo.Reload();
            Assert.AreEqual(1, arms.StowedRounds, "recharger le fusil ne recharge pas l'arme de poing");

            arms.TrySwap();
            Shoot(ammo, 1);
            Assert.IsTrue(arms.CanSwap, "on peut toujours reprendre l'arme principale");
            arms.TrySwap();
            Assert.IsFalse(arms.CanSwap, "l'arme de poing est vide pour le reste de la mission");
            Assert.AreEqual(4, ammo.Current);
        }

        [Test]
        public void SavedState_PutsTheSameWeaponBackInHand()
        {
            WeaponData main = Track(ScriptableObject.CreateInstance<WeaponData>()), pistol = Track(ScriptableObject.CreateInstance<WeaponData>());
            GameObject first = NewSoldier(main), second = NewSoldier(main);
            UnitSidearm.Equip(first, main, pistol);
            UnitSidearm.Equip(second, main, pistol);
            Shoot(first.GetComponent<UnitAmmo>(), 3);
            first.GetComponent<UnitSidearm>().TrySwap();
            Shoot(first.GetComponent<UnitAmmo>(), 1);

            var arms = second.GetComponent<UnitSidearm>();
            arms.RestoreState(true, first.GetComponent<UnitSidearm>().SavedStowedRounds);
            second.GetComponent<UnitAmmo>().RestoreState(first.GetComponent<UnitAmmo>().SavedRounds);
            Assert.AreSame(pistol, second.GetComponent<Combatant>().Weapon);
            Assert.AreEqual(3, second.GetComponent<UnitAmmo>().Current);
            Assert.AreEqual(1, arms.StowedRounds);
            Assert.IsFalse(second.GetComponent<UnitAmmo>().IsReloadable);
        }

        [Test]
        public void Class_GivesItsSidearm_AndTheEquipmentReplacesIt()
        {
            WeaponData main = Track(ScriptableObject.CreateInstance<WeaponData>()), pistol = Track(ScriptableObject.CreateInstance<WeaponData>());
            WeaponData zat = Track(ScriptableObject.CreateInstance<WeaponData>());
            var data = Track(ScriptableObject.CreateInstance<SoldierClassData>());
            data.Configure("Soldat", 5, main);
            data.SetSidearm(pistol);
            GameObject soldier = NewSoldier(main);
            var unitClass = soldier.AddComponent<UnitClass>();
            unitClass.Configure(data);
            var arms = soldier.GetComponent<UnitSidearm>();
            Assert.AreSame(pistol, arms.Stowed);

            unitClass.SetEquipment(null, null, zat);
            Assert.AreSame(main, soldier.GetComponent<Combatant>().Weapon);
            Assert.AreSame(zat, arms.Stowed);

            unitClass.SetEquipment(null, null);
            Assert.IsFalse(arms.HasSidearm, "prisonnier libéré : une seule arme");
            Assert.IsFalse(arms.TrySwap());
        }

        // ------------------------------------------------------------------
        // Armurerie
        // ------------------------------------------------------------------

        private static ArmoryRules Rules()
        {
            var offers = new List<ArmoryOffer>
            {
                new ArmoryOffer(Rifle, EquipmentSlot.Weapon, "Fusil standard", 25000, 2, WeaponCategory.Rifle, "2–4 dégâts, portée 20"),
                new ArmoryOffer(Pistol, EquipmentSlot.Weapon, "Arme de poing", 10000, 1, WeaponCategory.Sidearm, "2–3 dégâts, portée 12"),
                new ArmoryOffer(Zat, EquipmentSlot.Weapon, "Zat'nik'tel", 0, 1, WeaponCategory.Sidearm, "1 dégât, portée 12")
            };
            return new ArmoryRules(offers, classId => new[] { classId == "Class_Archeologue" ? WeaponCategory.Sidearm : WeaponCategory.Rifle },
                classId => classId == "Class_Archeologue" ? Pistol : Rifle, null, string.Empty, 4,
                classId => classId == "Class_Archeologue" ? string.Empty : Pistol);
        }

        private static CampaignState NewState()
        {
            CampaignState state = CampaignRules.CreateNew(1000000, 2027, 1, 1,
                new List<(string, string)> { ("Alpha", "Class_Jaffa"), ("Bravo", "Class_Archeologue") });
            CampaignArmory.EnsureArmory(state, Rules());
            return state;
        }

        [Test]
        public void Armory_EverySoldierGetsASidearm_ExceptTheArchaeologist()
        {
            CampaignState state = NewState();
            Assert.AreEqual(Pistol, state.soldiers[0].sidearmId);
            Assert.AreEqual(string.Empty, state.soldiers[1].sidearmId, "son arme principale est déjà une arme de poing");
            Assert.AreEqual(1, CampaignArmory.GetStock(state, Pistol), "offerte : le stock ne change pas");

            state.soldiers[0].sidearmId = null; // ancienne partie, enregistrée avant l'étape 82
            CampaignArmory.EnsureArmory(state, Rules());
            Assert.AreEqual(Pistol, state.soldiers[0].sidearmId);
        }

        [Test]
        public void Armory_AnyClassMayCarryAZat_AsASecondWeaponOnly()
        {
            CampaignState state = NewState();
            ArmoryRules rules = Rules();
            int jaffa = state.soldiers[0].id, archaeologist = state.soldiers[1].id;
            Assert.AreEqual(EquipCheck.CategoryNotAllowed, CampaignArmory.CheckEquip(state, jaffa, EquipmentSlot.Weapon, Zat, rules, true));
            Assert.AreEqual(EquipCheck.UnknownItem, CampaignArmory.CheckEquip(state, jaffa, EquipmentSlot.Sidearm, Rifle, rules, true), "un fusil n'est pas une seconde arme");
            Assert.AreEqual(EquipCheck.WeaponRequired, CampaignArmory.CheckEquip(state, jaffa, EquipmentSlot.Sidearm, string.Empty, rules, true));
            Assert.AreEqual(EquipCheck.Ok, CampaignArmory.TryEquip(state, jaffa, EquipmentSlot.Sidearm, Zat, rules, true));
            Assert.AreEqual(2, CampaignArmory.GetStock(state, Pistol), "l'ancienne est rangée à l'armurerie");
            Assert.AreEqual(EquipCheck.NotInStock, CampaignArmory.CheckEquip(state, archaeologist, EquipmentSlot.Sidearm, Zat, rules, true));
            Assert.AreEqual(EquipCheck.Ok, CampaignArmory.TryEquip(state, archaeologist, EquipmentSlot.Sidearm, Pistol, rules, true));
            Assert.AreEqual(EquipCheck.Ok, CampaignArmory.TryEquip(state, archaeologist, EquipmentSlot.Sidearm, string.Empty, rules, true));

            Assert.AreEqual("Fusil standard + Zat'nik'tel · sans armure · sans objet", CampaignArmory.FormatEquipment(state.soldiers[0], rules));
            Assert.AreEqual("Seconde arme : Zat'nik'tel (1 dégât, portée 12)", CampaignArmory.FormatSlotLine(state.soldiers[0], EquipmentSlot.Sidearm, rules));
            Assert.AreEqual("Seconde arme : aucune", CampaignArmory.FormatSlotLine(state.soldiers[1], EquipmentSlot.Sidearm, rules));

            CampaignArmory.ReturnEquipment(state, state.soldiers[0]);
            Assert.AreEqual(1, CampaignArmory.GetStock(state, Zat));
            Assert.AreEqual(string.Empty, state.soldiers[0].sidearmId);
        }

        [Test]
        public void Texts_ShowTheOtherWeapon()
        {
            StringAssert.Contains("PRENDRE : ZAT'NIK'TEL   3/3", SidearmHud.FormatLabel("Zat'nik'tel", 3, 3, false));
            StringAssert.Contains("∞", SidearmHud.FormatLabel("Lance Jaffa", 4, 4, true));
            StringAssert.Contains("VIDE", SidearmHud.FormatLabel("Arme de poing", 0, 6, false));
            StringAssert.Contains("rangez-la", TacticalHud.FormatAmmo(true, 0, 6, false, false));
            StringAssert.Contains("rechargez", TacticalHud.FormatAmmo(true, 0, 6));
        }

        [Test]
        public void StandardClasses_CarryAWeaponOfTheRightCategory()
        {
#if UNITY_EDITOR
            foreach (string name in new[] { "Class_Soldat", "Class_Scientifique", "Class_Jaffa", "Class_Archeologue" })
            {
                var data = UnityEditor.AssetDatabase.LoadAssetAtPath<SoldierClassData>($"Assets/Data/Classes/{name}.asset");
                Assert.IsNotNull(data, name);
                Assert.AreEqual(name != "Class_Archeologue", data.Sidearm != null, name);
                Assert.IsTrue(data.Sidearm == null || data.Sidearm.Category == WeaponCategory.Sidearm, name);
            }
#endif
        }
    }
}
