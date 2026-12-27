using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Statistiques de combat en mission (étape 156) : tirs, dégâts, tirs essuyés, cases ; distinctions à la fin.</summary>
    public sealed class CombatStatsPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator ShotsDamageAndSteps_AreCounted_ThenShownAtTheEnd()
        {
            yield return StartMission(MissionType.Elimination, 4242);
            RemoveEnemies(1);
            List<Unit> squad = SquadUnits();
            Unit enemy = Enemies()[0];
            CombatStats stats = CombatStats.Active;
            Assert.IsNotNull(stats);
            Assert.IsNull(stats.Find(squad[0]), "rien avant de jouer");

            // Trois cases à pied.
            var movement = squad[0].GetComponent<UnitMovement>();
            var reach = new ReachableArea();
            new GridPathfinder().ComputeReachableArea(grid, squad[0].GridPosition, 3, 1, reach);
            var path = new List<GridPosition>();
            foreach (GridPosition cell in reach.ReachableCells)
            {
                if (reach.TryGetPath(cell, path) && path.Count == 4)
                {
                    break;
                }
            }
            Assert.AreEqual(4, path.Count);
            Assert.IsTrue(movement.StartMove(path));
            yield return WaitUntil(() => !movement.IsMoving, "déplacement sans fin");
            Assert.AreEqual(3, stats.Find(squad[0]).cells);

            // Des dégâts de chaque côté, puis une sauvegarde relue.
            enemy.GetComponent<Health>().TakeDamage(1, squad[0]);
            squad[1].GetComponent<Health>().TakeDamage(1, enemy);
            Assert.AreEqual(1, stats.Find(squad[0]).damage);
            Assert.AreEqual(1, stats.Find(squad[1]).damageTaken);
            Assert.AreEqual(0, stats.Find(squad[1]).damage);
            Assert.IsNull(stats.Find(enemy));
            DoorToHeaven.Campaign.UnitSnapshot saved = DoorToHeaven.Campaign.UnitSnapshots.Capture(squad[0]);
            saved = JsonUtility.FromJson<DoorToHeaven.Campaign.UnitSnapshot>(JsonUtility.ToJson(saved));
            Assert.AreEqual(3, saved.record.cells);
            Assert.AreEqual(1, saved.record.damage);

            // Un vrai tir : il compte, réussi ou non.
            var shots = Object.FindAnyObjectByType<ShotController>();
            PlaceNextTo(squad[2], enemy.GridPosition);
            DoorToHeaven.Vision.SquadVision vision = Object.FindAnyObjectByType<DoorToHeaven.Vision.SquadVision>();
            vision.Refresh();
            selection.Select(squad[2]);
            var prediction = new ShotPrediction();
            prediction.Compute(grid, squad[2], squad[2].GetComponent<Combatant>(), enemy);
            Assert.IsTrue(shots.Fire(prediction));
            yield return WaitUntil(() => stats.Find(squad[2]) != null && stats.Find(squad[2]).shots == 1, "tir non compté");
            Assert.LessOrEqual(stats.Find(squad[2]).hits, 1);

            if (!enemy.IsEliminated)
            {
                enemy.GetComponent<Health>().TakeDamage(50, squad[0]);
            }
            yield return WaitUntil(() => GameObject.Find("HonourName_0") != null, "pas de distinction à la fin");
            Assert.AreEqual("LE PLUS DE DÉGÂTS", GameObject.Find("HonourTitle_0").GetComponent<Text>().text);
            yield return null;
        }
    }
}
