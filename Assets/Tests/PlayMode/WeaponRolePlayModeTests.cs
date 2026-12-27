using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests.PlayMode
{
    /// <summary>Une arme par rôle, en mission (étape 132).</summary>
    public sealed class WeaponRolePlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheSniper_ShootsOncePerTurn_VeryFar_AtWhatTheSquadSees()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 4242);
            state.soldiers[0].weaponId = "Weapon_SniperRifle";
            state.soldiers[0].sidearmId = "Weapon_Sidearm";
            state.soldiers[1].weaponId = "Weapon_P90";
            yield return StartMission(MissionType.Elimination, 4242, 1, plan => plan.environmentId = EnvironmentChoice.Desert);
            var targeting = Object.FindAnyObjectByType<TargetingController>();
            var vision = Object.FindAnyObjectByType<SquadVision>();
            Unit sniper = SquadUnits()[0], scout = SquadUnits()[1];
            Assert.AreEqual("Weapon_SniperRifle", sniper.GetComponent<Combatant>().Weapon.name);
            Assert.AreEqual(sniper.GetComponent<UnitMovement>().MovementRange + 1, scout.GetComponent<UnitMovement>().MovementRange, "le P90 est léger");

            RemoveEnemies(1);
            Unit enemy = LastEnemy();
            enemy.GetComponent<Health>().SetMaxHealth(60);
            List<GridPosition> lane = FindOpenLane(26);
            Assert.IsTrue(sniper.PlaceAt(lane[0]));
            Assert.IsTrue(enemy.PlaceAt(lane[25]));
            PlaceNextTo(scout, lane[0]);
            vision.Refresh();
            selection.Select(sniper);
            var points = sniper.GetComponent<UnitActionPoints>();
            points.Refill();
            yield return null;

            // À 25 cases, personne ne voit l'ennemi : la lunette ne le trahit pas.
            Assert.IsFalse(UnitVisibility.IsVisibleToPlayer(enemy));
            Assert.IsTrue(targeting.TryStartAiming());
            Assert.AreEqual(30f, targeting.WeaponRange, 0.01f);
            Assert.IsEmpty(targeting.VisibleTargets);
            targeting.CancelAiming();
            yield return null;

            // Un éclaireur le voit : le tir part, et prend tout le tour.
            Assert.IsTrue(scout.PlaceAt(new GridPosition(lane[12].X, lane[12].Z + 1)) || scout.PlaceAt(new GridPosition(lane[12].X, lane[12].Z - 1)));
            vision.Refresh();
            Assert.IsTrue(UnitVisibility.IsVisibleToPlayer(enemy));
            Assert.IsTrue(targeting.TryStartAiming());
            CollectionAssert.Contains(targeting.VisibleTargets, enemy);
            targeting.SelectTarget(enemy);
            int rounds = sniper.GetComponent<UnitAmmo>().Current;
            targeting.ConfirmForTests();
            Assert.AreEqual(0, points.Current);
            Assert.AreEqual(rounds - 1, sniper.GetComponent<UnitAmmo>().Current);
            yield return WaitUntil(() => !targeting.IsAiming, "le tir n'est pas fini");

            // Un seul point : ni tir, ni vigilance, ni tir en courant ; mais l'arme de poing tire.
            points.Refill();
            Assert.IsTrue(points.TrySpend(1));
            yield return null;
            selection.Select(sniper);
            Assert.IsFalse(targeting.CanStartAiming);
            Assert.IsFalse(Object.FindAnyObjectByType<OverwatchController>().CanStartOverwatch);
            Assert.IsTrue(Object.FindAnyObjectByType<SidearmController>().TrySwap());
            Assert.IsTrue(targeting.CanStartAiming, "le pistolet, lui, ne coûte qu'un point");
        }
    }
}
