using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Comportements des groupes d'ennemis (étape 41) : tirage, plan de carte, trajets de patrouille, derniers ennemis.</summary>
    public sealed class EnemyGroupBehaviorTests
    {
        [Test]
        public void EveryBehavior_HasAKey_ReadBackFromTheMap()
        {
            foreach (EnemyGroupBehavior behavior in Enum.GetValues(typeof(EnemyGroupBehavior)))
            {
                Assert.IsTrue(EnemyGroupRules.TryParse(" " + EnemyGroupRules.GetKey(behavior).ToUpperInvariant() + " ", out EnemyGroupBehavior read));
                Assert.AreEqual(behavior, read);
            }
            Assert.IsFalse(EnemyGroupRules.TryParse("danse", out _));
            Assert.IsNotEmpty(EnemyGroupRules.FormatTrait(EnemyGroupBehavior.Sentinel));
            Assert.IsEmpty(EnemyGroupRules.FormatTrait(EnemyGroupBehavior.Patrol), "le joueur ne sait pas tout");
        }

        [Test]
        public void Draw_TheSiteIsGuarded_AndTheRareBehaviorsWaitForTheirLevel()
        {
            var counts = new Dictionary<EnemyGroupBehavior, int>();
            for (int seed = 1; seed <= 300; seed++)
            {
                List<EnemyGroupBehavior> easy = EnemyGroupRules.Draw(3, 1, new MapRandom(seed));
                Assert.AreEqual(EnemyGroupBehavior.Post, easy[0]);
                CollectionAssert.DoesNotContain(easy, EnemyGroupBehavior.Sentinel);
                CollectionAssert.DoesNotContain(easy, EnemyGroupBehavior.Reinforcement);

                List<EnemyGroupBehavior> hard = EnemyGroupRules.Draw(4, 5, new MapRandom(seed));
                CollectionAssert.AreEqual(hard, EnemyGroupRules.Draw(4, 5, new MapRandom(seed)));
                Assert.IsTrue(hard[0] == EnemyGroupBehavior.Post || hard[0] == EnemyGroupBehavior.Sentinel);
                Assert.LessOrEqual(hard.FindAll(behavior => behavior == EnemyGroupBehavior.Reinforcement).Count, 1);
                foreach (EnemyGroupBehavior behavior in hard)
                {
                    counts.TryGetValue(behavior, out int count);
                    counts[behavior] = count + 1;
                }
            }
            Assert.That(counts[EnemyGroupBehavior.Sentinel], Is.InRange(45, 105), "1 site sur 4");
            Assert.That(counts[EnemyGroupBehavior.Patrol], Is.InRange(330, 470), "4 groupes dispersés sur 9");
            Assert.Greater(counts[EnemyGroupBehavior.Reinforcement], 100);
        }

        [TestCase(3, 0, true)]
        [TestCase(4, 0, false)]
        [TestCase(2, 1, false)]
        [TestCase(0, 0, false)]
        public void LastEnemies_HuntTheSquad(int inPlay, int alerted, bool expected)
        {
            Assert.AreEqual(expected, EnemyGroupRules.ShouldHunt(inPlay, alerted));
        }

        [Test]
        public void Layout_BehaviorsAreWrittenAndReadBack_AndMistakesAreExplained()
        {
            var layout = MapLayout.CreateEmpty(8, 8);
            layout.AddSoldierStart(1, 0, 0);
            layout.AddEnemy('a', 6, 6, 1, "jaffa");
            layout.AddEnemy('b', 6, 1, 2, "zat");
            layout.SetGroupBehavior(2, EnemyGroupBehavior.Patrol);
            string text = layout.ToText("essai");
            MapLayout read = MapLayout.Parse(text, "copie");
            Assert.AreEqual(EnemyGroupBehavior.Assault, read.GetGroupBehavior(1));
            Assert.AreEqual(EnemyGroupBehavior.Patrol, read.GetGroupBehavior(2));

            var error = Assert.Catch<Exception>(() => MapLayout.Parse(text.Replace("2 : patrouille", "7 : patrouille"), "faute"));
            StringAssert.Contains("[BEHAVIORS]", error.Message);
        }

        [Test]
        public void GeneratedMaps_GiveABehaviorToEveryGroup()
        {
            MapGenerationSettings settings = MissionMapRules.CreateSettings(null, MissionType.Elimination, 15, 4, 6);
            Assert.AreEqual(settings.EnemyGroups.Count, settings.GroupBehaviors.Count);
            Assert.AreNotSame(settings.GroupBehaviors, settings.Clone().GroupBehaviors);
            MapLayout layout = MapGenerator.Generate(settings, 15);
            for (int i = 0; i < settings.GroupBehaviors.Count; i++)
            {
                Assert.AreEqual(settings.GroupBehaviors[i], layout.GetGroupBehavior(i + 1));
            }
        }

        [Test]
        public void PatrolRoute_IsALoop_FarFromTheArrival()
        {
            TacticalGrid grid = CreateGrid(40, 40);
            var start = new GridPosition(28, 28);
            var arrival = new GridPosition(5, 5);
            var pathfinder = new GridPathfinder();
            ReachableArea area = pathfinder.ComputeReachableArea(grid, start, 7, 4);
            for (int seed = 1; seed <= 40; seed++)
            {
                List<GridPosition> route = PatrolPlanner.CreateRoute(area, arrival, new MapRandom(seed));
                Assert.AreEqual(3, route.Count);
                Assert.AreEqual(start, route[2], "retour au départ");
                Assert.Greater(PatrolPlanner.FlatDistance(route[0], route[1]), 5f, "les deux points ne sont pas au même endroit");
                for (int i = 0; i < 2; i++)
                {
                    Assert.That(area.GetDistance(route[i]), Is.InRange(PatrolPlanner.MinWaypointSteps, PatrolPlanner.MaxWaypointSteps));
                    Assert.GreaterOrEqual(PatrolPlanner.FlatDistance(route[i], arrival), PatrolPlanner.MinDistanceToArrival);
                }
            }
            ReachableArea nearArrival = pathfinder.ComputeReachableArea(grid, new GridPosition(3, 3), 7, 1);
            Assert.IsEmpty(PatrolPlanner.CreateRoute(nearArrival, arrival, new MapRandom(1)), "aucune case assez loin : pas de patrouille");
        }

        [Test]
        public void PatrolStep_StopsAfterOneAction_AndTheOthersFollowTheLeader()
        {
            TacticalGrid grid = CreateGrid(40, 40);
            var pathfinder = new GridPathfinder();
            ReachableArea area = pathfinder.ComputeReachableArea(grid, new GridPosition(10, 10), 7, 4);
            var path = new List<GridPosition>();
            Assert.IsTrue(PatrolPlanner.TryGetStep(area, new GridPosition(22, 10), 7, path));
            Assert.AreEqual(8, path.Count, "départ compris");
            Assert.AreEqual(new GridPosition(17, 10), path[7]);
            Assert.IsTrue(PatrolPlanner.TryGetStep(area, new GridPosition(12, 10), 7, path));
            Assert.AreEqual(3, path.Count, "point plus proche : chemin entier");
            Assert.IsFalse(PatrolPlanner.TryGetStep(area, new GridPosition(39, 39), 7, path), "trop loin");

            ReachableArea follower = pathfinder.ComputeReachableArea(grid, new GridPosition(9, 11), 7, 4);
            GridPosition cell = PatrolPlanner.ChooseFollowerCell(follower, new GridPosition(17, 10), 7);
            Assert.LessOrEqual(follower.GetDistance(cell), 7);
            Assert.Less(PatrolPlanner.FlatDistance(cell, new GridPosition(17, 10)), 3.5f);
            Assert.Greater(PatrolPlanner.FlatDistance(cell, new GridPosition(17, 10)), 1.4f, "pas collé au chef");
        }

        private static TacticalGrid CreateGrid(int width, int depth)
        {
            var grid = new TacticalGrid(width, depth, 1f, Vector3.zero, 0.6f);
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    grid.SetCell(new GridCell(new GridPosition(x, z), true, 0f, false));
                }
            }
            return grid;
        }
    }
}
