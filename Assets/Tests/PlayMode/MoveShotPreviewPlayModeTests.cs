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
    /// <summary>Chances de tir depuis la case survolée (étape 133) : ce qui est annoncé avant le déplacement est ce que donne la visée après.</summary>
    public sealed class MoveShotPreviewPlayModeTests : PointerPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheChanceAnnounced_IsTheOneOfTheShotAfterTheMove()
        {
            yield return StartMission(MissionType.Elimination, 5170, 1, plan => plan.site = SiteKind.None);
            Object.FindAnyObjectByType<CameraController>().enabled = false;
            view = Camera.main;
            moves = Object.FindAnyObjectByType<UnitMoveController>();
            var hud = Object.FindAnyObjectByType<MoveShotPreviewHud>();
            var targeting = Object.FindAnyObjectByType<TargetingController>();
            Assert.IsNotNull(hud);
            RemoveEnemies(1);
            Unit enemy = LastEnemy(), soldier = SquadUnits()[0];
            WeaponData pistol = Object.Instantiate(soldier.GetComponent<Combatant>().Weapon);
            pistol.ConfigureTraits(6, 10, false, 0, 10, 6f); // +10 de près, à portée depuis la case d'arrivée seulement
            soldier.GetComponent<Combatant>().SetWeapon(pistol);
            List<GridPosition> lane = FindOpenLane(12);
            Assert.IsTrue(soldier.PlaceAt(lane[0]));
            Assert.IsTrue(enemy.PlaceAt(lane[9]));
            Object.FindAnyObjectByType<SquadVision>().Refresh();
            soldier.GetComponent<UnitActionPoints>().Refill();
            yield return RefreshArea(soldier);

            yield return PointAt(grid.GridToWorld(lane[2]));
            Assert.AreEqual(1, hud.Entries.Count);
            yield return PointAt(grid.GridToWorld(lane[5]));
            Assert.AreEqual(lane[5], PreviewEnd());
            Assert.AreEqual(1, hud.Entries.Count);
            Assert.AreSame(enemy, hud.Entries[0].Enemy);
            int announced = hud.Entries[0].HitChance;
            Assert.IsTrue(hud.CanShootThere);
            Assert.IsTrue(hud.Labels[0].enabled);
            StringAssert.StartsWith(announced + " %", hud.Labels[0].text);

            // Trop loin pour tirer ensuite : la chance est grisée.
            int range = moves.CurrentArea.StepsPerAction;
            if (range + 1 < 9)
            {
                yield return PointAt(grid.GridToWorld(lane[range + 1]));
                Assert.IsFalse(hud.CanShootThere, "deux points pour y aller : plus rien pour tirer");
                StringAssert.StartsWith("<color=", hud.Labels[0].text);
                yield return PointAt(grid.GridToWorld(lane[5]));
            }

            yield return RightClick();
            yield return WaitUntil(() => !moves.IsAnyUnitMoving && soldier.GridPosition == lane[5], "le soldat n'est pas arrivé");
            Assert.IsTrue(targeting.TryStartAiming());
            Assert.IsEmpty(hud.Entries, "pendant la visée, le panneau suffit");
            targeting.SelectTarget(enemy);
            Assert.AreEqual(announced, targeting.Prediction.HitChance);
            Object.Destroy(pistol);
        }

        [Test]
        public void TheLabel_SaysFlankAndWhatIsUseless()
        {
            Assert.AreEqual("65 %", MoveShotPreviewHud.Format(new MoveShotPreviewHud.Entry(null, 65, false, false), true));
            StringAssert.Contains("80 % · flanc", MoveShotPreviewHud.Format(new MoveShotPreviewHud.Entry(null, 80, true, false), true));
            StringAssert.Contains("sans effet", MoveShotPreviewHud.Format(new MoveShotPreviewHud.Entry(null, 80, true, true), true));
        }
    }
}
