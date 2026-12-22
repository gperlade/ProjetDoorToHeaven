using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Munitions et rechargement (GameDesign, section « Arsenal »).</summary>
    public sealed class AmmoTests
    {
        private GameObject soldierObject;
        private WeaponData weapon;

        [SetUp]
        public void SetUp()
        {
            weapon = ScriptableObject.CreateInstance<WeaponData>();
            soldierObject = new GameObject("Soldier");
            soldierObject.AddComponent<Unit>();
            soldierObject.AddComponent<Combatant>().Configure(weapon, 70);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(soldierObject);
            Object.DestroyImmediate(weapon);
        }

        [Test]
        public void Weapon_DefaultMagazineHoldsFourShots()
        {
            Assert.AreEqual(4, weapon.MagazineSize);
        }

        [Test]
        public void Ammo_StartsWithAFullMagazine()
        {
            UnitAmmo ammo = soldierObject.AddComponent<UnitAmmo>();

            Assert.AreEqual(4, ammo.Max);
            Assert.AreEqual(4, ammo.Current);
            Assert.IsTrue(ammo.IsFull);
            Assert.IsFalse(ammo.IsEmpty);
        }

        [Test]
        public void Ammo_EachShotSpendsOneUntilEmpty()
        {
            UnitAmmo ammo = soldierObject.AddComponent<UnitAmmo>();
            int notifications = 0;
            ammo.Changed += changed => notifications++;

            for (int i = 0; i < 4; i++)
            {
                Assert.IsTrue(ammo.TrySpend(), $"Tir {i + 1}.");
            }

            Assert.AreEqual(0, ammo.Current);
            Assert.IsTrue(ammo.IsEmpty);
            Assert.IsFalse(ammo.TrySpend(), "Chargeur vide : pas de 5e tir.");
            Assert.AreEqual(0, ammo.Current);
            Assert.AreEqual(4, notifications, "Un avertissement par tir réussi, aucun pour le tir refusé.");
        }

        [Test]
        public void Ammo_ReloadRefillsTheMagazine()
        {
            UnitAmmo ammo = soldierObject.AddComponent<UnitAmmo>();
            ammo.TrySpend();
            ammo.TrySpend();

            ammo.Reload();

            Assert.AreEqual(4, ammo.Current);
            Assert.IsTrue(ammo.IsFull);
        }

        [Test]
        public void HasAmmo_FollowsTheMagazineAndToleratesMissingCounter()
        {
            Unit unit = soldierObject.GetComponent<Unit>();
            Assert.IsFalse(UnitAmmo.HasAmmo(null), "Pas de personnage.");
            Assert.IsTrue(UnitAmmo.HasAmmo(unit), "Sans compteur de munitions : munitions illimitées.");

            UnitAmmo ammo = soldierObject.AddComponent<UnitAmmo>();
            Assert.IsTrue(UnitAmmo.HasAmmo(unit));
            for (int i = 0; i < 4; i++)
            {
                ammo.TrySpend();
            }
            Assert.IsFalse(UnitAmmo.HasAmmo(unit), "Chargeur vide.");
        }

        [Test]
        public void Guard_ReloadsInsteadOfShootingWithAnEmptyMagazine()
        {
            Assert.AreEqual(EnemyActionKind.Reload, EnemyDecisionMaker.ReloadIfMagazineEmpty(EnemyActionKind.Shoot, false));
            Assert.AreEqual(EnemyActionKind.Shoot, EnemyDecisionMaker.ReloadIfMagazineEmpty(EnemyActionKind.Shoot, true));
            Assert.AreEqual(EnemyActionKind.SeekCover, EnemyDecisionMaker.ReloadIfMagazineEmpty(EnemyActionKind.SeekCover, false),
                "Il se met d'abord à couvert, il rechargera ensuite.");
            Assert.AreEqual(EnemyActionKind.Advance, EnemyDecisionMaker.ReloadIfMagazineEmpty(EnemyActionKind.Advance, false));
            Assert.AreEqual(EnemyActionKind.EndTurn, EnemyDecisionMaker.ReloadIfMagazineEmpty(EnemyActionKind.EndTurn, false));
        }

        [Test]
        public void Texts_AmmoLineAndReloadAnnouncement()
        {
            Assert.AreEqual("Munitions : 3/4", TacticalHud.FormatAmmo(true, 3, 4));
            StringAssert.StartsWith("Munitions : 0/4", TacticalHud.FormatAmmo(true, 0, 4));
            StringAssert.Contains("rechargez (4)", TacticalHud.FormatAmmo(true, 0, 4));
            Assert.AreEqual("Munitions : —", TacticalHud.FormatAmmo(false, 0, 0));
            Assert.AreEqual("Garde A recharge", EnemyActionAnnouncer.FormatReload("Garde A"));
        }
    }
}
