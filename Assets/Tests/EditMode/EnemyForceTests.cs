using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Difficulté (étape 40e) : le niveau de menace monte avec le temps et les victoires, et choisit les ennemis d'une mission.
    /// </summary>
    public sealed class EnemyForceTests
    {
        [TestCase(0, 0, 1)]
        [TestCase(44, 0, 1)]
        [TestCase(45, 0, 2)]
        [TestCase(0, 5, 2)]
        [TestCase(18, 3, 2)]  // deux cinquièmes + trois cinquièmes
        [TestCase(90, 10, 5)]
        [TestCase(400, 30, 8)]
        [TestCase(-5, -2, 1)]
        public void ThreatLevel_GrowsWithDaysAndVictories(int days, int victories, int expected)
        {
            Assert.AreEqual(expected, CampaignThreat.GetLevel(days, victories));
        }

        [Test]
        public void ThreatLevel_UsesTheCampaign_AndOldPlansStayAtTheFirstLevel()
        {
            var state = new CampaignState { day = 90, missionsWon = 5, missionsLost = 9 };
            Assert.AreEqual(4, CampaignThreat.GetLevel(state, null));
            Assert.AreEqual(1, CampaignThreat.GetLevel(null, null));
            Assert.AreEqual(0, JsonUtility.FromJson<MissionPlan>("{\"seed\":12}").threatLevel);
            Assert.AreEqual(1, EnemyForceRules.ClampLevel(0));
        }

        [Test]
        public void EveryLevel_HasSeveralGroups_AndANewEnemyArrivesRegularly()
        {
            EnemyForceTable table = EnemyForceTable.CreateDefault();
            var known = new HashSet<string>();
            for (int level = 1; level <= EnemyForceRules.MaxLevel; level++)
            {
                int site = 0, dispersed = 0;
                foreach (EnemyForceGroup group in table.Groups)
                {
                    if (!group.IsAvailable(level))
                    {
                        continue;
                    }
                    site += group.GuardsSite ? 1 : 0;
                    dispersed += group.GuardsSite ? 0 : 1;
                    known.UnionWith(group.Members);
                }
                Assert.GreaterOrEqual(site, 2, $"niveau {level}");
                Assert.GreaterOrEqual(dispersed, 2, $"niveau {level}");
                Assert.AreEqual(level >= 2, known.Contains("unas"), $"Unas, niveau {level}");
                Assert.AreEqual(level >= 4, known.Contains("goauld"), $"Goa'uld, niveau {level}");
                Assert.AreEqual(level >= 5, known.Contains("elite"), $"garde d'élite, niveau {level}");
                Assert.AreEqual(level >= 6, known.Contains("kull"), $"super-soldat, niveau {level}");
            }
        }

        [Test]
        public void Draw_IsRepeatable_GrowsWithTheLevel_AndKeepsTheDangerousGroupsRare()
        {
            EnemyForceTable table = EnemyForceTable.CreateDefault();
            float previous = 0f;
            for (int level = 1; level <= EnemyForceRules.MaxLevel; level++)
            {
                int total = 0;
                for (int seed = 1; seed <= 200; seed++)
                {
                    int cells = seed % 2 == 0 ? 48 * 48 : EnemyForceRules.LargeMapCells;
                    List<string[]> groups = EnemyForceRules.Draw(table, level, cells, new MapRandom(seed));
                    List<string[]> again = EnemyForceRules.Draw(table, level, cells, new MapRandom(seed));
                    Assert.AreEqual(Describe(groups), Describe(again));
                    Assert.AreEqual(EnemyForceRules.GetGroupCount(level, cells), groups.Count);

                    int count = 0, goaulds = 0, unasPairs = 0, kullPairs = 0;
                    foreach (string[] group in groups)
                    {
                        count += group.Length;
                        goaulds += group[0] == "goauld" ? 1 : 0;
                        unasPairs += group.Length == 2 && group[0] == "unas" && group[1] == "unas" ? 1 : 0;
                        kullPairs += group.Length == 2 && group[0] == "kull" && group[1] == "kull" ? 1 : 0;
                    }
                    Assert.LessOrEqual(count, 12, "4 soldats : jamais plus de 12 ennemis");
                    Assert.LessOrEqual(goaulds, 1, "un seul Goa'uld par mission");
                    Assert.LessOrEqual(unasPairs, 1);
                    Assert.LessOrEqual(kullPairs, 1);
                    total += count;
                }
                float average = total / 200f;
                Assert.GreaterOrEqual(average, previous - 0.5f, $"niveau {level} : pas de baisse nette du nombre d'ennemis");
                previous = average;
                TestContext.Out.WriteLine($"niveau {level} : {average:0.0} ennemis en moyenne");
            }
            Assert.AreEqual(6, Describe(EnemyForceRules.Draw(table, 1, 48 * 48, new MapRandom(5))).Split(',').Length, "début : 6 ennemis");
        }

        [Test]
        public void Draw_WithAnEmptyTable_StillGivesEnemies()
        {
            List<string[]> groups = EnemyForceRules.Draw(new EnemyForceTable(null), 3, 48 * 48, new MapRandom(1));
            Assert.AreEqual(3, groups.Count);
            CollectionAssert.AreEqual(new[] { "jaffa", "jaffa" }, groups[0]);
        }

        [Test]
        public void ThreatLevel_ChangesTheEnemies_NotTheMap()
        {
            for (int seed = 1; seed <= 12; seed++)
            {
                MapGenerationSettings easy = MissionMapRules.CreateSettings(null, MissionType.Elimination, seed, 4);
                MapGenerationSettings hard = MissionMapRules.CreateSettings(null, MissionType.Elimination, seed, 4, 8);
                Assert.AreEqual((easy.Width, easy.Depth, easy.Site), (hard.Width, hard.Depth, hard.Site));
                Assert.AreNotEqual(Describe(easy.EnemyGroups), Describe(hard.EnemyGroups));

                MapLayout first = MapGenerator.Generate(easy, seed), second = MapGenerator.Generate(hard, seed);
                int expected = 0;
                foreach (string[] group in hard.EnemyGroups)
                {
                    expected += group.Length;
                }
                Assert.AreEqual(expected, second.EnemyStarts.Count, $"graine {seed} : tous les ennemis ont une place");
                Assert.AreEqual(first.DeploymentCells.Count, second.DeploymentCells.Count);
                for (int z = 0; z < first.Depth; z++)
                {
                    for (int x = 0; x < first.Width; x++)
                    {
                        Assert.AreEqual(first.GetObject(x, z), second.GetObject(x, z), $"graine {seed}, case ({x}, {z})");
                    }
                }
            }
        }

        [Test]
        public void EnemyForcesFile_MatchesTheStartingValues_AndOnlyUsesKnownTypes()
        {
            var forces = UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyForceData>("Assets/Data/Enemies/EnemyForces.asset");
            Assert.IsNotNull(forces, "créé par CombatTestSceneBuilder");
            var keys = new HashSet<string>();
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:EnemyTypeData", new[] { "Assets/Data/Enemies" }))
            {
                keys.Add(UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyTypeData>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid)).Key);
            }
            EnemyForceTable table = forces.CreateTable();
            Assert.Greater(table.Groups.Count, 10);
            foreach (EnemyForceGroup group in table.Groups)
            {
                Assert.IsNotEmpty(group.Members);
                foreach (string member in group.Members)
                {
                    Assert.IsTrue(keys.Contains(member), member);
                }
            }
        }

        private static string Describe(List<string[]> groups)
        {
            var parts = new List<string>();
            foreach (string[] group in groups)
            {
                parts.Add(string.Join(",", group));
            }
            return string.Join(",", parts);
        }
    }
}
