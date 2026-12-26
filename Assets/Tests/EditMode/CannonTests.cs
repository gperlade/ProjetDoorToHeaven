using System;
using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Canons de défense goa'uld (étape 94) : tirage, place parmi les gardes, place sur la carte, piratage, fiche.</summary>
    public sealed class CannonTests
    {
        private static MissionPlan Plan(int seed, int threat, MissionType type = MissionType.Sabotage, string description = "Forêt tempérée.")
        {
            MissionPlan plan = MissionPlanner.CreatePlanFromDescription(description, false, seed, type);
            plan.threatLevel = threat;
            return plan;
        }

        private static EnemyForceData Forces => AssetDatabase.LoadAssetAtPath<EnemyForceData>("Assets/Data/Enemies/EnemyForces.asset");

        [Test]
        public void Cannons_ComeWithTheThreat_AndNeverWhereTheyMakeNoSense()
        {
            int one = 0, two = 0;
            for (int seed = 1; seed <= 400; seed++)
            {
                Assert.AreEqual(0, CannonRules.Draw(Plan(seed, 2), 100), "trop tôt dans la campagne");
                Assert.AreEqual(0, CannonRules.Draw(Plan(seed, 8), 0));
                one += CannonRules.Draw(Plan(seed, 3), 35);
                two += CannonRules.Draw(Plan(seed, 6), 35);
            }
            Assert.That(one, Is.InRange(110, 170), "environ 35 missions sur 100");
            Assert.AreEqual(one * 2, two, "deux canons à partir du niveau 6");

            Assert.IsFalse(CannonRules.IsPossible(Plan(7, 5, MissionType.Defense)));
            Assert.IsFalse(CannonRules.IsPossible(Plan(7, 5, MissionType.BaseDefense)));
            Assert.IsFalse(CannonRules.IsPossible(Plan(7, 5, MissionType.Sabotage, "Vaisseau goa'uld en orbite.")));
            MissionPlan story = Plan(7, 5);
            story.siteGuards = new[] { "montu" };
            Assert.IsFalse(CannonRules.IsPossible(story), "l'histoire choisit ses gardes");
            MissionPlan infested = Plan(7, 5);
            infested.infested = true;
            Assert.IsFalse(CannonRules.IsPossible(infested));
            Assert.IsFalse(CannonRules.IsPossible(null));
        }

        [Test]
        public void ACannon_ReplacesAGuard_NeverALeader()
        {
            var settings = new MapGenerationSettings();
            settings.EnemyGroups.Add(new[] { "officier", "jaffa", "zat" });
            settings.EnemyGroups.Add(new[] { "goauld", "elite" });
            MissionPlan plan = Plan(7, 6);
            plan.cannons = 2;
            CannonRules.Apply(settings, plan);
            Assert.AreEqual(5, settings.EnemyGroups.Sum(group => group.Length), "autant d'ennemis qu'avant");
            CollectionAssert.AreEqual(new[] { "officier" }, settings.EnemyGroups[0]);
            CollectionAssert.AreEqual(new[] { "goauld", "elite" }, settings.EnemyGroups[1]);
            CollectionAssert.AreEqual(new[] { CannonRules.Key, CannonRules.Key }, settings.EnemyGroups[2]);
            Assert.AreEqual(3, settings.GroupBehaviors.Count);
            Assert.AreEqual(EnemyGroupBehavior.Post, settings.GroupBehaviors[2]);

            CannonRules.Apply(settings, Plan(7, 6));
            Assert.AreEqual(3, settings.EnemyGroups.Count, "aucun canon dans ce plan");
        }

        [Test]
        public void OnTheMap_ACannonStandsInTheOpen_AndBlocksNothing()
        {
            int missing = 0, checkedCannons = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:MapEnvironmentData", new[] { "Assets/Data/Maps" }))
            {
                var environment = AssetDatabase.LoadAssetAtPath<MapEnvironmentData>(AssetDatabase.GUIDToAssetPath(guid));
                if (environment.Id == EnvironmentChoice.Ship || environment.Id == EnvironmentChoice.Base)
                {
                    continue;
                }
                for (int seed = 1; seed <= 12; seed++)
                {
                    MissionPlan plan = Plan(seed, 6, MissionTypeRules.All[seed % MissionTypeRules.All.Length]);
                    if (!CannonRules.IsPossible(plan))
                    {
                        continue;
                    }
                    plan.cannons = 2;
                    MapGenerationSettings settings = MissionMapRules.CreateSettings(environment.CreateGenerationSettings(), plan.type, seed, 4,
                        plan.threatLevel, Forces.CreateTable());
                    CannonRules.Apply(settings, plan);
                    MapLayout layout = MapGenerator.Generate(settings, seed);
                    List<EnemyStart> cannons = layout.EnemyStarts.Where(start => layout.GetEnemyTypeKey(start.Letter) == CannonRules.Key).ToList();
                    missing += 2 - cannons.Count;
                    foreach (EnemyStart cannon in cannons)
                    {
                        checkedCannons++;
                        Assert.Less(layout.GetStructureAt(cannon.X, cannon.Z), 0, "dehors");
                        foreach (Vector2Int cell in layout.StartCells)
                        {
                            Assert.Greater(Vector2.Distance(cell, new Vector2(cannon.X, cannon.Z)), 6f, "loin de la zone d'arrivée");
                        }
                    }
                }
            }
            Assert.Greater(checkedCannons, 40);
            Assert.LessOrEqual(missing, checkedCannons / 50, "une carte trop encombrée peut en avoir moins");
        }

        /// <summary>Avec les canons posés comme des obstacles, toutes les cases libres restent accessibles depuis la zone d'arrivée.</summary>
        [Test]
        public void ACannon_NeverCutsAPassage()
        {
            var forest = AssetDatabase.FindAssets("t:MapEnvironmentData", new[] { "Assets/Data/Maps" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapEnvironmentData>(AssetDatabase.GUIDToAssetPath(guid))).First(map => map.Id == EnvironmentChoice.Forest);
            for (int seed = 1; seed <= 15; seed++)
            {
                MissionPlan plan = Plan(seed, 6);
                MapLayout without = Generate(forest, plan, seed);
                plan.cannons = 2;
                MapLayout with = Generate(forest, plan, seed);
                List<EnemyStart> cannons = with.EnemyStarts.Where(start => with.GetEnemyTypeKey(start.Letter) == CannonRules.Key).ToList();
                Assert.AreEqual(CountReachable(without, new List<EnemyStart>()) - cannons.Count, CountReachable(without, cannons), $"graine {seed}");
            }
        }

        private static MapLayout Generate(MapEnvironmentData environment, MissionPlan plan, int seed)
        {
            MapGenerationSettings settings = MissionMapRules.CreateSettings(environment.CreateGenerationSettings(), plan.type, seed, 4, plan.threatLevel, Forces.CreateTable());
            CannonRules.Apply(settings, plan);
            return MapGenerator.Generate(settings, seed);
        }

        private static int CountReachable(MapLayout layout, List<EnemyStart> blockers)
        {
            var grid = new Grid.TacticalGrid(layout.Width, layout.Depth, 1f, Vector3.zero, MapGenerator.MaxStepHeight);
            for (int z = 0; z < layout.Depth; z++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    float height = layout.GetLevel(x, z) + (layout.GetRamp(x, z) != RampDirection.None ? 0.5f : 0f);
                    bool obstacle = layout.GetObject(x, z) != MapLayout.EmptySymbol || layout.IsGateFootprint(x, z)
                        || blockers.Any(start => start.X == x && start.Z == z);
                    grid.SetCell(new Grid.GridCell(new Grid.GridPosition(x, z), true, height, obstacle));
                }
            }
            var origin = new Grid.GridPosition(layout.StartCells[0].x, layout.StartCells[0].y);
            return new Grid.GridPathfinder().ComputeReachableArea(grid, origin, layout.Width * layout.Depth, 1).ReachableCells.Count;
        }

        [Test]
        public void Hacking_IsSureUpClose_AndRiskyFromAfar()
        {
            Assert.AreEqual(100, HackRules.GetChance(1));
            Assert.AreEqual(65, HackRules.GetChance(2));
            Assert.AreEqual(65, HackRules.GetChance(8));
            Assert.AreEqual(0, HackRules.GetChance(9));
            Assert.AreEqual(5, HackRules.GetDistance(new Grid.GridPosition(2, 3), new Grid.GridPosition(7, 1)));
        }

        [Test]
        public void TheCannonSheet_IsComplete_AndTheProbeSeesIt()
        {
            EnemyTypeData cannon = Forces.FindSpecial(CannonRules.Key);
            Assert.IsNotNull(cannon);
            Assert.IsTrue(cannon.IsStationary && cannon.ImmuneToStun && !cannon.CarriesGrenade && !cannon.SeeksCover);
            Assert.IsNotNull(cannon.Weapon);
            Assert.IsNotNull(cannon.Armor);
            StringAssert.Contains("Fixé au sol", UnitEnemyType.FormatTraits(cannon));
            StringAssert.Contains("65 %", UnitEnemyType.FormatTraits(cannon));

            string[] hackers = AssetDatabase.FindAssets("t:SoldierClassData").Select(guid => AssetDatabase.LoadAssetAtPath<SoldierClassData>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(soldier => soldier.CanHack).Select(soldier => soldier.DisplayName).ToArray();
            CollectionAssert.AreEqual(new[] { "Scientifique" }, hackers);

            MissionPlan plan = Plan(7, 4);
            int before = CampaignProbe.GetEnemies(plan, Forces.CreateTable(), out _, out _).Count;
            plan.cannons = 1;
            plan = JsonUtility.FromJson<MissionPlan>(JsonUtility.ToJson(plan));
            List<string> enemies = CampaignProbe.GetEnemies(plan, Forces.CreateTable(), out _, out _);
            Assert.AreEqual(before, enemies.Count);
            Assert.AreEqual(1, enemies.Count(key => key == CannonRules.Key));
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:CampaignSettings")[0]));
            Assert.AreEqual("Canon de défense", settings.ProbeRules.EnemyName(CannonRules.Key));
        }
    }
}
