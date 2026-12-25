using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Renforts par anneaux de transport en mission (étape 43) : réserve, avertissement, arrivée, fin de mission.</summary>
    public sealed class ReinforcementPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Recovery_WhenTheArtifactIsTaken_TheRingsWarnThenBringEnemies()
        {
            yield return StartMission(MissionType.Recovery, 4243, 3);
            var reinforcements = Object.FindAnyObjectByType<ReinforcementController>();
            Assert.AreEqual(1, reinforcements.WaveCount);
            List<Unit> reserve = RemoveEnemiesOnTheMap();
            Assert.GreaterOrEqual(reserve.Count, 2);
            foreach (Unit enemy in reserve)
            {
                Assert.IsFalse(TargetFinder.IsInPlay(enemy));
                Assert.IsFalse(enemy.GetComponent<UnitVisibility>().IsVisible);
                Assert.Less(enemy.transform.position.y, -10f);
            }
            Time.timeScale = 20f;

            // Rien tant que l'artefact n'est pas pris.
            yield return EndTurn();
            Assert.IsFalse(reinforcements.IsIncoming);

            Unit carrier = SquadUnits()[0];
            PlaceNextTo(carrier, builder.Objective.Cell);
            carrier.GetComponent<UnitActionPoints>().Refill();
            selection.Select(carrier);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(builder.Objective.ShouldLeave);

            var announcements = new List<bool>();
            reinforcements.Announced += announcements.Add;
            yield return EndTurn();
            Assert.IsTrue(reinforcements.IsIncoming, "les anneaux devraient être allumés");
            CollectionAssert.AreEqual(new[] { true }, announcements);
            Assert.IsTrue(reserve.TrueForAll(enemy => enemy.IsIncoming && !TargetFinder.IsInPlay(enemy)));
            foreach (Unit soldier in SquadUnits())
            {
                float distance = Vector2.Distance(new Vector2(soldier.GridPosition.X, soldier.GridPosition.Z),
                    new Vector2(reinforcements.Site.X, reinforcements.Site.Z));
                Assert.GreaterOrEqual(distance, ReinforcementRules.MinDistance);
            }

            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            yield return EndTurn();
            CollectionAssert.AreEqual(new[] { true, false }, announcements);
            Assert.IsFalse(reinforcements.IsIncoming);
            foreach (Unit enemy in reserve)
            {
                Assert.IsTrue(TargetFinder.IsInPlay(enemy), enemy.DisplayName);
                Assert.IsTrue(awareness.IsEnemyAlerted(enemy), enemy.DisplayName);
                Assert.Greater(enemy.transform.position.y, -10f);
                Assert.AreSame(enemy, grid.GetCell(enemy.GridPosition).Occupant);
                Assert.LessOrEqual(Mathf.Abs(enemy.GridPosition.X - reinforcements.Site.X), 8, "déplacement gratuit seulement");
            }

            // Ils se battent ensuite normalement ; plus aucune vague n'est prévue.
            yield return EndTurn();
            yield return EndTurn();
            Assert.IsFalse(reinforcements.IsIncoming);
            Assert.AreEqual(2, announcements.Count);
        }

        [UnityTest]
        public IEnumerator Elimination_IsNotWon_WhileAnAnnouncedWaveIsComing()
        {
            yield return StartMission(MissionType.Elimination, 4243, 6);
            var reinforcements = Object.FindAnyObjectByType<ReinforcementController>();
            Assert.AreEqual(1, reinforcements.WaveCount);
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            Time.timeScale = 20f;

            Unit guard = null;
            var others = new List<Unit>();
            foreach (Unit enemy in awareness.Enemies)
            {
                if (enemy.IsInReserve)
                {
                    continue;
                }
                if (guard == null)
                {
                    guard = enemy;
                }
                else
                {
                    others.Add(enemy);
                }
            }
            foreach (Unit enemy in others)
            {
                enemy.MarkEliminated();
            }
            guard.GetComponent<EnemyGroupMember>().Configure(guard.GetComponent<EnemyGroupMember>().GroupId, EnemyGroupBehavior.Post, guard.GridPosition);
            awareness.AlertForTests(awareness.GetGroupId(guard));
            yield return EndTurn();
            Assert.IsTrue(reinforcements.IsIncoming);

            // Le dernier ennemi de la carte tombe : la mission continue, les renforts arrivent.
            Health health = guard.GetComponent<Health>();
            health.TakeDamage(health.Current);
            yield return null;
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome);
            yield return EndTurn();
            var arrived = new List<Unit>();
            foreach (Unit enemy in awareness.Enemies)
            {
                if (TargetFinder.IsInPlay(enemy))
                {
                    arrived.Add(enemy);
                }
            }
            Assert.Greater(arrived.Count, 0);
            foreach (Unit enemy in arrived)
            {
                Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome);
                Health enemyHealth = enemy.GetComponent<Health>();
                enemyHealth.TakeDamage(enemyHealth.Current);
            }
            yield return null;
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
        }

        /// <summary>Retire les ennemis de la carte ; retourne ceux en réserve.</summary>
        private static List<Unit> RemoveEnemiesOnTheMap()
        {
            var reserve = new List<Unit>();
            foreach (Unit enemy in Object.FindAnyObjectByType<EnemyAwareness>().Enemies)
            {
                if (enemy.IsInReserve)
                {
                    reserve.Add(enemy);
                }
                else
                {
                    enemy.MarkEliminated();
                }
            }
            return reserve;
        }
    }
}
