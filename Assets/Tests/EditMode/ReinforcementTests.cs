using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Renforts par anneaux de transport (étape 43) : nombre de vagues, composition, calendrier et place des anneaux.</summary>
    public sealed class ReinforcementTests
    {
        [Test]
        public void WaveCount_GrowsWithTheThreat_AndIsLowerForEliminations()
        {
            Assert.AreEqual(0, ReinforcementRules.GetWaveCount(MissionType.Recovery, 1));
            Assert.AreEqual(1, ReinforcementRules.GetWaveCount(MissionType.Recovery, 2));
            Assert.AreEqual(1, ReinforcementRules.GetWaveCount(MissionType.Sabotage, 4));
            Assert.AreEqual(1, ReinforcementRules.GetWaveCount(MissionType.Rescue, 5));
            Assert.AreEqual(2, ReinforcementRules.GetWaveCount(MissionType.Rescue, 6));
            Assert.AreEqual(2, ReinforcementRules.GetWaveCount(MissionType.Rescue, 99));
            Assert.AreEqual(0, ReinforcementRules.GetWaveCount(MissionType.Elimination, 5));
            Assert.AreEqual(1, ReinforcementRules.GetWaveCount(MissionType.Elimination, 6));
        }

        [Test]
        public void Wave_IsADispersedGroupOfTheLevel_SmallerForASmallSquad_AndReproducible()
        {
            EnemyForceTable table = EnemyForceTable.CreateDefault();
            for (int level = EnemyForceRules.MinLevel; level <= EnemyForceRules.MaxLevel; level++)
            {
                for (int seed = 1; seed <= 40; seed++)
                {
                    string[] wave = ReinforcementRules.DrawWave(table, level, 4, new MapRandom(seed));
                    CollectionAssert.AreEqual(wave, ReinforcementRules.DrawWave(table, level, 4, new MapRandom(seed)));
                    bool found = false;
                    foreach (EnemyForceGroup group in table.Groups)
                    {
                        found |= !group.GuardsSite && !group.OncePerMission && group.IsAvailable(level)
                            && string.Join(",", group.Members) == string.Join(",", wave);
                    }
                    Assert.IsTrue(found, $"niveau {level} : {string.Join(",", wave)}");
                    Assert.LessOrEqual(ReinforcementRules.DrawWave(table, level, 2, new MapRandom(seed)).Length, 2);
                }
            }
        }

        /// <summary>Étape 57 : jusqu'au niveau 5, une vague de renforts n'a pas plus de deux ennemis, sauf dans les défenses.</summary>
        [Test]
        public void Wave_IsSmallUntilLevel5_ExceptInDefenses()
        {
            Assert.AreEqual(2, ReinforcementRules.GetMaxWaveSize(MissionType.Recovery, 5));
            Assert.AreEqual(int.MaxValue, ReinforcementRules.GetMaxWaveSize(MissionType.Recovery, 6));
            Assert.AreEqual(int.MaxValue, ReinforcementRules.GetMaxWaveSize(MissionType.Defense, 2));
            Assert.AreEqual(int.MaxValue, ReinforcementRules.GetMaxWaveSize(MissionType.BaseDefense, 2));

            EnemyForceTable table = EnemyForceTable.CreateDefault();
            int largest = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                int max = ReinforcementRules.GetMaxWaveSize(MissionType.Sabotage, 5);
                Assert.LessOrEqual(ReinforcementRules.DrawWave(table, 5, 4, new MapRandom(seed), max).Length, 2);
                largest = Mathf.Max(largest, ReinforcementRules.DrawWave(table, 5, 4, new MapRandom(seed)).Length);
            }
            Assert.Greater(largest, 2, "sans la limite, des vagues plus grosses existent à ce niveau");
        }

        [Test]
        public void Wave_WithAnEmptyTable_IsTwoJaffas()
        {
            CollectionAssert.AreEqual(new[] { "jaffa", "jaffa" },
                ReinforcementRules.DrawWave(new EnemyForceTable(null), 3, 4, new MapRandom(1)));
        }

        [Test]
        public void Schedule_WarnsOneTurnBeforeEachWave_AndLeavesARestBetweenWaves()
        {
            var schedule = new ReinforcementSchedule(2);
            Assert.AreEqual(ReinforcementStep.None, schedule.Advance(false));
            Assert.AreEqual(ReinforcementStep.Announce, schedule.Advance(true));
            Assert.IsTrue(schedule.IsIncoming);
            Assert.AreEqual(0, schedule.NextWave);
            Assert.AreEqual(ReinforcementStep.Arrive, schedule.Advance(true));
            Assert.IsFalse(schedule.IsIncoming);
            Assert.AreEqual(1, schedule.NextWave);
            Assert.AreEqual(ReinforcementStep.None, schedule.Advance(true));
            Assert.AreEqual(ReinforcementStep.Announce, schedule.Advance(true));
            Assert.AreEqual(ReinforcementStep.Arrive, schedule.Advance(true));
            Assert.AreEqual(ReinforcementStep.None, schedule.Advance(true));
            Assert.AreEqual(ReinforcementStep.None, schedule.Advance(true));
        }

        [Test]
        public void Schedule_WithoutWaves_OrCancelled_DoesNothing()
        {
            var none = new ReinforcementSchedule(0);
            Assert.AreEqual(ReinforcementStep.None, none.Advance(true));

            var cancelled = new ReinforcementSchedule(1);
            Assert.AreEqual(ReinforcementStep.Announce, cancelled.Advance(true));
            cancelled.Cancel();
            Assert.IsFalse(cancelled.IsIncoming);
            Assert.AreEqual(ReinforcementStep.None, cancelled.Advance(true));
        }

        [Test]
        public void Site_IsAnOpenSquare_FarFromSoldiersAndFromTheArrivalZone()
        {
            var blocked = new HashSet<Vector2Int>();
            for (int z = 0; z < 40; z++)
            {
                for (int x = 0; x < 20; x++)
                {
                    if ((x + z) % 3 == 0)
                    {
                        blocked.Add(new Vector2Int(x, z)); // moitié gauche encombrée : aucun carré libre
                    }
                }
            }
            TacticalGrid grid = CreateGrid(40, 40, blocked);
            var soldiers = new[] { new GridPosition(28, 20), new GridPosition(30, 22) };
            var arrival = new[] { new Vector2Int(36, 36), new Vector2Int(35, 36) };
            for (int seed = 1; seed <= 25; seed++)
            {
                Assert.IsTrue(ReinforcementRules.TryChooseSite(grid, soldiers, arrival, new MapRandom(seed), out GridPosition site));
                Assert.GreaterOrEqual(site.X, 20);
                foreach (GridPosition soldier in soldiers)
                {
                    Assert.GreaterOrEqual(Distance(site, soldier.X, soldier.Z), ReinforcementRules.MinDistance);
                }
                Assert.GreaterOrEqual(Distance(site, 36, 36), ReinforcementRules.MinArrivalZoneDistance);
            }
        }

        [Test]
        public void Site_IsRefused_WhenNoOpenSquareExists()
        {
            var blocked = new HashSet<Vector2Int>();
            for (int z = 0; z < 20; z++)
            {
                for (int x = z % 2; x < 20; x += 2)
                {
                    blocked.Add(new Vector2Int(x, z));
                }
            }
            Assert.IsFalse(ReinforcementRules.TryChooseSite(CreateGrid(20, 20, blocked), new GridPosition[0], null, new MapRandom(1), out _));
        }

        [Test]
        public void ArrivalCells_StartAtTheCenter_AndSkipTakenCells()
        {
            TacticalGrid grid = CreateGrid(10, 10, new HashSet<Vector2Int> { new Vector2Int(4, 4) });
            var site = new GridPosition(5, 5);
            List<GridPosition> cells = ReinforcementRules.GetArrivalCells(grid, site, 3);
            Assert.AreEqual(3, cells.Count);
            Assert.AreEqual(site, cells[0]);
            CollectionAssert.AllItemsAreUnique(cells);
            CollectionAssert.DoesNotContain(cells, new GridPosition(4, 4));
        }

        private static float Distance(GridPosition site, int x, int z)
        {
            return Vector2.Distance(new Vector2(site.X, site.Z), new Vector2(x, z));
        }

        private static TacticalGrid CreateGrid(int width, int depth, HashSet<Vector2Int> blocked)
        {
            var grid = new TacticalGrid(width, depth, 1f, Vector3.zero, 0.6f);
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    grid.SetCell(new GridCell(new GridPosition(x, z), true, 0f, blocked.Contains(new Vector2Int(x, z))));
                }
            }
            return grid;
        }
    }
}
