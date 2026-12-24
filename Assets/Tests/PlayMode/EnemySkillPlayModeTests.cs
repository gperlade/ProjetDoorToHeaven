using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Postures et compétences des ennemis en mission (étape 42) : tir de réaction sur un soldat qui se déplace, vigilance d'un garde
    /// sans cible, suppression d'un soldat, désignation, onde de choc.
    /// </summary>
    public sealed class EnemySkillPlayModeTests : MissionPlayModeTestBase
    {
        /// <summary>Hasard truqué : toujours le plus petit tirage (le tir touche, sans coup critique au-dessus de 0 %).</summary>
        private sealed class LowestRoll : IRandomSource
        {
            public int Range(int minInclusive, int maxExclusive) => minInclusive;
        }

        [UnityTest]
        public IEnumerator AWatchingEnemy_StopsAMovingSoldier_AndADownedSoldierStaysWhereHeFell()
        {
            yield return StartMission(MissionType.Elimination, 4260);
            RemoveEnemies(1);
            Unit enemy = LastEnemy();
            SetType(enemy, "jaffa");
            Object.FindAnyObjectByType<ShotController>().SetRandomSource(new LowestRoll());
            Time.timeScale = 20f;

            List<GridPosition> lane = FindOpenLane(10);
            Unit soldier = SquadUnits()[0];
            Assert.IsTrue(enemy.PlaceAt(lane[0]));
            Assert.IsTrue(soldier.PlaceAt(lane[6]));
            var overwatch = enemy.GetComponent<UnitOverwatch>();
            var movement = soldier.GetComponent<UnitMovement>();
            var health = soldier.GetComponent<Health>();
            soldier.GetComponent<UnitArmor>().Configure(null);
            var reactions = Object.FindAnyObjectByType<ReactionFireController>();
            int shots = 0;
            reactions.ReactionShotAnnounced += (shooter, target, chance) =>
            {
                Assert.AreSame(enemy, shooter);
                Assert.AreSame(soldier, target);
                shots++;
            };

            // Il se déplace dans le cône : un tir, puis il termine son trajet.
            overwatch.Activate(Vector3.right);
            int before = health.Current;
            Assert.IsTrue(movement.StartMove(new[] { lane[6], lane[7], lane[8] }));
            yield return WaitUntil(() => !movement.IsMoving, "le soldat n'est pas arrivé");
            Assert.AreEqual(1, shots);
            Assert.Less(health.Current, before);
            Assert.IsFalse(overwatch.IsActive, "un seul tir par vigilance");
            Assert.AreEqual(lane[8], soldier.GridPosition);

            // Sans vigilance, il se déplace librement.
            Assert.IsTrue(movement.StartMove(new[] { lane[8], lane[7], lane[6] }));
            yield return WaitUntil(() => !movement.IsMoving, "le soldat n'est pas revenu");
            Assert.AreEqual(1, shots);

            // Abattu en chemin : il reste à terre sur la case où il est tombé, et non sur sa destination.
            health.TakeDamage(health.Current - 1);
            overwatch.Activate(Vector3.right);
            Assert.IsTrue(movement.StartMove(new[] { lane[6], lane[7], lane[8] }));
            yield return WaitUntil(() => !movement.IsMoving && !reactions.IsResolving, "le soldat bouge encore");
            Assert.IsTrue(soldier.IsDowned);
            Assert.AreEqual(lane[7], soldier.GridPosition);
            Assert.Less(Vector3.Distance(soldier.transform.position, grid.GridToWorld(lane[7])), 0.05f);
        }

        [UnityTest]
        public IEnumerator AGuardWithoutATarget_Watches_UntilTheNextEnemyTurn()
        {
            yield return StartMission(MissionType.Elimination, 4261);
            Dictionary<int, List<Unit>> groups = GetGroups();
            SetBehavior(groups[1], EnemyGroupBehavior.Post);
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            Unit guard = groups[1][0];
            SetType(guard, "jaffa");
            // Il est déjà au bout de la zone de son poste, du côté des soldats : il ne peut plus avancer.
            GridPosition soldierCell = SquadUnits()[0].GridPosition;
            Vector2 away = new Vector2(guard.GridPosition.X - soldierCell.X, guard.GridPosition.Z - soldierCell.Z).normalized * EnemyGroupRules.PostRadius;
            var home = new GridPosition(guard.GridPosition.X + Mathf.RoundToInt(away.x), guard.GridPosition.Z + Mathf.RoundToInt(away.y));
            EnemyGroupMember member = guard.GetComponent<EnemyGroupMember>();
            member.Configure(member.GroupId, EnemyGroupBehavior.Post, home);
            guard.GetComponent<UnitMovement>().SetMovementRange(1);
            awareness.AlertForTests(1, true);
            yield return null;

            Time.timeScale = 20f;
            yield return EndTurn();
            var overwatch = guard.GetComponent<UnitOverwatch>();
            Assert.IsTrue(overwatch.IsActive, "il surveille pendant le tour du joueur");
            Vector3 toSquad = (grid.GridToWorld(soldierCell) - guard.transform.position).normalized;
            Assert.Less(Vector3.Angle(overwatch.Direction, toSquad), 25f, "tourné vers l'escouade");

            bool ended = false;
            overwatch.Changed += changed => ended |= !changed.IsActive;
            Assert.IsTrue(turns.EndTurn());
            Assert.IsTrue(ended, "terminée au début du tour ennemi");
        }

        [UnityTest]
        public IEnumerator ASuppressedSoldier_CannotMove_UntilTheShooterFalls_OrHisTurnEnds()
        {
            yield return StartMission(MissionType.Elimination, 4262);
            RemoveEnemies(2);
            Unit enemy = LastEnemy();
            Unit soldier = SquadUnits()[0];
            var moves = Object.FindAnyObjectByType<UnitMoveController>();
            var suppression = soldier.GetComponent<UnitSuppression>();
            selection.Select(soldier);
            yield return null;
            yield return null;
            Assert.IsNotNull(moves.CurrentArea);

            suppression.Apply(30, enemy);
            yield return null;
            Assert.IsNull(moves.CurrentArea, "cloué sur place");
            enemy.MarkEliminated();
            Assert.IsFalse(suppression.IsActive, "le tireur est tombé");
            yield return null;
            Assert.IsNotNull(moves.CurrentArea);

            suppression.Apply(30, LastEnemy());
            Time.timeScale = 20f;
            yield return EndTurn();
            Assert.IsFalse(suppression.IsActive, "terminée à la fin de son tour");
        }

        [UnityTest]
        public IEnumerator Officer_DesignatesATarget_ThenTheOthersFireWithTheBonus()
        {
            yield return StartMission(MissionType.Elimination, 4263);
            RemoveEnemies(2);
            List<Unit> enemies = Enemies();
            List<GridPosition> lane = FindOpenLane(9);
            Unit soldier = SquadUnits()[0];
            // L'officier est le dernier de la liste : il doit quand même jouer en premier.
            Unit warrior = enemies[0];
            Unit officer = enemies[1];
            SetType(warrior, "jaffa");
            SetType(officer, "officier");
            Assert.IsTrue(officer.PlaceAt(lane[0]));
            Assert.IsTrue(warrior.PlaceAt(lane[1]));
            Assert.IsTrue(soldier.PlaceAt(lane[7]));
            HoldPosition(officer, warrior);

            var skills = Object.FindAnyObjectByType<EnemySkillController>();
            Unit marked = null;
            skills.SkillUsed += (user, target, skill, effect) =>
            {
                Assert.AreSame(officer, user);
                Assert.AreEqual(SkillKind.Mark, skill.Kind);
                marked = target;
            };
            bool warriorHadBonus = false;
            Object.FindAnyObjectByType<EnemyTurnController>().ShotAnnounced += (shooter, target, chance) =>
                warriorHadBonus |= shooter == warrior && UnitBuffs.GetTotal(target, BuffType.Marked) > 0;

            Time.timeScale = 20f;
            yield return EndTurn();
            Assert.IsNotNull(marked);
            Assert.IsTrue(warriorHadBonus);
            Assert.AreEqual(0, UnitBuffs.GetTotal(marked, BuffType.Marked), "la désignation ne dure que le tour ennemi");
        }

        [UnityTest]
        public IEnumerator Goauld_ShocksTheSoldiersAroundHim()
        {
            yield return StartMission(MissionType.Elimination, 4264);
            RemoveEnemies(1);
            Unit goauld = LastEnemy();
            SetType(goauld, "goauld");
            List<GridPosition> lane = FindOpenLane(9);
            List<Unit> squad = SquadUnits();
            Assert.IsTrue(goauld.PlaceAt(lane[4]));
            Assert.IsTrue(squad[0].PlaceAt(lane[1]));
            Assert.IsTrue(squad[1].PlaceAt(lane[7]));
            HoldPosition(goauld);

            var shocked = new List<Unit>();
            Object.FindAnyObjectByType<EnemySkillController>().SkillUsed += (user, target, skill, effect) =>
            {
                Assert.AreEqual(SkillKind.Shockwave, skill.Kind);
                shocked.Add(target);
            };
            Time.timeScale = 20f;
            yield return EndTurn();
            CollectionAssert.IsSupersetOf(shocked, new[] { squad[0], squad[1] });
            Unit standing = TargetFinder.IsInPlay(squad[0]) ? squad[0] : squad[1];
            Assert.AreEqual(-20, UnitBuffs.GetTotal(standing, BuffType.Aim), "encore sonné pendant son tour");
            yield return EndTurn();
            int count = shocked.Count;
            Assert.AreEqual(2, count, "au repos au tour suivant");
        }

        // ------------------------------------------------------------------

        private static List<Unit> Enemies()
        {
            var enemies = new List<Unit>();
            foreach (Unit enemy in Object.FindAnyObjectByType<EnemyAwareness>().Enemies)
            {
                if (TargetFinder.IsInPlay(enemy))
                {
                    enemies.Add(enemy);
                }
            }
            return enemies;
        }

        private static Unit LastEnemy()
        {
            List<Unit> enemies = Enemies();
            Assert.IsNotEmpty(enemies);
            return enemies[0];
        }

        /// <summary>Les ennemis restent sur leur case (posture d'essai) et connaissent l'escouade.</summary>
        private static void HoldPosition(params Unit[] enemies)
        {
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            foreach (Unit enemy in enemies)
            {
                enemy.GetComponent<UnitSuppression>().Apply(1);
                awareness.AlertForTests(awareness.GetGroupId(enemy), true);
            }
        }

        private static void SetType(Unit enemy, string key)
        {
            foreach (EnemyTypeData type in Resources.FindObjectsOfTypeAll<EnemyTypeData>())
            {
                if (type.Key == key)
                {
                    enemy.GetComponent<UnitEnemyType>().Configure(type);
                    return;
                }
            }
            Assert.Fail("type d'ennemi non chargé : " + key);
        }
    }
}
