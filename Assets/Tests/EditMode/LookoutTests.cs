using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Guetteur sur un toit (étape 103) : tirage, choix du garde et de la case.</summary>
    public sealed class LookoutTests
    {
        private static MissionPlan Plan(int seed, int threat, MissionType type = MissionType.Sabotage)
        {
            MissionPlan plan = MissionPlanner.CreatePlanFromDescription("Forêt tempérée.", false, seed, type);
            plan.threatLevel = threat;
            return plan;
        }

        [Test]
        public void ALookout_ComesHalfTheTime_FromThreatLevelTwo()
        {
            int count = 0;
            for (int seed = 1; seed <= 400; seed++)
            {
                Assert.IsFalse(LookoutRules.Draw(Plan(seed, 1), 100), "trop tôt dans la campagne");
                Assert.IsFalse(LookoutRules.Draw(Plan(seed, 8), 0));
                count += LookoutRules.Draw(Plan(seed, 2), 50) ? 1 : 0;
            }
            Assert.That(count, Is.InRange(165, 235));
            Assert.IsFalse(LookoutRules.Draw(Plan(7, 5, MissionType.BaseDefense), 100));
        }

        [Test]
        public void AGuardOfTheSite_ClimbsOnAFlatRoof_FarFromTheArrival()
        {
            int placed = 0;
            foreach (SiteKind site in new[] { SiteKind.Village, SiteKind.EarthOutpost })
            {
                for (int seed = 1; seed <= 15; seed++)
                {
                    MapGenerationSettings settings = MissionMapRules.CreateSettings(null, MissionType.Elimination, seed, 4);
                    settings.Site = site;
                    settings.EnemyGroups = new List<string[]> { new[] { "officier", "jaffa", "zat" }, new[] { "jaffa", "jaffa" } };
                    MapLayout layout = MapGenerator.Generate(settings, seed);
                    List<EnemyStart> before = layout.EnemyStarts.ToList();
                    if (!LookoutRules.TryPlace(layout, seed))
                    {
                        CollectionAssert.AreEqual(before, layout.EnemyStarts, "rien ne change");
                        continue;
                    }
                    placed++;
                    string context = $"{site}, graine {seed}";
                    Assert.AreEqual(before.Count, layout.EnemyStarts.Count, context);
                    EnemyStart lookout = layout.EnemyStarts.Single(start => start.Level == 1);
                    Assert.AreEqual(1, layout.GetEnemyGroup(lookout.Letter), context);
                    Assert.AreNotEqual("officier", layout.GetEnemyTypeKey(lookout.Letter), context);
                    MapStructure building = layout.Structures[layout.GetStructureAt(lookout.X, lookout.Z)];
                    Assert.AreEqual(RoofKind.Flat, building.Roof, context);
                    Assert.IsTrue(building.HasLadder, context);
                    (int dx, int dz) = MapLayout.GetOffset(building.LadderSide);
                    Assert.AreNotEqual(new Vector2Int(building.LadderCell.x + dx, building.LadderCell.y + dz), new Vector2Int(lookout.X, lookout.Z), context);
                    float nearest = layout.DeploymentCells.Min(cell => Vector2Int.Distance(cell, new Vector2Int(lookout.X, lookout.Z)));
                    Assert.GreaterOrEqual(nearest, LookoutRules.MinArrivalDistance, context);
                }
            }
            Assert.Greater(placed, 20, "presque tous ces sites ont un toit qui convient");
        }

        [Test]
        public void WithoutAnOrdinaryGuard_NobodyClimbs()
        {
            MapGenerationSettings settings = MissionMapRules.CreateSettings(null, MissionType.Elimination, 3, 4);
            settings.Site = SiteKind.Village;
            settings.EnemyGroups = new List<string[]> { new[] { "jaffa", "unas", "kull" }, new[] { "jaffa", "jaffa" } };
            Assert.IsFalse(LookoutRules.TryPlace(MapGenerator.Generate(settings, 3), 3), "le chef reste en bas, l'Unas et le super-soldat aussi");
            Assert.IsFalse(LookoutRules.TryPlace(null, 3));
        }
    }
}
