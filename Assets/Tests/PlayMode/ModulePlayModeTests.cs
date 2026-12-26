using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Pièces d'armes (étape 100), en mode Play : effets au tir, rechargement gratuit, sauvegarde en mission, trouvaille.</summary>
    public sealed class ModulePlayModeTests : MissionPlayModeTestBase
    {
        /// <summary>Tirages toujours égaux à la plus petite valeur (réussite), ou à la plus grande (échec).</summary>
        private sealed class FixedRoll : IRandomSource
        {
            private readonly bool lowest;

            public FixedRoll(bool lowestValue) => lowest = lowestValue;

            public int Range(int minInclusive, int maxExclusive) => lowest ? minInclusive : maxExclusive - 1;
        }

        private static void Mount(Unit soldier, ModuleEffect effect, int value)
        {
            var module = ScriptableObject.CreateInstance<WeaponModuleData>();
            module.Configure("Essai", effect, value);
            UnitWeaponModule.Mount(soldier.gameObject, module);
        }

        private ShotPrediction Aim(Unit shooter, Unit target)
        {
            Object.FindAnyObjectByType<Vision.SquadVision>().Refresh();
            var prediction = new ShotPrediction();
            prediction.Compute(grid, shooter, shooter.GetComponent<Combatant>(), target);
            return prediction;
        }

        private static ShotController Shots(bool lucky)
        {
            var shots = Object.FindAnyObjectByType<ShotController>();
            shots.SetRandomSource(new FixedRoll(lucky));
            return shots;
        }

        [UnityTest]
        public IEnumerator ModulesChangeTheShots_OfTheMainWeaponOnly()
        {
            yield return StartMission(MissionType.Elimination, 4243);
            RemoveEnemies(1);
            Unit soldier = SquadUnits()[0];
            Unit enemy = LastEnemy();
            SetType(enemy, "jaffa");
            enemy.GetComponent<Health>().SetMaxHealth(40);
            List<GridPosition> lane = FindOpenLane(6);
            Assert.IsTrue(soldier.PlaceAt(lane[0]));
            Assert.IsTrue(enemy.PlaceAt(lane[5]));
            var points = soldier.GetComponent<UnitActionPoints>();
            var health = enemy.GetComponent<Health>();

            // Crosse de tir : le tir raté fait un point de dégât, malgré l'armure.
            points.Refill();
            Assert.IsTrue(Shots(false).Fire(Aim(soldier, enemy)));
            Assert.AreEqual(40, health.Current, "sans pièce, raté");
            Mount(soldier, ModuleEffect.GrazeDamage, 1);
            points.Refill();
            ShotResult last = default;
            Shots(false).ShotResolved += (shooter, target, result) => last = result;
            Assert.IsTrue(Shots(false).Fire(Aim(soldier, enemy)));
            Assert.AreEqual(39, health.Current);
            Assert.IsTrue(last.IsGraze);

            // Cristal : plus de critiques. Lunette : seulement de loin.
            int critical = Aim(soldier, enemy).CriticalChance;
            int hit = Aim(soldier, enemy).HitChance;
            Mount(soldier, ModuleEffect.Critical, 15);
            Assert.AreEqual(critical + 15, Aim(soldier, enemy).CriticalChance);
            Mount(soldier, ModuleEffect.LongRangeAim, 10);
            Assert.AreEqual(hit, Aim(soldier, enemy).HitChance);

            // Détente sensible : le point d'action revient.
            Mount(soldier, ModuleEffect.FreeShot, 15);
            points.Refill();
            Assert.IsTrue(Shots(true).Fire(Aim(soldier, enemy)));
            Assert.AreEqual(points.Max, points.Current);
            Assert.IsTrue(Shots(false).Fire(Aim(soldier, enemy)));
            Assert.AreEqual(points.Max - ShotController.ShotActionCost, points.Current, "sans chance, le tir coûte son prix");

            // Surcharge : jamais un super-soldat, mais un Jaffa tombe d'un coup.
            Mount(soldier, ModuleEffect.Execute, 8);
            soldier.GetComponent<UnitAmmo>().Reload();
            SetType(enemy, EnemyTypeData.SuperSoldierKey);
            health.SetMaxHealth(40);
            points.Refill();
            Assert.IsTrue(Shots(true).Fire(Aim(soldier, enemy)));
            Assert.IsFalse(enemy.IsEliminated);
            Assert.Greater(health.Current, 20);
            SetType(enemy, "jaffa");
            health.SetMaxHealth(40);
            points.Refill();
            Assert.IsTrue(Shots(true).Fire(Aim(soldier, enemy)));
            Assert.IsTrue(enemy.IsEliminated);
        }

        [UnityTest]
        public IEnumerator TwinMagazines_ReloadForFree_AndSurviveASave()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 4242);
            state.soldiers[0].moduleId = "Module_Loader";
            yield return StartMission(MissionType.Elimination, 4242);
            Unit soldier = SquadUnits()[0];
            RemoveEnemies(1);
            Assert.AreEqual(2, UnitWeaponModule.GetFreeReloads(soldier));
            Assert.AreEqual(0, UnitWeaponModule.GetFreeReloads(SquadUnits()[1]));
            selection.Select(soldier);
            var points = soldier.GetComponent<UnitActionPoints>();
            var ammo = soldier.GetComponent<UnitAmmo>();
            var reload = Object.FindAnyObjectByType<ReloadController>();
            points.Refill();
            yield return null;
            StringAssert.Contains("gratuit", GameObject.Find("ReloadButton").GetComponentInChildren<UnityEngine.UI.Text>().text);
            Assert.IsTrue(ammo.TrySpend());
            Assert.IsTrue(reload.TryReload());
            Assert.IsTrue(ammo.IsFull);
            Assert.AreEqual(points.Max, points.Current, "gratuit");
            var sheet = new UnitDetailsSheet();
            sheet.Read(soldier, 1, 0, 20f);
            StringAssert.Contains("Chargeurs jumelés", UnitDetailsFormatter.FormatRightColumn(sheet));
            StringAssert.Contains("(reste 1)", UnitDetailsFormatter.FormatRightColumn(sheet));
            string soldierName = soldier.name;

            CampaignSaveSystem saves = CampaignSaveSystem.CreateDefault();
            SaveHeader header = CampaignSession.QuickSave(saves);
            Assert.IsNotNull(header);
            Assert.IsTrue(CampaignSession.Load(saves, header.id));
            yield return SceneManager.LoadSceneAsync(MissionScene, LoadSceneMode.Single);
            yield return null;
            yield return null;
            soldier = System.Array.Find(Object.FindObjectsByType<Unit>(), unit => unit.name == soldierName);
            Assert.AreEqual(1, UnitWeaponModule.GetFreeReloads(soldier));
        }

        [UnityTest]
        public IEnumerator AnAshrak_LeavesAModule_WrittenInTheReport()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 4242);
            yield return StartMission(MissionType.Elimination, 4242);
            RemoveEnemies(1);
            Unit guard = LastEnemy();
            SetType(guard, AshrakSpawn.Key);
            yield return null;
            Down(guard);
            yield return WaitUntil(() => state.lastMission != null && state.lastMission.turns > 0, "pas de rapport de mission");
            Assert.IsTrue(state.lastMission.recoveredItems.Exists(item => item.itemId.StartsWith("Module_")), "la pièce est dans le rapport");
        }
    }
}
