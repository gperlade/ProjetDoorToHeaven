using System.Collections;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Lieux de l'étape 143, dans la vraie scène de mission.</summary>
    public sealed class SiteVarietyPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Pyramid_IsClimbed_AndASoldierTalksAboutIt()
        {
            yield return StartMission(MissionType.Recovery, 5250, 3, plan => plan.site = SiteKind.Pyramid);
            Assert.AreEqual(SiteKind.Pyramid, builder.Layout.Site);
            Vector2Int goal = builder.Layout.ObjectiveCell;
            Assert.AreEqual(2, builder.Layout.GetLevel(goal.x, goal.y), "l'objectif est au sommet");
            RemoveEnemies(1);

            // Du pied de la porte des étoiles au sommet, à pied.
            Unit soldier = SquadUnits()[0];
            ReachableArea area = new GridPathfinder().ComputeReachableArea(grid, soldier.GridPosition, grid.CellIndexCount, 1);
            bool reached = false;
            foreach (Vector2Int step in new[] { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left })
            {
                reached |= area.IsReachable(new GridPosition(goal.x + step.x, goal.y + step.y));
            }
            Assert.IsTrue(reached, "on monte jusqu'à l'objectif");

            var chatter = Object.FindAnyObjectByType<SquadChatter>();
            yield return new WaitForSecondsRealtime(2.7f); // la réplique d'arrivée d'abord
            Assert.AreNotEqual("site.Pyramid", chatter.LastKey);
            PlaceNextTo(soldier, new GridPosition(goal.x, goal.y));
            Object.FindAnyObjectByType<Vision.SquadVision>().Refresh();
            yield return WaitUntil(() => chatter.LastKey == "site.Pyramid", "personne ne parle de la pyramide");
        }

        [UnityTest]
        public IEnumerator Fortress_CanBeEntered_ThroughABreach()
        {
            yield return StartMission(MissionType.Elimination, 5251, 3, plan => plan.site = SiteKind.Fortress);
            RemoveEnemies(1);
            var explosives = Object.FindAnyObjectByType<GrenadeThrower>();
            foreach (MapStructure structure in builder.Layout.Structures)
            {
                if (!structure.IsEnclosure)
                {
                    continue;
                }
                // Au milieu d'un côté où rien ne touche le mur.
                for (int x = structure.Area.xMin + 4; x < structure.Area.xMax - 4; x++)
                {
                    var inside = new GridPosition(x, structure.Area.yMin);
                    var outside = new GridPosition(x, structure.Area.yMin - 1);
                    if (!grid.GetCell(inside).IsWalkable || !grid.GetCell(outside).IsWalkable || grid.CanMoveBetween(outside, inside)
                        || !grid.TryGetEdgeBetween(inside, outside, out CellEdge edge) || edge.Kind != EdgeKind.Wall)
                    {
                        continue;
                    }
                    explosives.Detonate(null, outside, 6, 1);
                    yield return null;
                    Assert.IsTrue(grid.CanMoveBetween(outside, inside), "la brèche");
                    yield break;
                }
            }
            Assert.Fail("aucun mur d'enceinte ne convient");
        }
    }
}
