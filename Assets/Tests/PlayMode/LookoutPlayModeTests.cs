using System.Collections;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Guetteur sur un toit (étape 103), en mode Play : il est vraiment sur le toit, il y garde son poste et il tire d'en haut.</summary>
    public sealed class LookoutPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheLookout_StandsOnTheRoof_AndShootsFromAbove()
        {
            MissionMapBuilder.SiteOverrideForTests = SiteKind.Village;
            yield return StartMission(MissionType.Elimination, 5150, 3, plan => plan.lookout = true);
            Assert.IsTrue(builder.HasLookout);
            Unit lookout = Enemies().Find(enemy => enemy.GridPosition.Level == 1);
            Assert.IsNotNull(lookout, "personne sur les toits");
            GridPosition post = lookout.GridPosition;
            Assert.IsTrue(grid.GetCell(post).IsWalkable);
            Assert.AreEqual(grid.GridToWorld(post).y, lookout.transform.position.y, 0.1f);
            foreach (Unit enemy in Enemies())
            {
                if (enemy != lookout)
                {
                    enemy.MarkEliminated();
                }
            }
            SetType(lookout, "jaffa");

            // Un soldat à découvert, au sol, à quelques cases : il a l'avantage de la hauteur et il tire.
            Unit soldier = SquadUnits()[0];
            soldier.GetComponent<Health>().SetMaxHealth(40);
            GridPosition ground = FindOpenCellSeenFrom(post);
            Assert.IsTrue(soldier.PlaceAt(ground));
            Object.FindAnyObjectByType<Vision.SquadVision>().Refresh();
            var prediction = new ShotPrediction();
            prediction.Compute(grid, lookout, lookout.GetComponent<Combatant>(), soldier);
            Assert.IsTrue(System.Linq.Enumerable.Any(prediction.Modifiers, modifier => modifier.Value > 0), "avantage de hauteur");
            Object.FindAnyObjectByType<EnemyAwareness>().AlertForTests(lookout.GetComponent<EnemyGroupMember>().GroupId, true);
            int shots = 0;
            Object.FindAnyObjectByType<EnemyTurnController>().ShotAnnounced += (shooter, target, chance) => shots += shooter == lookout ? 1 : 0;
            yield return EndTurn();
            Assert.Greater(shots, 0);
            Assert.IsFalse(lookout.IsEliminated);
            Assert.IsTrue(grid.GetCell(lookout.GridPosition).IsWalkable);
        }

        [TearDown]
        public void RestoreSite() => MissionMapBuilder.SiteOverrideForTests = null;

        private GridPosition FindOpenCellSeenFrom(GridPosition post)
        {
            for (int distance = 6; distance < 14; distance++)
            {
                for (int dz = -distance; dz <= distance; dz++)
                {
                    for (int dx = -distance; dx <= distance; dx++)
                    {
                        var cell = new GridPosition(post.X + dx, post.Z + dz);
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) == distance && grid.IsInside(cell) && grid.GetCell(cell).IsWalkable && !grid.GetCell(cell).IsOccupied
                            && LineOfSight.HasLineOfSight(grid.GridToWorld(post), grid.GridToWorld(cell), LayerMask.GetMask("Ground", "Obstacle")))
                        {
                            return cell;
                        }
                    }
                }
            }
            Assert.Fail("aucune case vue du toit");
            return default;
        }
    }
}
