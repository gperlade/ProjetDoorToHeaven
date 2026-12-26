using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Anneaux de transport de la carte (étape 97) : missions concernées, choix des deux plateformes, échange des places.</summary>
    public sealed class RingPadTests
    {
        private static readonly Vector2 Arrival = new Vector2(4f, 20f);
        private static readonly Vector2 Site = new Vector2(28f, 20f);

        private static TacticalGrid NewGrid(int width, int depth, System.Func<int, int, bool> isBlocked = null)
        {
            var grid = new TacticalGrid(width, depth, 1f, Vector3.zero, 0.6f);
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    grid.SetCell(new GridCell(new GridPosition(x, z), true, 0f, isBlocked != null && isBlocked(x, z)));
                }
            }
            return grid;
        }

        private static MissionPlan NewPlan(MissionType type, int seed, int level)
        {
            MissionPlan plan = MissionPlanner.CreatePlan(null, false, seed, type);
            plan.threatLevel = level;
            return plan;
        }

        private static bool TryChoose(TacticalGrid grid, int seed, out GridPosition near, out GridPosition far, List<GridPosition> enemies = null)
        {
            return RingPadRules.TryChoose(grid, Arrival, Site, null, enemies, new MapRandom(seed), out near, out far);
        }

        [Test]
        public void Rings_FollowTheSeedAndTheThreat_NeverInADefense()
        {
            int count = Enumerable.Range(1, 400).Count(seed => RingPadRules.Draw(NewPlan(MissionType.Sabotage, seed, 4), 30));
            Assert.That(count, Is.InRange(90, 150), "environ 30 %");
            Assert.IsTrue(RingPadRules.Draw(NewPlan(MissionType.Elimination, 5, 2), 100));
            Assert.IsFalse(RingPadRules.Draw(NewPlan(MissionType.Elimination, 5, 1), 100), "menace trop faible");
            Assert.IsFalse(RingPadRules.Draw(NewPlan(MissionType.Defense, 5, 4), 100));
            Assert.IsFalse(RingPadRules.Draw(NewPlan(MissionType.BaseDefense, 5, 4), 100));
            Assert.IsFalse(RingPadRules.Draw(NewPlan(MissionType.Elimination, 5, 4), 0));
            MissionPlan infested = NewPlan(MissionType.Elimination, 5, 4);
            infested.infested = true;
            Assert.IsFalse(RingPadRules.Draw(infested, 100));
        }

        [Test]
        public void Pads_AreFlatAndFarApart_OneNearTheSquad_OneAwayFromTheSite()
        {
            // Un rocher toutes les sept cases, et un fossé infranchissable en haut de la carte.
            TacticalGrid grid = NewGrid(40, 40, (x, z) => (x % 7 == 0 && z % 7 == 0) || z == 33);
            for (int seed = 1; seed <= 20; seed++)
            {
                var enemies = new List<GridPosition> { new GridPosition(28, 12), new GridPosition(34, 24) };
                Assert.IsTrue(TryChoose(grid, seed, out GridPosition near, out GridPosition far, enemies));
                foreach (GridPosition center in new[] { near, far })
                {
                    for (int i = 0; i < 9; i++)
                    {
                        Assert.IsTrue(grid.GetCell(new GridPosition(center.X + i % 3 - 1, center.Z + i / 3 - 1)).IsWalkable);
                    }
                    Assert.Less(center.Z, 33, "l'autre côté du fossé ne se rejoint pas à pied");
                }
                Assert.Less(Vector2.Distance(Arrival, new Vector2(near.X, near.Z)), 13f);
                Assert.GreaterOrEqual(Vector2.Distance(Site, new Vector2(far.X, far.Z)), RingPadRules.MinSiteDistance);
                Assert.GreaterOrEqual(Mathf.Max(Mathf.Abs(near.X - far.X), Mathf.Abs(near.Z - far.Z)), RingPadRules.MinSpacing);
                foreach (GridPosition enemy in enemies)
                {
                    Assert.GreaterOrEqual(Mathf.Max(Mathf.Abs(enemy.X - far.X), Mathf.Abs(enemy.Z - far.Z)), RingPadRules.MinEnemyDistance);
                }
                Assert.IsTrue(TryChoose(grid, seed, out GridPosition again, out GridPosition _, enemies));
                Assert.AreEqual(near, again, "la même graine redonne la même place");
            }
        }

        [Test]
        public void AMapWithoutRoom_HasNoRings()
        {
            Assert.IsFalse(TryChoose(NewGrid(40, 40, (x, z) => x % 3 == 0), 1, out _, out _), "jamais neuf cases dégagées");
            Assert.IsFalse(TryChoose(NewGrid(12, 40), 1, out GridPosition near, out GridPosition far)
                && Mathf.Max(Mathf.Abs(near.X - far.X), Mathf.Abs(near.Z - far.Z)) < RingPadRules.MinSpacing, "jamais l'une contre l'autre");
        }

        [Test]
        public void EachPassenger_KeepsItsPlaceOnThePad()
        {
            var from = new GridPosition(5, 5);
            var to = new GridPosition(20, 9);
            Assert.AreEqual(new GridPosition(21, 8), RingPadRules.GetDestination(new GridPosition(6, 4), from, to));
            Assert.IsTrue(RingPadRules.IsOnPad(new GridPosition(6, 4), from));
            Assert.IsFalse(RingPadRules.IsOnPad(new GridPosition(7, 5), from));
            Assert.IsFalse(RingPadRules.IsOnPad(new GridPosition(5, 5, 1), from), "sur le toit, au-dessus");
            Assert.AreEqual("ANNEAUX", RingPadRules.FormatLabel(0));
            Assert.AreEqual("ANNEAUX · prêts dans 1 tour", RingPadRules.FormatLabel(1));
        }
    }
}
