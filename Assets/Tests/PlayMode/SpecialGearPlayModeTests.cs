using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Skills;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Munitions spéciales, protections et trousse de secours en mission (étape 120).</summary>
    public sealed class SpecialGearPlayModeTests : MissionPlayModeTestBase
    {
        /// <summary>Tous les tirs touchent, dégâts les plus faibles, sans critique.</summary>
        private sealed class PlainHit : IRandomSource
        {
            private int calls;
            public int Range(int minInclusive, int maxExclusive) => maxExclusive == 100 && calls++ % 2 == 1 ? 99 : minInclusive;
        }

        private static ArmoryCatalog Catalog => Resources.FindObjectsOfTypeAll<CampaignSettings>()[0].ArmoryCatalog;

        private Unit soldier;
        private Unit comrade;
        private Unit enemy;

        /// <summary>Deux soldats côte à côte, un garde à 5 cases, sur une ligne dégagée.</summary>
        private IEnumerator Meet(string enemyType)
        {
            yield return StartMission(MissionType.Recovery, 4244, 2);
            RemoveEnemies(1);
            enemy = LastEnemy();
            SetType(enemy, enemyType);
            List<GridPosition> lane = FindOpenLane(7);
            List<Unit> squad = SquadUnits();
            soldier = squad[0];
            comrade = squad[1];
            for (int i = 2; i < squad.Count; i++)
            {
                squad[i].MarkEliminated();
            }
            Assert.IsTrue(soldier.PlaceAt(lane[1]));
            Assert.IsTrue(comrade.PlaceAt(lane[0]));
            Assert.IsTrue(enemy.PlaceAt(lane[6]));
            soldier.GetComponent<UnitActionPoints>().Refill();
            selection.Select(soldier);
            yield return null;
        }

        private static void Wear(Unit unit, string itemId)
        {
            UnitPerks perks = unit.TryGetComponent(out UnitPerks existing) ? existing : unit.gameObject.AddComponent<UnitPerks>();
            perks.Configure(((GearData)Catalog.FindItem(itemId)).Modifiers, null, string.Empty);
        }

        private ShotPrediction Aim(Unit target)
        {
            var prediction = new ShotPrediction();
            prediction.Compute(grid, soldier, soldier.GetComponent<Combatant>(), target);
            return prediction;
        }

        [UnityTest]
        public IEnumerator FragmentAmmo_HurtsMachinesOnly_WithBullets()
        {
            yield return Meet("canon");
            soldier.GetComponent<Combatant>().SetWeapon(Catalog.FindWeapon("Weapon_AssaultRifle"));
            int plain = Aim(enemy).MinDamage;
            Wear(soldier, "Gear_FragmentAmmo");
            Assert.AreEqual(plain + 2, Aim(enemy).MinDamage);
            soldier.GetComponent<Combatant>().SetWeapon(Catalog.FindWeapon("Weapon_JaffaStaff"));
            Assert.AreEqual(Catalog.FindWeapon("Weapon_JaffaStaff").MinDamage, Aim(enemy).MinDamage, "une lance n'a pas de balles");
            soldier.GetComponent<Combatant>().SetWeapon(Catalog.FindWeapon("Weapon_AssaultRifle"));
            SetType(enemy, "jaffa");
            Assert.AreEqual(plain, Aim(enemy).MinDamage, "un être vivant n'en souffre pas plus");
        }

        [UnityTest]
        public IEnumerator PiercingAmmo_DestroysTheArmorItHits()
        {
            yield return Meet("elite");
            enemy.GetComponent<Health>().SetMaxHealth(40);
            WeaponData rifle = Catalog.FindWeapon("Weapon_AssaultRifle");
            soldier.GetComponent<Combatant>().SetWeapon(rifle);
            var shots = Object.FindAnyObjectByType<ShotController>();
            shots.SetRandomSource(new PlainHit());
            var armor = enemy.GetComponent<UnitArmor>();
            int points = armor.Current;
            Assert.Greater(points, 0);
            Wear(soldier, "Gear_PiercingAmmo");
            Assert.IsTrue(shots.Fire(Aim(enemy)));
            Assert.AreEqual(Mathf.Max(0, points - rifle.MinDamage), armor.Current, "un point d'armure par dégât");
        }

        [UnityTest]
        public IEnumerator Protections_StopNishta_Stun_AndFear()
        {
            yield return Meet("jaffa");
            if (soldier.TryGetComponent(out UnitRank rank))
            {
                rank.Configure(0, false, "Soldat", "Sdt");
            }
            Assert.IsTrue(NishtaRules.CanAffect(soldier));
            Wear(soldier, "Gear_NishtaAntidote");
            Assert.IsFalse(NishtaRules.CanAffect(soldier));
            Assert.AreEqual(0, soldier.GetComponent<UnitMorale>().GetChance(comrade));
            Assert.IsFalse(UnitStun.IsImmune(soldier));

            Wear(soldier, "Gear_InsulatedLining");
            Assert.IsTrue(NishtaRules.CanAffect(soldier));
            Assert.IsTrue(UnitStun.IsImmune(soldier));
            Assert.IsFalse(soldier.GetComponent<UnitStun>().TryStun());
            Assert.AreEqual(2, soldier.GetComponent<UnitActionPoints>().Current, "il garde son tour");
            Assert.Greater(soldier.GetComponent<UnitMorale>().GetChance(comrade), 0, "mais il peut avoir peur");
        }

        [UnityTest]
        public IEnumerator Medkit_TreatsTheOneWhoNeedsItMost_Once()
        {
            yield return Meet("jaffa");
            var grenades = soldier.GetComponent<UnitGrenades>();
            grenades.SetLoadout((GrenadeData)Catalog.FindItem("Device_Medkit"));
            var controller = Object.FindAnyObjectByType<GrenadeController>();
            Assert.IsFalse(controller.CanStartGrenade, "personne n'est blessé");
            Assert.IsNull(controller.Patient);

            soldier.GetComponent<Health>().SetMaxHealth(10);
            comrade.GetComponent<Health>().SetMaxHealth(10);
            soldier.GetComponent<Health>().TakeDamage(2);
            comrade.GetComponent<Health>().TakeDamage(6);
            Assert.AreSame(comrade, controller.Patient);
            yield return null;
            yield return null;
            var button = GameObject.Find("GrenadeButton");
            StringAssert.Contains(comrade.DisplayName, button.GetComponentInChildren<UnityEngine.UI.Text>().text, "le bouton dit qui sera soigné");
            Assert.IsTrue(controller.TryStartGrenade());
            Assert.IsFalse(controller.IsChoosing, "rien à viser");
            Assert.AreEqual(8, comrade.GetComponent<Health>().Current);
            Assert.AreEqual(8, soldier.GetComponent<Health>().Current);
            Assert.AreEqual(1, soldier.GetComponent<UnitActionPoints>().Current);
            Assert.IsFalse(controller.CanStartGrenade, "une fois par mission");
        }

        [UnityTest]
        public IEnumerator Medkit_PutsADownedComradeBackOnHisFeet()
        {
            yield return Meet("jaffa");
            soldier.GetComponent<UnitGrenades>().SetLoadout((GrenadeData)Catalog.FindItem("Device_Medkit"));
            soldier.GetComponent<Health>().TakeDamage(1);
            Down(comrade);
            yield return null;
            var controller = Object.FindAnyObjectByType<GrenadeController>();
            Assert.AreSame(comrade, controller.Patient, "un soldat à terre passe avant un blessé");
            Assert.IsTrue(controller.TryStartGrenade());
            Assert.IsFalse(comrade.IsDowned);
            Assert.AreEqual(Mathf.Min(4, comrade.GetComponent<Health>().Max), comrade.GetComponent<Health>().Current);
        }
    }
}
