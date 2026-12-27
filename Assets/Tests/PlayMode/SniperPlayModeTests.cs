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
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Tireur d'élite en mission (étape 137) : il vise un tour, tire au suivant, et perd son tir si le soldat sort de sa vue.</summary>
    public sealed class SniperPlayModeTests : MissionPlayModeTestBase
    {
        /// <summary>Tous les tirs manquent : personne ne tombe pendant ces tests.</summary>
        private sealed class HighestRoll : IRandomSource
        {
            public int Range(int minInclusive, int maxExclusive) => maxExclusive - 1;
        }

        private Unit sniper;
        private Unit soldier;
        private EnemyTurnController enemyTurn;
        private readonly List<string> log = new List<string>();

        /// <summary>Un tireur seul contre un soldat à neuf cases, sur une ligne dégagée ; le reste de l'escouade est loin de lui.</summary>
        private IEnumerator MeetTheSniper()
        {
            log.Clear();
            yield return StartMission(MissionType.Elimination, 4263, 4);
            RemoveEnemies(1);
            sniper = LastEnemy();
            SetType(sniper, SniperRules.Key);
            List<GridPosition> lane = FindOpenLane(10);
            soldier = SquadUnits()[0];
            Assert.IsTrue(sniper.PlaceAt(lane[0]));
            Assert.IsTrue(soldier.PlaceAt(lane[9]));
            foreach (Unit other in SquadUnits())
            {
                other.GetComponent<Health>().SetMaxHealth(40);
                if (other != soldier)
                {
                    other.SetControlled(true); // ni visé, ni compté : un seul soldat à viser
                }
            }
            Object.FindAnyObjectByType<ShotController>().SetRandomSource(new HighestRoll());
            enemyTurn = Object.FindAnyObjectByType<EnemyTurnController>();
            enemyTurn.AimAnnounced += (shooter, target) => log.Add("vise " + target.DisplayName);
            enemyTurn.AimLostAnnounced += (shooter, target) => log.Add("perd " + target.DisplayName);
            enemyTurn.ShotAnnounced += (shooter, target, chance) => log.Add("tire " + chance);
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            awareness.AlertForTests(awareness.GetGroupId(sniper), true);
            yield return WaitUntil(() => turns.CanEndTurn, "réaction à l'alerte sans fin");
            Assert.IsTrue(sniper.PlaceAt(lane[0]));
            Object.FindAnyObjectByType<DoorToHeaven.Vision.SquadVision>().Refresh();
            Time.timeScale = 20f;
        }

        private GridPosition FindHiddenCell(UnitPreparedShot aim)
        {
            for (int z = 0; z < grid.Depth; z++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var cell = new GridPosition(x, z);
                    if (grid.GetCell(cell).IsWalkable && !grid.IsOccupied(cell) && enemyTurn.GetPreparedShotChance(aim, cell) < 0)
                    {
                        return cell;
                    }
                }
            }
            Assert.Fail("le tireur voit toute la carte");
            return default;
        }

        [UnityTest]
        public IEnumerator TheSniper_AimsDuringATurn_AndShootsAtTheNextOne()
        {
            yield return MeetTheSniper();
            yield return EndTurn();
            CollectionAssert.AreEqual(new[] { "vise " + soldier.DisplayName }, log, "il ne tire pas tout de suite");
            var aim = sniper.GetComponent<UnitPreparedShot>();
            Assert.AreSame(soldier, aim.Target);
            Assert.AreSame(aim, UnitPreparedShot.FindAgainst(soldier));
            Assert.AreEqual(SquadTileStatus.State.Aimed, SquadTileStatus.GetState(soldier));
            var view = Object.FindAnyObjectByType<PreparedShotView>();
            yield return null;
            int chance = enemyTurn.GetPreparedShotChance(aim, soldier.GridPosition);
            Assert.AreEqual(PreparedShotView.FormatTarget(chance), view.LabelText);
            Assert.IsTrue(view.IsBeamShown);

            // Le même tir, sans être préparé, serait moins précis.
            var plain = new ShotPrediction();
            plain.Compute(grid, sniper, sniper.GetComponent<Combatant>(), soldier);
            Assert.AreEqual(Mathf.Min(plain.HitChance + UnitPreparedShot.AimBonus, chance), chance);
            Assert.Greater(chance, plain.HitChance);

            yield return EndTurn();
            Assert.AreEqual("tire " + chance, log[1]);
            Assert.AreEqual(2, log.Count, "le tir prend tout son tour");
            Assert.IsFalse(aim.IsActive);
            Assert.AreEqual(string.Empty, view.LabelText);
            yield return EndTurn();
            Assert.AreEqual("vise " + soldier.DisplayName, log[2], "puis il recommence");
        }

        [UnityTest]
        public IEnumerator OutOfSight_OrWounded_HeLosesHisShot()
        {
            yield return MeetTheSniper();
            yield return EndTurn();
            var aim = sniper.GetComponent<UnitPreparedShot>();
            Assert.IsTrue(aim.IsActive);
            sniper.GetComponent<UnitActionPoints>().RestoreState(2);
            GridPosition start = soldier.GridPosition;
            Assert.IsTrue(soldier.PlaceAt(FindHiddenCell(aim)));
            var view = Object.FindAnyObjectByType<PreparedShotView>();
            yield return WaitUntil(() => view.LabelText == PreparedShotView.FormatTarget(-1), "l'étiquette ne dit pas que le soldat est caché");
            yield return EndTurn();
            Assert.AreEqual("perd " + soldier.DisplayName, log[1]);
            Assert.IsFalse(log.Exists(entry => entry.StartsWith("tire")), string.Join(", ", log));

            // Blessé, assommé ou sous suppression, il ne vise plus.
            Assert.IsTrue(soldier.PlaceAt(start));
            aim.Begin(soldier);
            sniper.GetComponent<Health>().TakeDamage(1, soldier);
            Assert.IsFalse(aim.IsActive);
            aim.Begin(soldier);
            sniper.GetComponent<UnitSuppression>().Apply(20);
            Assert.IsFalse(aim.IsActive);
            aim.Begin(soldier);
            soldier.SetControlled(true);
            Assert.IsFalse(aim.IsActive, "le soldat n'est plus en jeu");
            Assert.IsNull(UnitPreparedShot.FindAgainst(soldier));
        }
    }
}
