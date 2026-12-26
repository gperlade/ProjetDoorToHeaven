using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Missions de défense en mode Play (étape 49) : vagues, assaut du générateur, réparation, bouclier, repli.</summary>
    public sealed class DefensePlayModeTests : MissionPlayModeTestBase
    {
        private DefenseObjective device;
        private ReinforcementController waves;
        private EnemyTurnController enemyTurn;

        private IEnumerator StartDefense(int seed, int threatLevel = 1)
        {
            yield return StartMission(MissionType.Defense, seed, threatLevel);
            device = builder.Objective as DefenseObjective;
            waves = Object.FindAnyObjectByType<ReinforcementController>();
            enemyTurn = Object.FindAnyObjectByType<EnemyTurnController>();
            Assert.IsNotNull(device);
            Assert.IsNull(device.GetComponent<SabotageObjective>());
            Time.timeScale = 20f;
        }

        private static List<Unit> Reserve()
        {
            var reserve = new List<Unit>();
            foreach (Unit enemy in Object.FindAnyObjectByType<EnemyAwareness>().Enemies)
            {
                if (enemy.IsInReserve && !enemy.IsEliminated)
                {
                    reserve.Add(enemy);
                }
            }
            return reserve;
        }

        [UnityTest]
        public IEnumerator Waves_ComeByTheRings_AndTheirAttackersRunToTheDevice()
        {
            yield return StartDefense(4243);
            Assert.IsEmpty(Enemies(), "personne sur la carte au départ");
            Assert.AreEqual(3, waves.WaveCount);
            foreach (Unit soldier in SquadUnits())
            {
                Assert.LessOrEqual(Mathf.Abs(soldier.GridPosition.X - device.Cell.X) + Mathf.Abs(soldier.GridPosition.Z - device.Cell.Z),
                    MapGenerator.DefenseRadius, "l'escouade commence autour du générateur");
                Assert.IsFalse(extraction.IsInArrivalZone(soldier));
            }
            StringAssert.Contains("Bouclier prêt dans 11 tours", device.Describe());

            yield return EndTurn();
            Assert.IsTrue(waves.IsIncoming);
            float toDevice = Vector2.Distance(new Vector2(waves.Site.X, waves.Site.Z), new Vector2(device.Cell.X, device.Cell.Z));
            Assert.That(toDevice, Is.InRange(6f, 20f));
            yield return EndTurn();
            List<Unit> arrived = Enemies();
            Assert.GreaterOrEqual(arrived.Count, 2);

            // Un seul attaquant reste, loin de l'escouade qui ne gêne pas : il court au générateur et le frappe.
            Unit attacker = arrived.Find(enemyTurn.IsAssaulting);
            Assert.IsNotNull(attacker);
            Assert.IsTrue(arrived.Exists(enemy => !enemyTurn.IsAssaulting(enemy)), "les autres se battent");
            foreach (Unit enemy in arrived)
            {
                if (enemy != attacker)
                {
                    enemy.MarkEliminated();
                }
            }
            var strikes = new List<int>();
            enemyTurn.ObjectiveStrikeAnnounced += (unit, damage) => strikes.Add(damage);
            int before = grid.IsInside(attacker.GridPosition) ? Distance(attacker) : 0;
            yield return EndTurn();
            Assert.IsTrue(strikes.Count > 0 || Distance(attacker) < before, "il se rapproche du générateur");
            for (int turn = 0; turn < 3 && strikes.Count == 0; turn++)
            {
                yield return EndTurn();
            }
            Assert.IsNotEmpty(strikes, "l'attaquant frappe le générateur");
            Assert.Less(device.Health, device.MaxHealth);
            Assert.IsTrue(InteractionRules.CanReach(grid, attacker.GridPosition, device.Cell));

            // Un soldat voisin répare.
            attacker.MarkEliminated();
            Unit engineer = SquadUnits().Find(TargetFinder.IsInPlay);
            PlaceNextTo(engineer, device.Cell);
            engineer.GetComponent<UnitActionPoints>().Refill();
            selection.Select(engineer);
            int health = device.Health;
            Assert.AreEqual("RÉPARER (+4)", interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.AreEqual(Mathf.Min(device.MaxHealth, health + DefenseRules.RepairAmount), device.Health);
            Assert.AreEqual(DefenseRules.MaxRepairs - 1, device.RepairsLeft);
        }

        private int Distance(Unit enemy)
        {
            return Mathf.Abs(enemy.GridPosition.X - device.Cell.X) + Mathf.Abs(enemy.GridPosition.Z - device.Cell.Z);
        }

        [UnityTest]
        public IEnumerator Shield_EndsTheMissionWithAVictory_WhileEnemiesRemain()
        {
            yield return StartDefense(77);
            device.Setup(20, 2, null); // bouclier à la fin du tour 2
            yield return EndTurn();
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome);
            StringAssert.Contains("Bouclier prêt à la fin de ce tour", device.Describe());
            yield return WaitUntil(() => turns.CanEndTurn, "fin de tour impossible");
            Assert.IsTrue(turns.EndTurn());
            yield return WaitUntil(() => mission.Outcome != MissionOutcome.InProgress, "la mission aurait dû se terminer");
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
            Assert.AreEqual(MissionEndReason.ObjectiveDone, mission.EndReason);
            Assert.IsFalse(mission.IsZoneSecured, "les armes des ennemis restent dehors");
        }

        [UnityTest]
        public IEnumerator DestroyedDevice_StopsTheWaves_AndLeavesOnlyTheRetreat()
        {
            yield return StartDefense(77, 4);
            Assert.AreEqual(4, waves.WaveCount);
            Unit enemy = Reserve()[0];
            device.TakeDamage(5, enemy);
            Assert.AreEqual(device.MaxHealth - 5, device.Health);
            device.TakeDamage(99, enemy);
            Assert.IsTrue(device.IsDestroyed);
            Assert.IsTrue(mission.IsObjectiveFailed);
            Assert.AreEqual(0, waves.WavesLeft);
            Assert.IsTrue(device.ShouldLeave);
            yield return null;
            Assert.IsTrue(grid.GetCell(device.Cell).IsWalkable, "la case du générateur est libre");
            // Plus personne à attendre : la mission se termine par une défaite (aucun ennemi sur la carte).
            Assert.AreEqual(MissionOutcome.Defeat, mission.Outcome);
            Assert.AreEqual(MissionEndReason.ObjectiveFailed, mission.EndReason);
        }

        [UnityTest]
        public IEnumerator LastEnemyDefeated_SecuresTheZone_ButNotWhileWavesAreExpected()
        {
            yield return StartDefense(4243);
            List<Unit> reserve = Reserve();
            for (int i = 2; i < reserve.Count; i++)
            {
                reserve[i].MarkEliminated();
            }
            yield return EndTurn();
            yield return EndTurn();
            List<Unit> arrived = Enemies();
            Assert.AreEqual(2, arrived.Count);
            Kill(arrived[0]);
            yield return null;
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome);
            Kill(arrived[1]);
            yield return null;
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
            Assert.AreEqual(MissionEndReason.ZoneSecured, mission.EndReason);
            Assert.IsTrue(mission.IsZoneSecured);
        }

        private static void Kill(Unit unit)
        {
            Health health = unit.GetComponent<Health>();
            health.TakeDamage(health.Current);
        }
    }
}
