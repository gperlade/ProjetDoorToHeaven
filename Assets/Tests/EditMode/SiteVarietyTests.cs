using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Lieux de l'étape 143 : quand ils sortent, et ce qu'ils imposent à la carte. Leur construction est testée dans StructureTests.</summary>
    public sealed class SiteVarietyTests
    {
        private static MissionPlan Plan(MissionType type, int seed, string environment = EnvironmentChoice.Forest)
        {
            return new MissionPlan { seed = seed, type = type, environmentId = environment, threatLevel = 3 };
        }

        [Test]
        public void Draw_FollowsTheChance_AndIsTheSameForTheSameSeed()
        {
            int found = 0;
            for (int seed = 1; seed <= 1000; seed++)
            {
                SiteKind kind = SiteVarietyRules.Draw(Plan(MissionType.Elimination, seed), 40);
                Assert.AreEqual(kind, SiteVarietyRules.Draw(Plan(MissionType.Elimination, seed), 40));
                found += kind != SiteKind.None ? 1 : 0;
                Assert.AreEqual(SiteKind.None, SiteVarietyRules.Draw(Plan(MissionType.Elimination, seed), 0));
                Assert.AreNotEqual(SiteKind.None, SiteVarietyRules.Draw(Plan(MissionType.Elimination, seed), 100));
            }
            Assert.That(found, Is.InRange(340, 460));
        }

        [Test]
        public void EachMission_HasItsFavoritePlace()
        {
            foreach ((MissionType type, SiteKind favorite) in new[] { (MissionType.Recovery, SiteKind.Pyramid), (MissionType.Study, SiteKind.Pyramid),
                (MissionType.Sabotage, SiteKind.NaquadahMine), (MissionType.Capture, SiteKind.Fortress) })
            {
                var counts = new Dictionary<SiteKind, int>();
                for (int seed = 1; seed <= 600; seed++)
                {
                    SiteKind kind = SiteVarietyRules.Draw(Plan(type, seed), 100);
                    counts[kind] = counts.TryGetValue(kind, out int count) ? count + 1 : 1;
                }
                foreach (SiteKind kind in SiteVarietyRules.Kinds)
                {
                    Assert.IsTrue(counts.ContainsKey(kind), $"{type} : {kind} sort aussi");
                    Assert.IsTrue(kind == favorite || counts[favorite] > counts[kind], $"{type} : {favorite} avant {kind}");
                }
            }
        }

        [Test]
        public void MissionsWithTheirOwnPlace_KeepIt()
        {
            foreach (MissionType type in new[] { MissionType.Defense, MissionType.Evacuation, MissionType.BaseDefense, MissionType.Recapture, MissionType.Ambush })
            {
                Assert.IsFalse(SiteVarietyRules.IsPossible(Plan(type, 5)), type.ToString());
            }
            Assert.IsFalse(SiteVarietyRules.IsPossible(Plan(MissionType.Sabotage, 5, EnvironmentChoice.Ship)), "vaisseau");
            Assert.IsFalse(SiteVarietyRules.IsPossible(null));
            MissionPlan plan = Plan(MissionType.Elimination, 5);
            Assert.IsTrue(SiteVarietyRules.IsPossible(plan));
            plan.infested = true;
            Assert.IsFalse(SiteVarietyRules.IsPossible(plan), "Réplicateurs");
            plan.infested = false;
            plan.site = SiteKind.CrashedShip;
            Assert.IsFalse(SiteVarietyRules.IsPossible(plan), "épave");
            plan.site = SiteKind.None;
            plan.siteGuards = new[] { "montu" };
            Assert.IsFalse(SiteVarietyRules.IsPossible(plan), "histoire");
        }

        [Test]
        public void EveryEnvironment_CanHoldThem_WithEveryLiquidAndRelief()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:MapEnvironmentData"))
            {
                var environment = AssetDatabase.LoadAssetAtPath<MapEnvironmentData>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (SiteKind kind in SiteVarietyRules.Kinds)
                {
                    int variant = 0;
                    foreach (LiquidKind liquid in new[] { LiquidKind.None, LiquidKind.Ponds, LiquidKind.Sea, LiquidKind.Lava })
                    {
                        int seed = 400 + variant * 17 + (int)kind;
                        MapGenerationSettings settings = MissionMapRules.CreateSettings(environment.CreateGenerationSettings(), MissionType.Recovery, seed, 6, 1 + variant * 2);
                        MissionMapRules.ApplyVariant(settings, (TerrainVariant)(variant % 4), liquid);
                        MissionMapRules.ApplyStory(settings, kind, null);
                        MapLayout layout = MapGenerator.Generate(settings, seed); // lève une exception si la carte est mauvaise
                        string context = $"{environment.name}, {kind}, {liquid}\n{layout.ToText()}";
                        Assert.AreEqual(kind, layout.Site, context);
                        Assert.IsTrue(layout.SiteArea.Contains(layout.ObjectiveCell), context);
                        variant++;
                    }
                }
            }
        }

        [Test]
        public void SomeoneHasSomethingToSay_AboutEachPlace()
        {
            foreach (SiteKind kind in MissionMapRules.SiteKinds)
            {
                Assert.IsTrue(SquadLines.Has("site." + kind), kind.ToString());
            }
            foreach (SiteKind kind in SiteVarietyRules.Kinds)
            {
                Assert.IsTrue(SquadLines.Has("site." + kind), kind.ToString());
                Assert.AreNotEqual("aucun", SiteKindNames.Get(kind));
            }
            Assert.AreEqual(0, SquadChatter.GetDistance(new DoorToHeaven.Grid.GridPosition(5, 5), new RectInt(4, 4, 3, 3)));
            Assert.AreEqual(3, SquadChatter.GetDistance(new DoorToHeaven.Grid.GridPosition(9, 5), new RectInt(4, 4, 3, 3)));
        }

        [Test]
        public void Mine_HasMoreContainersThanATemple()
        {
            var kit = AssetDatabase.LoadAssetAtPath<StructureKitData>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:StructureKitData")[0]));
            int mine = 0, temple = 0;
            for (int x = 0; x < 200; x++)
            {
                mine += kit.GetProp(MapLayout.CrateSymbol, SiteKind.NaquadahMine, x, 3, 12).TryGetComponent(out Combat.ExplosiveCover _) ? 1 : 0;
                temple += kit.GetProp(MapLayout.CrateSymbol, SiteKind.Temple, x, 3, 12).TryGetComponent(out Combat.ExplosiveCover _) ? 1 : 0;
            }
            Assert.Greater(mine, temple + 20);
        }
    }
}
