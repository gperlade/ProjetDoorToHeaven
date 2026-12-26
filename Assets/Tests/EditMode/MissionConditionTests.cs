using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Conditions de mission (étape 93) : tirage selon le monde et la mission, effets, textes, prime, sonde.</summary>
    public sealed class MissionConditionTests
    {
        private static MissionPlan Plan(string description, MissionType type = MissionType.Recovery, int seed = 7, int threat = 3)
        {
            MissionPlan plan = MissionPlanner.CreatePlanFromDescription(description, false, seed, type);
            plan.threatLevel = threat;
            return plan;
        }

        private static HashSet<MissionCondition> DrawMany(string description, MissionType type, int threat, out int none, int chance = 100)
        {
            var drawn = new HashSet<MissionCondition>();
            none = 0;
            for (int seed = 1; seed <= 400; seed++)
            {
                MissionCondition condition = MissionConditionRules.Draw(Plan(description, type, seed, threat), chance);
                drawn.Add(condition);
                none += condition == MissionCondition.None ? 1 : 0;
            }
            return drawn;
        }

        [Test]
        public void TheWeather_FollowsTheClimate()
        {
            HashSet<MissionCondition> forest = DrawMany("Forêt tempérée.", MissionType.Recovery, 3, out int none);
            Assert.AreEqual(0, none, "100 % de chances : toujours une condition.");
            CollectionAssert.IsSupersetOf(forest, new[] { MissionCondition.Rain, MissionCondition.Fog, MissionCondition.LowGravity,
                MissionCondition.SolarFlare, MissionCondition.AmmoDepot, MissionCondition.SupplyConvoy, MissionCondition.Garrison });
            Assert.IsFalse(forest.Contains(MissionCondition.Sandstorm) || forest.Contains(MissionCondition.Blizzard));

            HashSet<MissionCondition> desert = DrawMany("Désert de sable rouge.", MissionType.Recovery, 3, out _);
            Assert.IsTrue(desert.Contains(MissionCondition.Sandstorm));
            Assert.IsFalse(desert.Contains(MissionCondition.Rain) || desert.Contains(MissionCondition.Fog) || desert.Contains(MissionCondition.Blizzard));

            HashSet<MissionCondition> snow = DrawMany("Toundra glacée.", MissionType.Recovery, 3, out _);
            Assert.IsTrue(snow.Contains(MissionCondition.Blizzard));
            Assert.IsFalse(snow.Contains(MissionCondition.Rain) || snow.Contains(MissionCondition.Sandstorm));
        }

        [Test]
        public void SomeMissions_NeverHaveACondition_OrOnlySome()
        {
            Assert.IsFalse(MissionConditionRules.IsPossible(Plan("Forêt.", MissionType.BaseDefense), MissionCondition.LowGravity), "Sous terre.");
            Assert.IsFalse(MissionConditionRules.IsPossible(Plan("Vaisseau goa'uld en orbite."), MissionCondition.LowGravity), "À bord d'un vaisseau.");
            Assert.AreEqual(MissionCondition.None, MissionConditionRules.Draw(MissionPlanner.CreatePlanFromDescription("Forêt.", true, 7), 100), "Carte de test.");
            Assert.AreEqual(MissionCondition.None, MissionConditionRules.Draw(null, 100));

            HashSet<MissionCondition> defense = DrawMany("Forêt.", MissionType.Defense, 5, out _);
            foreach (MissionCondition absent in new[] { MissionCondition.Rain, MissionCondition.SolarFlare, MissionCondition.SupplyConvoy, MissionCondition.Garrison })
            {
                Assert.IsFalse(defense.Contains(absent), $"{absent} n'a pas de sens en défense.");
            }
            Assert.IsFalse(MissionConditionRules.IsPossible(Plan("Forêt.", threat: 1), MissionCondition.Garrison), "Pas au premier niveau de menace.");
            Assert.IsFalse(MissionConditionRules.IsPossible(Plan("Forêt.", threat: 1), MissionCondition.SolarFlare), "Aucun renfort à empêcher.");
            MissionPlan story = Plan("Forêt.");
            story.siteGuards = new[] { "jaffa" };
            Assert.IsFalse(MissionConditionRules.IsPossible(story, MissionCondition.Garrison), "L'histoire choisit ses gardes.");
            MissionPlan infested = Plan("Forêt.");
            infested.infested = true;
            Assert.IsFalse(MissionConditionRules.IsPossible(infested, MissionCondition.AmmoDepot));
            Assert.IsTrue(MissionConditionRules.IsPossible(infested, MissionCondition.Rain));
        }

        [Test]
        public void TheDraw_DependsOnlyOnTheSeed_AndOnTheChance()
        {
            for (int seed = 1; seed < 30; seed++)
            {
                Assert.AreEqual(MissionConditionRules.Draw(Plan("Forêt.", seed: seed), 100), MissionConditionRules.Draw(Plan("Forêt.", seed: seed), 100));
            }
            DrawMany("Forêt.", MissionType.Recovery, 3, out int never, 0);
            Assert.AreEqual(400, never);
            DrawMany("Forêt.", MissionType.Recovery, 3, out int half, 50);
            Assert.That(half, Is.InRange(160, 240), "À peu près une mission sur deux.");
        }

        [Test]
        public void TheFirstMission_IsAlwaysOrdinary()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1 };
            var address = new DiscoveredAddress { designation = "P3X-100", description = "Désert de sable rouge." };
            int withCondition = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                state.missionsWon = 0;
                Assert.AreEqual(MissionCondition.None, MissionPlanner.CreateCampaignPlan(state, settings, address, new System.Random(seed)).condition);
                state.missionsWon = 1;
                withCondition += MissionPlanner.CreateCampaignPlan(state, settings, address, new System.Random(seed)).condition != MissionCondition.None ? 1 : 0;
            }
            Assert.That(withCondition, Is.InRange(8, 32));
        }

        [Test]
        public void Effects_AreTheSameForBothSides_AndLimited()
        {
            Assert.AreEqual(0.6f, MissionConditionRules.GetVisionFactor(MissionCondition.Fog, TimeOfDay.Day), 0.001f);
            Assert.AreEqual(0.7f, MissionConditionRules.GetVisionFactor(MissionCondition.None, TimeOfDay.Night), 0.001f);
            Assert.AreEqual(0.5f, MissionConditionRules.GetVisionFactor(MissionCondition.Fog, TimeOfDay.Night), 0.001f, "Jamais moins de 10 cases.");
            Assert.AreEqual(2, MissionConditionRules.GetMovementBonus(MissionCondition.LowGravity));
            Assert.AreEqual(-1, MissionConditionRules.GetMovementBonus(MissionCondition.Blizzard));
            Assert.AreEqual(15, MissionConditionRules.GetShotPenalty(MissionCondition.Sandstorm, 9f));
            Assert.AreEqual(0, MissionConditionRules.GetShotPenalty(MissionCondition.Sandstorm, 8f));
            Assert.AreEqual(0, MissionConditionRules.GetShotPenalty(MissionCondition.Rain, 15f));
        }

        [Test]
        public void EveryCondition_HasATextThatFits()
        {
            foreach (MissionCondition condition in System.Enum.GetValues(typeof(MissionCondition)))
            {
                string text = MissionConditionRules.Format(condition);
                Assert.AreEqual(condition == MissionCondition.None, text.Length == 0);
                Assert.LessOrEqual(text.Length, 100, text);
            }
        }

        [Test]
        public void AReinforcedGarrison_AddsAGroup_AndTheProbeCountsIt()
        {
            MissionPlan plan = Plan("Forêt.");
            List<string> usual = CampaignProbe.GetEnemies(plan, null, out _, out _);
            plan.condition = MissionCondition.Garrison;
            List<string> reinforced = CampaignProbe.GetEnemies(plan, null, out _, out _);
            Assert.Greater(reinforced.Count, usual.Count);
            Assert.LessOrEqual(reinforced.Count, usual.Count + MissionConditionRules.GarrisonMaxSize);
            CollectionAssert.AreEqual(usual, reinforced.GetRange(0, usual.Count), "Les autres ennemis ne changent pas.");
        }

        [Test]
        public void AnAmmoDepot_AlwaysHasCratesAndBarrels()
        {
            for (int seed = 1; seed <= 12; seed++)
            {
                MissionPlan plan = Plan("Forêt.", seed: seed);
                int usual = CountCrates(plan);
                plan.condition = MissionCondition.AmmoDepot;
                Assert.GreaterOrEqual(CountCrates(plan), 8, $"graine {seed}, {usual} d'habitude");
            }
        }

        private static int CountCrates(MissionPlan plan)
        {
            MapGenerationSettings settings = MissionMapRules.CreateSettings(null, plan.type, plan.seed, 4, plan.threatLevel);
            MissionConditionRules.Apply(settings, plan, null);
            MapLayout layout = MapGenerator.Generate(settings, plan.seed);
            int count = 0;
            for (int z = 0; z < layout.Depth; z++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    char symbol = layout.GetObject(x, z);
                    count += symbol == MapLayout.CrateSymbol || symbol == MapLayout.BarrelSymbol ? 1 : 0;
                }
            }
            return count;
        }

        [Test]
        public void VictoryAgainstAGarrison_PaysAReward()
        {
            var state = new CampaignState { budget = 1000 };
            var report = new MissionReport { victory = true, missionType = MissionType.Elimination, condition = MissionCondition.Garrison };
            MissionRewards.Apply(state, report, null, null);
            Assert.AreEqual(41000, state.budget);
            StringAssert.StartsWith("Garnison renforcée vaincue : prime de 40", MissionRewards.FormatCondition(report));

            var defeat = new MissionReport { condition = MissionCondition.Garrison };
            MissionRewards.Apply(state, defeat, null, null);
            Assert.AreEqual(41000, state.budget);
            Assert.IsEmpty(MissionRewards.FormatCondition(defeat));
        }

        [Test]
        public void TheProbe_AnnouncesTheCondition_AndTheSaveKeepsIt()
        {
            MissionPlan plan = Plan("Désert de sable.");
            plan.condition = MissionCondition.Sandstorm;
            var state = new CampaignState { probe = new ProbeData { designation = "P3X-100", hoursLeft = 24, plan = plan } };
            state = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.AreEqual(MissionCondition.Sandstorm, state.probe.plan.condition);
            StringAssert.Contains("Tempête de sable", CampaignProbe.FormatReport(state, "P3X-100", new ProbeRules(0, 2, null, null)));
        }

        [Test]
        public void Throws_GoFarther_InLowGravity()
        {
            var grid = new TacticalGrid(20, 20, 1f, Vector3.zero, 0.5f);
            for (int i = 0; i < 400; i++)
            {
                grid.SetCell(new GridCell(new GridPosition(i % 20, i / 20), true, 0f, false));
            }
            var from = new GridPosition(1, 1);
            var owner = new GameObject("Condition");
            try
            {
                Assert.AreEqual(GrenadeTargetStatus.OutOfRange, GrenadeRules.CheckTarget(grid, from, new GridPosition(14, 1), 10f, 0));
                MissionConditions.Set(owner, MissionCondition.LowGravity);
                Assert.AreEqual(GrenadeTargetStatus.Valid, GrenadeRules.CheckTarget(grid, from, new GridPosition(14, 1), 10f, 0));
                Assert.AreEqual(GrenadeTargetStatus.OutOfRange, GrenadeRules.CheckTarget(grid, from, new GridPosition(16, 1), 10f, 0));
            }
            finally
            {
                MissionConditions.Set(owner, MissionCondition.None);
                Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void TheRainLoop_IsAudible_WithoutAClick()
        {
            float[] samples = WeatherView.CreateRain(22050);
            float sum = 0f, peak = 0f;
            foreach (float sample in samples)
            {
                sum += sample * sample;
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }
            Assert.That(Mathf.Sqrt(sum / samples.Length), Is.InRange(0.05f, 0.4f));
            Assert.LessOrEqual(peak, 1f);
        }
    }
}
