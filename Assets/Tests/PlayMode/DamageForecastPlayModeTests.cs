using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Prévision des dégâts en mode Play (étape 131) : elle dit ce que l'attaque fait vraiment, et s'affiche sur la barre visée.</summary>
    public sealed class DamageForecastPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheForecast_IsWhatReallyHappens_AndTheBarShowsIt()
        {
            yield return StartMission(MissionType.Recovery, 4244, 2);
            RemoveEnemies(2);
            Unit enemy = Enemies()[0], other = Enemies()[1];
            SetType(enemy, "jaffa");
            var health = enemy.GetComponent<Health>();
            health.SetMaxHealth(200);

            // Bouclier, armure entière ou usée : la prévision et les dégâts sont toujours les mêmes.
            UnitEnergyShield shield = UnitEnergyShield.GetOrAdd(enemy);
            for (int damage = 1; damage <= 8; damage++)
            {
                foreach (bool destroys in new[] { false, true })
                {
                    foreach (int charge in new[] { 0, 3 })
                    {
                        if (charge > 0)
                        {
                            shield.Charge(charge);
                        }
                        enemy.GetComponent<UnitArmor>().RestoreState(2, damage % 3);
                        int before = health.Current;
                        DamageForecast forecast = DamageForecast.ForDamage(enemy, damage, destroys, false);
                        DamageRules.ApplyDamage(enemy, damage, destroys, false);
                        Assert.AreEqual(before - health.Current, forecast.Max, $"{damage} dégâts, bouclier {charge}, destructeur {destroys}");
                        while (shield.IsActive)
                        {
                            shield.Absorb(1);
                        }
                    }
                }
            }

            // Visée d'un tir : la barre de la cible clignote, pas celle des autres.
            health.SetMaxHealth(20);
            List<GridPosition> lane = FindOpenLane(9);
            Unit soldier = SquadUnits()[0];
            Assert.IsTrue(soldier.PlaceAt(lane[0]) && enemy.PlaceAt(lane[4]) && other.PlaceAt(lane[7]));
            Object.FindAnyObjectByType<DoorToHeaven.Vision.SquadVision>().Refresh();
            soldier.GetComponent<UnitActionPoints>().Refill();
            selection.Select(soldier);
            yield return null;
            var aim = Object.FindAnyObjectByType<TargetingController>();
            Assert.IsTrue(aim.TryStartAiming() && aim.SelectTarget(enemy));
            DamageForecast shot = DamageForecast.ForShot(aim.Prediction);
            Assert.Greater(shot.Max, 0);
            Assert.AreEqual(new Vector2Int(shot.Min, shot.Max), enemy.GetComponent<HealthBar>().Forecast);
            Assert.AreEqual(Vector2Int.zero, other.GetComponent<HealthBar>().Forecast);
            yield return null;
            aim.CancelAiming();
            Assert.AreEqual(Vector2Int.zero, enemy.GetComponent<HealthBar>().Forecast);

            // Presque mort : le panneau de visée le dit.
            health.TakeDamage(health.Current - 1);
            enemy.GetComponent<UnitArmor>().RestoreState(0, 0);
            yield return null;
            Assert.IsTrue(aim.TryStartAiming() && aim.SelectTarget(enemy));
            Assert.IsTrue(DamageForecast.ForShot(aim.Prediction).Kills);
            bool told = false;
            foreach (Text text in Object.FindObjectsByType<Text>())
            {
                told |= text.text.Contains("MORTEL");
            }
            Assert.IsTrue(told);
            aim.CancelAiming();
        }
    }
}
