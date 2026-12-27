using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Ennemis en vue (étape 153), en mode Play : la rangée suit la partie, un clic vise ou montre, et une flèche indique ceux qui sont hors de l'image.</summary>
    public sealed class EnemiesInViewPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheRow_ShowsTheShot_AimsOnClick_AndAnArrowFollowsWhoLeavesThePicture()
        {
            yield return StartMission(MissionType.Elimination, 5170, 1, plan => plan.site = SiteKind.None);
            var hud = Object.FindAnyObjectByType<EnemiesInViewHud>();
            var targeting = Object.FindAnyObjectByType<TargetingController>();
            Assert.IsNotNull(hud);
            RemoveEnemies(1);
            Unit enemy = LastEnemy(), soldier = SquadUnits()[0];
            List<GridPosition> lane = FindOpenLane(12);
            Assert.IsTrue(soldier.PlaceAt(lane[0]));
            Assert.IsTrue(enemy.PlaceAt(lane[8]));
            Object.FindAnyObjectByType<SquadVision>().Refresh();
            soldier.GetComponent<UnitActionPoints>().Refill();
            selection.Select(soldier);
            yield return new WaitForSecondsRealtime(0.4f);

            Assert.AreEqual(1, hud.Entries.Count);
            Assert.AreSame(enemy, hud.Entries[0].Enemy);
            Assert.AreEqual(EnemiesInViewHud.Reach.Shootable, hud.Entries[0].Reach);
            Assert.AreEqual(8, hud.Entries[0].Distance);
            Assert.IsTrue(hud.Icons[0].gameObject.activeInHierarchy);
            int announced = hud.Entries[0].HitChance;
            StringAssert.Contains(announced + " % de le toucher", ActionHints.FormatEnemy(hud.Entries[0]));

            // La caméra regarde l'ennemi, puis ailleurs : une flèche apparaît.
            var cameraController = Object.FindAnyObjectByType<CameraController>();
            cameraController.enabled = false;
            Transform view = Camera.main.transform;
            view.position = enemy.transform.position + new Vector3(0f, 12f, -10f);
            view.LookAt(enemy.transform.position);
            yield return null;
            yield return null;
            Assert.AreEqual(0, hud.ShownArrows);
            view.rotation = Quaternion.LookRotation(Vector3.back + Vector3.down * 0.5f);
            yield return null;
            yield return null;
            Assert.AreEqual(1, hud.ShownArrows);
            StringAssert.Contains(TargetIconsHud.FormatTargetLetter(enemy.DisplayName), hud.Arrows[0].text);
            cameraController.enabled = true;

            // Clic : la visée s'ouvre sur lui, et la rangée laisse la place à celle de la visée.
            hud.Icons[0].Button.onClick.Invoke();
            Assert.IsTrue(targeting.IsAiming);
            Assert.AreSame(enemy, targeting.CurrentTarget);
            Assert.AreEqual(announced, targeting.Prediction.HitChance);
            yield return null;
            Assert.IsEmpty(hud.Entries);
            Assert.IsFalse(hud.Icons[0].gameObject.activeSelf);
            targeting.CancelAiming();

            // Plus de point d'action : le clic montre l'ennemi sans viser. L'arme trop courte est annoncée.
            soldier.GetComponent<UnitActionPoints>().TrySpend(2);
            yield return new WaitForSecondsRealtime(0.4f);
            hud.Icons[0].Button.onClick.Invoke();
            Assert.IsFalse(targeting.IsAiming);
            WeaponData shortWeapon = Object.Instantiate(soldier.GetComponent<Combatant>().Weapon);
            shortWeapon.Configure("Arme courte", 1, 2, 5f);
            soldier.GetComponent<Combatant>().SetWeapon(shortWeapon);
            hud.Refresh();
            Assert.AreEqual(EnemiesInViewHud.Reach.TooFar, hud.Entries[0].Reach);
            StringAssert.Contains("Hors de portée", ActionHints.FormatEnemy(hud.Entries[0]));

            Down(enemy);
            hud.Refresh();
            Assert.IsEmpty(hud.Entries, "un ennemi éliminé quitte la rangée");
            Object.Destroy(shortWeapon);
        }
    }
}
