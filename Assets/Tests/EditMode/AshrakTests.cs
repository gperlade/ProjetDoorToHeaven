using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Ashrak (étape 89) : sa fiche, son camouflage, ses choix, et la traque dans la campagne.</summary>
    public sealed class AshrakTests
    {
        private const int Day = 24;

        private static EnemyForceData Forces => AssetDatabase.LoadAssetAtPath<EnemyForceData>("Assets/Data/Enemies/EnemyForces.asset");

        private static StoryRules NewStory(AshrakRules rules) => new StoryRules(null, 10, 12, 20, 1, ashrak: rules);

        private static CampaignState NewState()
        {
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1, storyInitialized = true, confidence = 50, invasionPoints = 3 * 10 * Day };
            state.soldiers.Add(new SoldierRecord { id = 1, name = "Un", rank = 1, xp = 90 });
            state.soldiers.Add(new SoldierRecord { id = 2, name = "Deux", rank = 3, xp = 10 });
            state.soldiers.Add(new SoldierRecord { id = 3, name = "Trois", rank = 3, xp = 40 });
            return state;
        }

        [Test]
        public void TheData_IsLinked_AndHeFightsWithABlade()
        {
            EnemyTypeData ashrak = Forces.Ashrak;
            Assert.IsNotNull(ashrak);
            Assert.AreEqual(AshrakSpawn.Key, ashrak.Key);
            Assert.IsTrue(ashrak.IsUnique && ashrak.IsCloaked && ashrak.IsMeleeOnly && ashrak.HasMelee);
            Assert.IsFalse(ashrak.ImmuneToStun, "il peut être capturé");
            Assert.Greater(ashrak.EnergyShield, 0);
            StringAssert.Contains("Camouflage", UnitEnemyType.FormatTraits(ashrak));
            Assert.IsFalse(Forces.Infestation.Find(InfestationRules.ReplicatorKey).IsCloaked);
        }

        [Test]
        public void TheCloak_FallsWhenHeStrikes_AndStaysOffForATurnWhenHeIsHit()
        {
            var cloak = new CloakState();
            Assert.IsTrue(cloak.IsUp);
            Assert.IsTrue(cloak.Drop());
            Assert.IsFalse(cloak.Drop(), "déjà tombé");
            Assert.IsTrue(cloak.BeginTurn(), "pas touché : il disparaît");
            Assert.IsTrue(cloak.Jam());
            Assert.IsTrue(cloak.IsJammed);
            Assert.IsFalse(cloak.BeginTurn(), "touché : il reste visible un tour");
            Assert.IsFalse(cloak.IsUp);
            Assert.IsTrue(cloak.BeginTurn(), "puis l'appareil remarche");
            Assert.IsTrue(cloak.IsUp);
        }

        [Test]
        public void HeWaits_OutOfSight_AsCloseAsHeCan()
        {
            var costs = new[] { 1, 2, 1, 3, 0 };
            var distances = new[] { 6f, 6f, 3f, 5f, 1f };
            var safe = new[] { true, true, false, true, true };
            Assert.AreEqual(0, HunterRules.ChooseStalkCell(costs, distances, safe, 2, 20f), "la moins chère à distance égale, jamais trop près");
            Assert.AreEqual(2, HunterRules.ChooseStalkCell(costs, distances, safe, 2, 6f), "un seul chemin, près d'un soldat : il le prend");
            Assert.AreEqual(-1, HunterRules.ChooseStalkCell(costs, distances, safe, 2, 3f), "il ne recule pas");
        }

        [Test]
        public void EveryMap_HasRoomForHim_AndTheOthersKeepTheirPlace()
        {
            for (int seed = 1; seed <= 24; seed++)
            {
                int level = 3 + seed % 6;
                MissionType type = seed % 2 == 0 ? MissionType.Elimination : MissionType.Recovery;
                MapGenerationSettings plain = MissionMapRules.CreateSettings(null, type, seed, 4, level);
                MapGenerationSettings hunted = MissionMapRules.CreateSettings(null, type, seed, 4, level);
                AshrakSpawn.Apply(hunted);
                MapLayout before = MapGenerator.Generate(plain, seed);
                MapLayout after = MapGenerator.Generate(hunted, seed);
                Assert.IsEmpty(after.Validate(), $"graine {seed}");
                Assert.AreEqual(before.EnemyStarts.Count + 1, after.EnemyStarts.Count, $"graine {seed}");
                EnemyStart last = after.EnemyStarts[after.EnemyStarts.Count - 1];
                Assert.AreEqual(AshrakSpawn.Key, after.GetEnemyTypeKey(last.Letter), $"graine {seed}");
                Assert.AreEqual(plain.EnemyGroups.Count + 1, after.GetEnemyGroup(last.Letter), $"graine {seed}");
                Assert.LessOrEqual(last.Letter, 'q', $"graine {seed} : il reste des lettres pour les renforts");
            }
            Assert.AreEqual(0, AshrakSpawn.GetHealthBonus(3));
            Assert.AreEqual(3, AshrakSpawn.GetHealthBonus(8));
        }

        [Test]
        public void MontuSendsHim_ThenAnotherOne_ButNotForever()
        {
            var rules = new AshrakRules { FirstMinDays = 10, FirstMaxDays = 10, MinDays = 5, MaxDays = 5, MaxHunters = 2 };
            StoryRules story = NewStory(rules);
            CampaignState state = NewState();
            for (int hour = 0; hour < 10 * Day - 1; hour++)
            {
                CampaignAshrak.Progress(state, 1, story, new Random(1));
            }
            Assert.IsFalse(CampaignAshrak.IsActive(state));
            Assert.IsEmpty(CampaignAshrak.FormatProgressLine(state));
            CampaignAshrak.Progress(state, 1, story, new Random(1));
            Assert.IsTrue(CampaignAshrak.IsActive(state));
            Assert.IsNotEmpty(CampaignAshrak.FormatProgressLine(state));
            Assert.AreEqual(1, state.storyNews.Count);
            StoryNews news = state.storyNews[0];
            Assert.AreEqual("UN ASHRAK À NOS TROUSSES", StoryText.FormatNewsTitle(news, story));
            StringAssert.Contains("Tok'ra", StoryText.FormatNewsBody(news, state, story));
            state.storyNews.Clear();

            Win(state, story, AshrakOutcome.Killed);
            CampaignAshrak.Progress(state, 5 * Day, story);
            Assert.IsTrue(CampaignAshrak.IsActive(state), "un autre arrive");
            StringAssert.Contains("un autre", StoryText.FormatNewsBody(state.storyNews[0], state, story));
            Win(state, story, AshrakOutcome.Captured);
            CampaignAshrak.Progress(state, 100 * Day, story);
            Assert.IsFalse(CampaignAshrak.IsActive(state), "plus personne à payer");
        }

        private static void Win(CampaignState state, StoryRules story, AshrakOutcome outcome)
        {
            CampaignAshrak.ApplyMission(state, new MissionReport { victory = true, ashrak = outcome }, story);
            Assert.IsFalse(CampaignAshrak.IsActive(state));
        }

        [Test]
        public void HeComesMoreAndMoreLikely_AndChoosesTheBestSoldier()
        {
            var rules = new AshrakRules { Chance = 40, ChancePerQuietMission = 30 };
            StoryRules story = NewStory(rules);
            CampaignState state = NewState();
            Assert.AreEqual(0, CampaignAshrak.GetChance(state, rules));
            state.ashrak.active = true;
            Assert.AreEqual(40, CampaignAshrak.GetChance(state, rules));
            CampaignAshrak.ApplyMission(state, new MissionReport { victory = true }, story);
            CampaignAshrak.ApplyMission(state, new MissionReport(), story);
            Assert.AreEqual(100, CampaignAshrak.GetChance(state, rules));

            MissionPlan plan = MissionPlanner.CreatePlanFromDescription("Forêt tempérée.", false, 7, MissionType.Sabotage);
            CampaignAshrak.PreparePlan(state, story, new[] { 1, 2, 3 }, plan, new Random(1));
            Assert.IsTrue(plan.ashrak);
            Assert.AreEqual(3, plan.ashrakTargetId, "même grade que le 2, mais plus d'expérience");
            Assert.AreEqual(1, CampaignAshrak.ChooseTarget(state, new[] { 1 }));

            var report = new MissionReport { ashrak = AshrakOutcome.Escaped };
            CampaignAshrak.ApplyMission(state, report, story);
            Assert.AreEqual(40, CampaignAshrak.GetChance(state, rules), "il s'est montré : il redevient prudent");
            StringAssert.Contains("reviendra", CampaignAshrak.FormatReport(report));
            Assert.IsTrue(CampaignAshrak.IsActive(state));
        }

        [Test]
        public void HeStaysAway_FromStoriesShipsBasesAndReplicators()
        {
            MissionPlan Plan(MissionType type, string description = "Forêt tempérée.") => MissionPlanner.CreatePlanFromDescription(description, false, 7, type);
            Assert.IsTrue(CampaignAshrak.CanCome(Plan(MissionType.Elimination)));
            Assert.IsTrue(CampaignAshrak.CanCome(Plan(MissionType.Capture)));
            Assert.IsFalse(CampaignAshrak.CanCome(null));
            Assert.IsFalse(CampaignAshrak.CanCome(Plan(MissionType.Defense)));
            Assert.IsFalse(CampaignAshrak.CanCome(Plan(MissionType.BaseDefense)));
            Assert.IsFalse(CampaignAshrak.CanCome(Plan(MissionType.Elimination, CampaignReplicators.ShipDescription)));
            Assert.IsFalse(CampaignAshrak.CanCome(Plan(MissionType.Elimination, "Désert de sable. " + CampaignReplicators.PlanetDetail)));
            MissionPlan story = Plan(MissionType.Sabotage);
            story.siteGuards = new[] { "montu" };
            Assert.IsFalse(CampaignAshrak.CanCome(story));
        }

        [Test]
        public void BeatingHim_PleasesEveryone_AndIsSaved()
        {
            var rules = new AshrakRules { Confidence = 5, InvasionReduction = 1 };
            StoryRules story = NewStory(rules);
            CampaignState state = NewState();
            state.ashrak.active = true;
            var report = new MissionReport { victory = true, ashrak = AshrakOutcome.Killed };
            CampaignAshrak.ApplyMission(state, report, story, new Random(2));
            Assert.AreEqual(55, state.confidence);
            Assert.AreEqual(2 * 10 * Day, state.invasionPoints);
            Assert.AreEqual(1, state.ashrak.beaten);
            Assert.Greater(state.ashrak.hoursToNext, 0);
            StringAssert.Contains("est mort", CampaignAshrak.FormatReport(report));
            StringAssert.Contains("+5", CampaignAshrak.FormatReport(report));
            CampaignState loaded = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.AreEqual(1, loaded.ashrak.beaten);
            Assert.AreEqual(state.ashrak.hoursToNext, loaded.ashrak.hoursToNext);
        }

        [Test]
        public void ACapturedAshrak_HasALotToSay()
        {
            InterrogationProfile profile = new InterrogationRules().Find(AshrakSpawn.Key);
            Assert.AreEqual(AshrakSpawn.Key, profile.typeKey);
            Assert.GreaterOrEqual(profile.outcomes.Length, 3);
        }

        [Test]
        public void TheProjectSettings_SendHim()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            Assert.IsNotNull(settings.StoryRules.Ashrak);
            Assert.Greater(settings.StoryRules.Ashrak.FirstMinDays, 25, "pas avant que l'équipe sache se battre");
        }
    }
}
