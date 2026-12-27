using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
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
    /// <summary>Butin au sol (étape 167), en mode Play : laissé par un ennemi, ramassé en passant, perdu, enregistré, rapporté.</summary>
    public sealed class LootPlayModeTests : MissionPlayModeTestBase
    {
        private const int Seed = 5121;

        [UnityTest]
        public IEnumerator AnImportantEnemy_LeavesSomething_AndASoldierPicksItUpInPassing()
        {
            BeginCampaign(MissionType.Elimination, Seed);
            yield return StartMission(MissionType.Elimination, Seed);
            LootController loot = builder.Loot;
            Assert.IsNotNull(loot);
            RemoveEnemies(1);
            int before = loot.Drops.Count;

            Unit enemy = LastEnemy();
            SetType(enemy, "ashrak"); // laisse toujours un butin
            GridPosition cell = enemy.GridPosition;
            var dropped = new List<LootDrop>();
            System.Action<LootDrop, int> note = (drop, turnsLeft) => dropped.Add(drop);
            LootController.Dropped += note;
            Down(enemy);
            LootController.Dropped -= note;
            Assert.AreEqual(1, dropped.Count);
            Assert.AreEqual(before + 1, loot.Drops.Count);
            Assert.AreEqual(cell, dropped[0].Cell);
            Assert.IsTrue(dropped[0].IsAvailable, "aucun soldat à côté");
        }

        [UnityTest]
        public IEnumerator Loot_IsPickedUpWithoutAnyActionPoint_OrLostAfterThreeTurns()
        {
            BeginCampaign(MissionType.Elimination, Seed);
            yield return StartMission(MissionType.Elimination, Seed);
            RemoveEnemies(1);
            LootController loot = builder.Loot;
            int before = loot.Drops.Count;
            Unit soldier = SquadUnits()[0];
            List<GridPosition> lane = FindOpenLane(8);
            Assert.IsTrue(soldier.PlaceAt(lane[0]));
            foreach (Unit other in SquadUnits())
            {
                Assert.IsTrue(other == soldier || Mathf.Abs(other.GridPosition.X - lane[5].X) > 1 || Mathf.Abs(other.GridPosition.Z - lane[5].Z) > 1, "case de test occupée");
            }
            yield return null;

            LootDrop taken = loot.Drop(lane[5], LootRules.Create(LootKind.Documents, 1));
            LootLabels labels = Object.FindAnyObjectByType<LootLabels>();
            Assert.IsNotNull(labels);
            yield return null;
            Assert.IsTrue(labels.Labels[before].enabled);
            StringAssert.StartsWith("PLANS\n3 tours", labels.Labels[before].text);

            // Il passe à côté : ramassé, sans payer plus que son déplacement.
            var movement = soldier.GetComponent<UnitMovement>();
            var path = new List<GridPosition>();
            for (int i = 0; i <= 5; i++)
            {
                path.Add(lane[i]);
            }
            int points = soldier.GetComponent<UnitActionPoints>().Current;
            Assert.IsTrue(movement.StartMove(path));
            yield return WaitUntil(() => taken.IsTaken, "butin non ramassé");
            Assert.AreEqual(points, soldier.GetComponent<UnitActionPoints>().Current);
            yield return WaitUntil(() => !movement.IsMoving, "déplacement non terminé");
            Assert.IsFalse(labels.Labels[before].enabled);

            // Un autre, loin de tout le monde, est perdu à la fin de son dernier tour.
            Assert.IsTrue(soldier.PlaceAt(lane[7]));
            LootDrop lost = loot.Drop(lane[1], LootRules.Create(LootKind.Valuables, 1));
            Assert.IsTrue(lost.IsAvailable);
            while (turns.TurnNumber < lost.LastTurn)
            {
                yield return EndTurn();
                Assert.IsTrue(lost.IsAvailable, "tour " + turns.TurnNumber);
            }
            var saved = new List<LootSnapshot>();
            loot.Capture(saved);
            yield return EndTurn();
            Assert.IsTrue(lost.IsLost);

            // Seul ce qui a été ramassé rentre ; avec la zone sécurisée, un butin perdu reste perdu.
            var report = new MissionReport();
            loot.Report(report, true);
            Assert.AreEqual(LootRules.Tactics, report.lootTactics);
            Assert.AreEqual(0, report.lootMoney);

            // Rechargement : l'un pris, l'autre encore au sol.
            yield return StartMission(MissionType.Elimination, Seed);
            builder.Loot.RestoreState(saved);
            Assert.AreEqual(saved.Count, builder.Loot.Drops.Count);
            Assert.IsTrue(builder.Loot.Drops[before].IsTaken);
            Assert.IsTrue(builder.Loot.Drops[before + 1].IsAvailable);
            Assert.AreEqual(lost.Cell, builder.Loot.Drops[before + 1].Cell);
        }
    }
}
