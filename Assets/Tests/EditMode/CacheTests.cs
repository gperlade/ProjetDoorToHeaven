using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Caches ennemies (étape 71) : délais, contenu, cases choisies par le générateur, matériaux rapportés, textes.</summary>
    public sealed class CacheTests
    {
        private CacheSettings settings;

        [SetUp]
        public void CreateSettings()
        {
            settings = new CacheSettings();
        }

        [TestCase(12, 6)]
        [TestCase(18, 7)]
        [TestCase(24, 8)]
        [TestCase(44, 12)]
        [TestCase(200, 12)]
        public void TurnLimit_LeavesTimeToWalkThere(int distance, int expected)
        {
            Assert.AreEqual(expected, CacheRules.GetTurnLimit(settings, distance));
        }

        [Test]
        public void Content_IsNaquadahThenTrinium_AndGrowsWithTheThreat()
        {
            Assert.AreEqual((4, 0), CacheRules.GetContent(settings, 0, 1));
            Assert.AreEqual((0, 4), CacheRules.GetContent(settings, 1, 2));
            Assert.AreEqual((5, 0), CacheRules.GetContent(settings, 0, 3));
            Assert.AreEqual((0, 7), CacheRules.GetContent(settings, 1, 7));
        }

        [Test]
        public void Caches_AreForMissionsWhereTheSquadMoves()
        {
            foreach (MissionType type in Enum.GetValues(typeof(MissionType)))
            {
                Assert.AreEqual(type != MissionType.Defense && type != MissionType.Evacuation && type != MissionType.BaseDefense && type != MissionType.Ambush && type != MissionType.Recapture && type != MissionType.Study, CacheRules.HasCaches(settings, type), type.ToString());
            }
            settings.enabled = false;
            Assert.IsFalse(CacheRules.HasCaches(settings, MissionType.Recovery));
        }

        [Test]
        public void Generator_PlacesCachesOnFreeReachableCells_FarFromEachOther()
        {
            int maps = 0, complete = 0;
            string[] environments = { "Forest", "Desert", "Snow" };
            foreach (MissionType type in new[] { MissionType.Elimination, MissionType.Recovery, MissionType.Rescue, MissionType.Sabotage })
            {
                for (int seed = 1; seed <= 12; seed++)
                {
                    var data = AssetDatabase.LoadAssetAtPath<MapEnvironmentData>($"Assets/Data/Maps/Environment_{environments[seed % 3]}.asset");
                    MapGenerationSettings mapSettings = MissionMapRules.CreateSettings(data.CreateGenerationSettings(), type, seed * 31, 5, 1 + seed % 7);
                    MapLayout layout = MapGenerator.Generate(mapSettings, seed * 31);
                    string map = $"{type} {seed}";
                    maps++;
                    complete += layout.CacheSpots.Count == CacheRules.Distances.Length ? 1 : 0;
                    Assert.LessOrEqual(layout.CacheSpots.Count, CacheRules.Distances.Length, map);
                    for (int i = 0; i < layout.CacheSpots.Count; i++)
                    {
                        (Vector2Int cell, int distance) = layout.CacheSpots[i];
                        Assert.That(distance, Is.InRange(CacheRules.Distances[0].x, CacheRules.Distances[1].y), map);
                        Assert.AreEqual(MapLayout.EmptySymbol, layout.GetObject(cell.x, cell.y), map + " : case occupée");
                        Assert.IsFalse(layout.IsUnderRoof(cell.x, cell.y), map);
                        foreach (EnemyStart enemy in layout.EnemyStarts)
                        {
                            Assert.IsFalse(enemy.X == cell.x && enemy.Z == cell.y, map + " : sur un ennemi");
                        }
                        if (layout.HasObjective)
                        {
                            Assert.GreaterOrEqual(Vector2Int.Distance(cell, layout.ObjectiveCell), CacheRules.MinObjectiveGap, map);
                        }
                        for (int j = 0; j < i; j++)
                        {
                            Assert.GreaterOrEqual(Vector2Int.Distance(cell, layout.CacheSpots[j].cell), CacheRules.MinGap, map);
                        }
                    }
                    MapLayout again = MapGenerator.Generate(mapSettings, seed * 31);
                    CollectionAssert.AreEqual(layout.CacheSpots, again.CacheSpots, map + " : même graine, mêmes caches");
                }
            }
            Assert.GreaterOrEqual(complete, maps * 9 / 10, "presque toutes les cartes ont leurs deux caches");
        }

        [Test]
        public void Materials_AreKept_EvenAfterALostMission()
        {
            var state = new CampaignState { naquadah = 2, trinium = 1 };
            var report = new MissionReport { victory = false, naquadah = 8, trinium = 8, cacheNaquadah = 5, cacheTrinium = 4 };
            CampaignMaterials.Collect(state, report);
            Assert.AreEqual(7, state.naquadah, "la cache, mais pas la récolte de la zone");
            Assert.AreEqual(5, state.trinium);

            StringAssert.Contains("Caches ennemies : ", CacheRules.FormatReport(report));
            StringAssert.Contains("5 naquadah", CacheRules.FormatReport(report));
            Assert.IsEmpty(CacheRules.FormatReport(new MissionReport()));
            Assert.AreEqual("+4 trinium", CacheRules.FormatTaken(0, 4));
        }

        [Test]
        public void Hud_SaysHowManyTurnsAreLeft()
        {
            Assert.IsEmpty(CacheRules.FormatHud(0, 3));
            StringAssert.Contains("Caches ennemies : 2 (encore 5 tours)", CacheRules.FormatHud(2, 5));
            StringAssert.Contains("Caches ennemies : 1 (dernier tour)", CacheRules.FormatHud(1, 1));
            Assert.AreEqual("NAQUADAH\n7 tours", CacheRules.FormatMarker(true, 7));
            Assert.AreEqual("TRINIUM\ndernier tour", CacheRules.FormatMarker(false, 1));
        }

        [Test]
        public void Chest_NeverBlocksTheGrid()
        {
            GameObject chest = AssetDatabase.LoadAssetAtPath<StructureKitData>("Assets/Data/Maps/StructureKit.asset").CacheChest;
            Assert.IsNotNull(chest);
            Assert.IsTrue(chest.TryGetComponent(out MissionCache _));
            Assert.IsEmpty(chest.GetComponentsInChildren<Collider>(true));
        }
    }
}
