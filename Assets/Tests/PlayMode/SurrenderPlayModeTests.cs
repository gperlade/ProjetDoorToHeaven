using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Sommer un ennemi de se rendre (étape 139), en mode Play : quand l'action est proposée, accord, refus, sauvegarde en mission.</summary>
    public sealed class SurrenderPlayModeTests : MissionPlayModeTestBase
    {
        /// <summary>Dé connu d'avance : 0 (il accepte) ou 99 (il refuse).</summary>
        private sealed class FixedRoll : IRandomSource
        {
            private readonly bool isLow;

            public FixedRoll(bool low)
            {
                isLow = low;
            }

            public int Range(int minInclusive, int maxExclusive) => isLow ? minInclusive : maxExclusive - 1;
        }

        private Unit speaker;
        private Unit enemy;
        private Unit friend;

        /// <summary>Un Jaffa ennemi en alerte à cinq cases d'un soldat de cette classe, avec un camarade à côté de lui.</summary>
        private IEnumerator Meet(string className, int seed)
        {
            yield return StartMission(MissionType.Elimination, seed);
            foreach (Unit unit in Enemies())
            {
                SetType(unit, "jaffa"); // aucun chef parmi ceux qu'on retire
            }
            RemoveEnemies(2);
            List<Unit> enemies = Enemies();
            enemy = enemies[0];
            friend = enemies[1];
            speaker = SquadUnits()[0];
            speaker.GetComponent<UnitClass>().Configure(AssetDatabase.LoadAssetAtPath<SoldierClassData>($"Assets/Data/Classes/Class_{className}.asset"));
            List<GridPosition> lane = FindOpenLane(8);
            Assert.IsTrue(friend.PlaceAt(lane[0]));
            Assert.IsTrue(enemy.PlaceAt(lane[1]));
            Assert.IsTrue(speaker.PlaceAt(lane[6]));
            speaker.GetComponent<UnitActionPoints>().Refill();
            selection.Select(speaker);
            Look();
            yield return null;
            Assert.IsNotInstanceOf<SurrenderInteraction>(interact.Available, "personne n'est en alerte");
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            awareness.AlertForTests(awareness.GetGroupId(enemy), false);
            awareness.AlertForTests(awareness.GetGroupId(friend), false);
            yield return null;
        }

        private static void Look() => Object.FindAnyObjectByType<Vision.SquadVision>().Refresh();

        private static void Wound(Unit unit)
        {
            var health = unit.GetComponent<Health>();
            health.TakeDamage(health.Max - health.Max / 2);
        }

        [UnityTest]
        public IEnumerator AWoundedEnemy_MaySurrender_AndIsCaptured()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 5120);
            yield return Meet("Jaffa", 5120);
            Assert.IsNotInstanceOf<SurrenderInteraction>(interact.Available, "en pleine forme, avec un camarade à côté");

            Wound(enemy);
            yield return null;
            Assert.AreEqual(SurrenderInteraction.ActionLabel + " (45 %)", interact.Available?.Label, "blessé : 25, et 20 pour un Jaffa qui parle");
            yield return null;
            Assert.AreSame(enemy, Object.FindAnyObjectByType<SurrenderLabel>().Shown, "le repère le désigne");

            friend.MarkEliminated();
            yield return null;
            Assert.AreEqual(SurrenderInteraction.ActionLabel + " (65 %)", interact.Available?.Label, "et maintenant isolé");
            Object.FindAnyObjectByType<ShotController>().SetRandomSource(new FixedRoll(true));
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(enemy.IsDetained);
            Assert.AreSame(speaker, enemy.Captor);
            Assert.IsFalse(enemy.GetComponent<Health>().IsDead, "vivant");
            Assert.AreEqual(1, speaker.GetComponent<UnitActionPoints>().Current);
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome, "c'était le dernier");
            yield return WaitUntil(() => state.missionReportPending, "le bilan n'est pas arrivé");
            Assert.AreEqual(1, state.lastMission.capturedEnemies.Count);
        }

        [UnityTest]
        public IEnumerator ARefusal_IsFinal_EvenAfterASave()
        {
            BeginCampaign(MissionType.Elimination, 4242);
            yield return Meet("Soldat", 4242);
            Wound(enemy);
            Look();
            yield return null;
            Assert.AreEqual(SurrenderInteraction.ActionLabel + " (25 %)", interact.Available?.Label);
            Object.FindAnyObjectByType<ShotController>().SetRandomSource(new FixedRoll(false));
            Assert.IsTrue(interact.TryInteract());
            Assert.IsFalse(enemy.IsDetained);
            Assert.IsTrue(enemy.HasRefusedSurrender);
            Assert.AreEqual(1, speaker.GetComponent<UnitActionPoints>().Current, "la demande coûte son action");
            yield return null;
            Assert.IsNotInstanceOf<SurrenderInteraction>(interact.Available, "on ne le lui demande pas deux fois");

            string enemyName = enemy.name, friendName = friend.name;
            yield return WaitUntil(() => turns.CanEndTurn, "réaction sans fin");
            CampaignSaveSystem saves = CampaignSaveSystem.CreateDefault();
            SaveHeader header = CampaignSession.QuickSave(saves);
            Assert.IsNotNull(header);
            Assert.IsTrue(CampaignSession.Load(saves, header.id));
            yield return SceneManager.LoadSceneAsync(MissionScene, LoadSceneMode.Single);
            yield return null;
            yield return null;
            var units = new Dictionary<string, Unit>();
            foreach (Unit unit in Object.FindObjectsByType<Unit>(FindObjectsInactive.Include))
            {
                units[unit.name] = unit;
            }
            Assert.IsTrue(units[enemyName].HasRefusedSurrender);
            Assert.IsFalse(units[friendName].HasRefusedSurrender);
        }
    }
}
