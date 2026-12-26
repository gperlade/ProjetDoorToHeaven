using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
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
    /// <summary>Réplicateurs en mode Play (étape 85) : corps de blocs, armes à énergie absorbées, tirs enchaînés, Mère, fenêtre de la porte.</summary>
    public sealed class ReplicatorPlayModeTests : MissionPlayModeTestBase
    {
        /// <summary>Hasard truqué : le tir touche toujours, avec les dégâts les plus forts.</summary>
        private sealed class PerfectShot : IRandomSource
        {
            private bool aiming = true;

            public int Range(int minInclusive, int maxExclusive)
            {
                bool isRoll = minInclusive == 0 && maxExclusive == 100;
                int value = isRoll ? (aiming ? 0 : 99) : maxExclusive - 1;
                aiming = isRoll ? !aiming : aiming; // le tirage suivant de 0 à 99 est celui du coup critique
                return value;
            }
        }

        private static void Infest(MissionPlan plan) => plan.infested = true;

        private static Unit FindEnemy(string key) => Enemies().Find(enemy => UnitEnemyType.GetData(enemy).Key == key);

        private static WeaponData FindWeapon(string name)
        {
            foreach (WeaponData weapon in Resources.FindObjectsOfTypeAll<WeaponData>())
            {
                if (weapon.name == name)
                {
                    return weapon;
                }
            }
            Assert.Fail("arme non chargée : " + name);
            return null;
        }

        [UnityTest]
        public IEnumerator EnergyIsAbsorbed_AndADestroyedReplicatorGivesTheActionBack()
        {
            yield return StartMission(MissionType.Elimination, 4244, 3, Infest);
            Assert.IsFalse(builder.UsesTestMap);
            Assert.IsNull(builder.Caches);
            Assert.AreEqual(0, Object.FindAnyObjectByType<GliderController>().PassesLeft);
            Unit small = FindEnemy(InfestationRules.ReplicatorKey);
            Assert.IsNotNull(small.GetComponent<ReplicatorView>());
            Assert.IsNull(small.GetComponentInChildren<Animator>(), "le modèle humain est éteint");
            StringAssert.StartsWith("Réplicateur ", small.DisplayName);
            Assert.AreEqual("Mère des Réplicateurs", FindEnemy(InfestationRules.MotherKey).DisplayName);

            List<GridPosition> lane = FindOpenLane(6);
            Unit soldier = SquadUnits()[0];
            Assert.IsTrue(soldier.PlaceAt(lane[0]));
            Assert.IsTrue(small.PlaceAt(lane[5]));
            var points = soldier.GetComponent<UnitActionPoints>();
            var combatant = soldier.GetComponent<Combatant>();
            var shots = Object.FindAnyObjectByType<ShotController>();
            var prediction = new ShotPrediction();
            ShotResult last = default;
            shots.ShotResolved += (shooter, target, result) => last = result;
            int chained = 0;
            shots.ShotChained += shooter => chained++;

            combatant.Configure(FindWeapon("Weapon_JaffaStaff"), 90);
            shots.SetRandomSource(new PerfectShot());
            prediction.Compute(grid, soldier, combatant, small);
            Assert.IsTrue(prediction.IsAbsorbed);
            Assert.IsTrue(shots.Fire(prediction));
            Assert.IsTrue(last.IsFullyAbsorbed);
            Assert.AreEqual("Absorbé", FloatingTextView.FormatShotText(last));
            Assert.IsFalse(small.IsEliminated);
            Assert.AreEqual(points.Max - 1, points.Current);

            combatant.Configure(FindWeapon("Weapon_StandardRifle"), 90);
            shots.SetRandomSource(new PerfectShot());
            prediction.Compute(grid, soldier, combatant, small);
            Assert.IsFalse(prediction.IsAbsorbed);
            Assert.IsTrue(shots.Fire(prediction));
            Assert.IsTrue(small.IsEliminated);
            Assert.AreEqual(1, chained);
            Assert.AreEqual(points.Max - 1, points.Current, "le point du second tir est rendu");
            yield return new WaitForSeconds(0.3f); // les blocs tombent sans erreur

            // La Mère n'est pas un essaim : la toucher coûte normalement.
            Unit mother = FindEnemy(InfestationRules.MotherKey);
            Assert.IsFalse(UnitEnemyType.IsSwarm(mother));
        }

        [UnityTest]
        public IEnumerator TheMother_BuildsOthers_UntilSheIsDestroyed()
        {
            yield return StartMission(MissionType.Elimination, 4245, 4, Infest);
            Time.timeScale = 20f;
            foreach (Unit soldier in SquadUnits())
            {
                soldier.GetComponent<Health>().SetMaxHealth(500);
            }
            Unit mother = FindEnemy(InfestationRules.MotherKey);
            foreach (Unit enemy in Enemies())
            {
                if (enemy != mother)
                {
                    enemy.MarkEliminated();
                }
            }
            var reinforcements = Object.FindAnyObjectByType<ReinforcementController>();
            Assert.IsTrue(reinforcements.UsesSpawner);
            Assert.AreEqual(3, reinforcements.WaveCount);
            yield return EndTurn();
            Assert.IsFalse(reinforcements.IsIncoming, "elle ne sait pas que nous sommes là");

            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            awareness.AlertForTests(awareness.GetGroupId(mother));
            yield return EndTurn();
            Assert.IsTrue(reinforcements.IsIncoming);
            StringAssert.Contains("La Mère assemble", AllTexts());
            yield return EndTurn();
            Assert.AreEqual(4, Enemies().Count, "la Mère et trois petits");
            foreach (Unit enemy in Enemies())
            {
                Assert.LessOrEqual(Mathf.Abs(enemy.GridPosition.X - mother.GridPosition.X) + Mathf.Abs(enemy.GridPosition.Z - mother.GridPosition.Z), 12);
            }

            yield return EndTurn();
            Assert.IsTrue(reinforcements.IsIncoming, "une série tous les deux tours");
            mother.GetComponent<Health>().TakeDamage(500);
            Assert.IsTrue(mother.IsEliminated);
            Assert.IsFalse(reinforcements.IsIncoming);
            Assert.AreEqual(0, reinforcements.WavesLeft);
            int left = Enemies().Count;
            yield return EndTurn();
            yield return EndTurn();
            Assert.LessOrEqual(Enemies().Count, left);
            foreach (Unit enemy in Enemies())
            {
                enemy.GetComponent<Health>().TakeDamage(500);
            }
            yield return WaitUntil(() => mission.Outcome == MissionOutcome.Victory, "zone nettoyée");
        }

        [UnityTest]
        public IEnumerator TheSwarm_ThinksTogether()
        {
            yield return StartMission(MissionType.Elimination, 4246, 3, Infest);
            Time.timeScale = 20f;
            foreach (Unit soldier in SquadUnits())
            {
                soldier.GetComponent<Health>().SetMaxHealth(500);
            }
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            List<Unit> enemies = Enemies();
            Unit small = enemies.Find(enemy => awareness.GetGroupId(enemy) != awareness.GetGroupId(enemies[0]));
            Assert.IsFalse(enemies.Exists(awareness.IsEnemyAlerted));
            awareness.AlertForTests(awareness.GetGroupId(small));
            Assert.IsFalse(awareness.IsEnemyAlerted(enemies[0]), "il reste la fin du tour pour détruire tout ce groupe");
            bool announced = false;
            Object.FindAnyObjectByType<EnemyTurnController>().SwarmAlertAnnounced += () => announced = true;
            yield return EndTurn();
            Assert.IsTrue(announced);
            Assert.IsTrue(enemies.TrueForAll(enemy => enemy.IsEliminated || awareness.IsEnemyAlerted(enemy)), "tout l'essaim le sait");
        }

        [UnityTest]
        public IEnumerator TheGateWindow_WarnsAboutEnergyWeapons()
        {
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            var settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            CampaignReplicators.Invade(state, settings.StoryRules.Replicators, settings.DiscoveryRules);
            string designation = state.replicators.address.designation;
            state.storyNews.RemoveAll(news => news.type != StoryNewsType.ReplicatorsFound);
            yield return LoadBase(readNews: false);
            AssertBodyFits("aucune arme à énergie");
            state.storyNews.Clear();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.ReplicatorsSpread, chapter = 2, detail = designation });
            yield return LoadBase(readNews: false);
            AssertBodyFits("2 sur 3");
            state.storyNews.Clear();
            yield return LoadBase();
            Object.FindAnyObjectByType<GateScreenHud>().Open(designation);
            yield return null;
            string all = AllTexts();
            StringAssert.Contains("RÉPLICATEURS", all);
            StringAssert.Contains("12 j pour intervenir", all);
            StringAssert.Contains("des balles et des grenades", all);
            CampaignSession.End();
        }

        private static string AllTexts()
        {
            string all = string.Empty;
            foreach (Text text in Object.FindObjectsByType<Text>())
            {
                all += text.text + "\n";
            }
            return all;
        }

        private static void AssertBodyFits(string expected)
        {
            Canvas.ForceUpdateCanvases();
            Text body = GameObject.Find("FundingReportBody").GetComponent<Text>();
            StringAssert.Contains(expected, body.text);
            Assert.LessOrEqual(body.preferredHeight, body.rectTransform.rect.height, "le texte dépasse de la fenêtre");
        }
    }
}
