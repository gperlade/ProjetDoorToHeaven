using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Classes des soldats et particularités des armes (GameDesign, section « Classes et compétences »).</summary>
    public sealed class SoldierClassTests
    {
        private GameObject soldierObject;
        private WeaponData baseWeapon;
        private WeaponData classWeapon;
        private SoldierClassData classData;

        [SetUp]
        public void SetUp()
        {
            baseWeapon = ScriptableObject.CreateInstance<WeaponData>();
            classWeapon = ScriptableObject.CreateInstance<WeaponData>();
            classData = ScriptableObject.CreateInstance<SoldierClassData>();
            soldierObject = new GameObject("Soldier");
            soldierObject.AddComponent<Unit>();
            soldierObject.AddComponent<Health>();
            soldierObject.AddComponent<Combatant>().Configure(baseWeapon, 70);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(soldierObject);
            Object.DestroyImmediate(baseWeapon);
            Object.DestroyImmediate(classWeapon);
            Object.DestroyImmediate(classData);
        }

        [Test]
        public void Class_AppliesHealthAndWeapon()
        {
            classData.Configure("Jaffa", 7, classWeapon);

            UnitClass unitClass = soldierObject.AddComponent<UnitClass>();
            unitClass.Configure(classData);

            Assert.AreEqual("Jaffa", unitClass.DisplayName);
            Assert.AreEqual(7, soldierObject.GetComponent<Health>().Max);
            Assert.AreEqual(7, soldierObject.GetComponent<Health>().Current);
            Assert.AreSame(classWeapon, soldierObject.GetComponent<Combatant>().Weapon);
            Assert.AreEqual(70, soldierObject.GetComponent<Combatant>().Aim, "La précision ne dépend pas de la classe.");
        }

        [Test]
        public void Equipment_ReplacesTheClassWeapon()
        {
            classData.Configure("Jaffa", 7, classWeapon);
            UnitClass unitClass = soldierObject.AddComponent<UnitClass>();
            unitClass.Configure(classData);

            unitClass.SetEquipment(baseWeapon, null);
            Assert.AreSame(baseWeapon, soldierObject.GetComponent<Combatant>().Weapon, "Arme choisie à la préparation de l'équipe.");

            unitClass.SetEquipment(null, null);
            Assert.AreSame(classWeapon, soldierObject.GetComponent<Combatant>().Weapon, "Sans arme choisie : celle de la classe.");
        }

        [Test]
        public void Class_DoesNotHealADamagedUnit()
        {
            Health health = soldierObject.GetComponent<Health>();
            health.TakeDamage(2);
            classData.Configure("Jaffa", 7, classWeapon);

            soldierObject.AddComponent<UnitClass>().Configure(classData);

            Assert.AreEqual(3, health.Current, "Un soldat déjà blessé garde ses points de vie.");
        }

        [Test]
        public void Weapon_DefaultTraitsAreNeutral()
        {
            Assert.IsFalse(baseWeapon.InfiniteAmmo);
            Assert.AreEqual(0, baseWeapon.AimModifier);
            Assert.AreEqual(0, baseWeapon.GetCloseRangeBonus(1f));
        }

        [Test]
        public void Weapon_CloseRangeBonusStopsBeyondItsDistance()
        {
            classWeapon.ConfigureTraits(6, 10, false, 0, 10, 6f);

            Assert.AreEqual(10, classWeapon.GetCloseRangeBonus(1f));
            Assert.AreEqual(10, classWeapon.GetCloseRangeBonus(6f), "6 cases comprises.");
            Assert.AreEqual(0, classWeapon.GetCloseRangeBonus(6.5f));
            Assert.AreEqual(6, classWeapon.MagazineSize);
        }

        [Test]
        public void InfiniteAmmo_NeverEmptiesAndNeverNeedsReloading()
        {
            classWeapon.ConfigureTraits(1, 10, true, -10, 0, 6f);
            soldierObject.GetComponent<Combatant>().SetWeapon(classWeapon);
            UnitAmmo ammo = soldierObject.AddComponent<UnitAmmo>();

            for (int i = 0; i < 10; i++)
            {
                Assert.IsTrue(ammo.TrySpend(), $"Tir {i + 1}.");
            }

            Assert.IsTrue(ammo.IsInfinite);
            Assert.IsFalse(ammo.IsEmpty);
            Assert.IsTrue(ammo.IsFull, "Chargeur toujours plein : le rechargement n'est jamais proposé.");
            Assert.IsTrue(UnitAmmo.HasAmmo(soldierObject.GetComponent<Unit>()));
        }

        [Test]
        public void HitChance_IncludesWeaponAimModifierAndCloseRangeBonus()
        {
            var modifiers = new System.Collections.Generic.List<HitModifier>();

            int staff = HitChanceCalculator.Calculate(70, CoverLevel.None, 0f, modifiers, weaponAimModifier: -10, weaponLabel: "Lance Jaffa");
            Assert.AreEqual(60, staff);
            Assert.IsTrue(modifiers.Exists(m => m.Label == "Lance Jaffa" && m.Value == -10));

            int sidearm = HitChanceCalculator.Calculate(70, CoverLevel.Partial, 0f, modifiers, closeRangeBonus: 10);
            Assert.AreEqual(60, sidearm, "70 − 20 (couverture partielle) + 10 (courte portée).");
            Assert.IsTrue(modifiers.Exists(m => m.Label == HitChanceCalculator.CloseRangeLabel && m.Value == 10));
        }

        [Test]
        public void Hud_FormatsInfiniteAmmoAndClassName()
        {
            Assert.AreEqual("Munitions : ∞", TacticalHud.FormatAmmo(true, 1, 1, infinite: true));
            Assert.AreEqual("Munitions : 3/4", TacticalHud.FormatAmmo(true, 3, 4));
            StringAssert.Contains("JAFFA", TacticalHud.FormatClassName("Jaffa"));
            Assert.AreEqual(string.Empty, TacticalHud.FormatClassName(null));
        }
    }
}
