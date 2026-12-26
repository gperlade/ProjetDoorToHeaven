using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Seconde arme (étape 82), en mode Play : bouton, changement gratuit, visée, pas de rechargement, sauvegarde en mission.</summary>
    public sealed class SidearmPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Swap_IsFree_WorksWhileAiming_AndSurvivesASave()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 4242);
            state.soldiers[0].sidearmId = "Weapon_Zat";
            yield return StartMission(MissionType.Elimination, 4242);
            var sidearms = Object.FindAnyObjectByType<SidearmController>();
            var reload = Object.FindAnyObjectByType<ReloadController>();
            var targeting = Object.FindAnyObjectByType<TargetingController>();
            var hud = Object.FindAnyObjectByType<SidearmHud>();
            Assert.IsNotNull(sidearms);
            Assert.IsNotNull(hud);

            Unit soldier = SquadUnits()[0];
            RemoveEnemies(1);
            Unit enemy = LastEnemy();
            List<Grid.GridPosition> lane = FindOpenLane(5);
            Assert.IsTrue(soldier.PlaceAt(lane[0]));
            Assert.IsTrue(enemy.PlaceAt(lane[lane.Count - 1]));
            Object.FindAnyObjectByType<Vision.SquadVision>().Refresh();
            selection.Select(soldier);
            soldier.GetComponent<UnitActionPoints>().Refill();
            yield return null;
            yield return null;
            Assert.IsTrue(hud.Button.gameObject.activeSelf);
            Assert.IsTrue(hud.Button.interactable);
            StringAssert.Contains("ZAT'NIK'TEL   3/3", hud.Button.GetComponentInChildren<UnityEngine.UI.Text>().text);

            var combatant = soldier.GetComponent<Combatant>();
            var ammo = soldier.GetComponent<UnitAmmo>();
            WeaponData main = combatant.Weapon;
            hud.Button.onClick.Invoke();
            Assert.AreEqual("Weapon_Zat", combatant.Weapon.name);
            Assert.AreEqual(2, soldier.GetComponent<UnitActionPoints>().Current, "changer d'arme est gratuit");

            // Pendant la visée : la visée reprend avec l'autre arme.
            Assert.IsTrue(targeting.TryStartAiming());
            float zatRange = targeting.WeaponRange;
            Assert.IsTrue(sidearms.TrySwap());
            Assert.IsTrue(targeting.IsAiming);
            Assert.AreSame(main, combatant.Weapon);
            Assert.Greater(targeting.WeaponRange, zatRange);
            Assert.IsTrue(sidearms.TrySwap());
            targeting.CancelAiming();
            yield return null;

            // Une charge en moins : le zat ne se recharge pas.
            Assert.IsTrue(ammo.TrySpend());
            Assert.IsFalse(reload.CanReload);
            soldier.GetComponent<UnitActionPoints>().SpendAll();
            Assert.IsFalse(sidearms.CanSwap, "plus de point d'action");
            soldier.GetComponent<UnitActionPoints>().Refill();
            string soldierName = soldier.name;

            CampaignSaveSystem saves = CampaignSaveSystem.CreateDefault();
            SaveHeader header = CampaignSession.QuickSave(saves);
            Assert.IsNotNull(header);
            Assert.IsTrue(CampaignSession.Load(saves, header.id));
            yield return SceneManager.LoadSceneAsync(MissionScene, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Unit restored = System.Array.Find(Object.FindObjectsByType<Unit>(), unit => unit.name == soldierName);
            Assert.AreEqual("Weapon_Zat", restored.GetComponent<Combatant>().Weapon.name);
            Assert.AreEqual(2, restored.GetComponent<UnitAmmo>().Current);
            Assert.IsFalse(restored.GetComponent<UnitAmmo>().IsReloadable);
            Assert.AreSame(main, restored.GetComponent<UnitSidearm>().Stowed);
        }
    }
}
