using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Embuscade d'une expédition (étape 122) : carte, règles, choix du joueur et suites de chaque issue.</summary>
    public sealed class AmbushTests
    {
        private const int Day = 24;
        private ExpeditionRules rules;
        private StoryRules story;
        private CampaignState state;

        [SetUp]
        public void CreateCampaign()
        {
            rules = new ExpeditionRules
            {
                Progression = ProgressionRules.CreateDefault(), Medical = MedicalRules.Default, Discovery = new DiscoveryRules(240, _ => null),
                Recruitment = new RecruitmentRules(25000, 3 * Day, 4, new[] { "Class_Soldat" }), VolunteerRank = _ => 1
            };
            story = new StoryRules(null, 8, 12, 20, 1, string.Empty, null, null, null, null, rules);
            state = CampaignRules.CreateNew(500000, 2027, 1, 1, new List<(string, string)>
            {
                ("Alpha", "Class_Soldat"), ("Bravo", "Class_Scientifique"), ("Charlie", "Class_Jaffa"), ("Delta", "Class_Soldat")
            });
            state.storyInitialized = true;
            state.day = 10;
            state.confidence = 50;
            CampaignExpedition.Progress(state, 1, story, new Random(1));
            state.storyNews.Clear();
        }

        private void FallIntoAmbush(ExpeditionType type = ExpeditionType.Naquadah)
        {
            var offer = new ExpeditionOffer { type = type, world = "G4K-731", description = "Toundra glacée. Un camp abandonné." };
            state.expedition.offers.Insert(0, offer);
            Assert.AreEqual(ExpeditionCheck.Ok, CampaignExpedition.TryLaunch(state, offer, new[] { 1, 2 }, rules));
            state.expedition.risk = 100;
            CampaignExpedition.Progress(state, state.expedition.hoursLeft, story, new Random(4));
            Assert.IsTrue(CampaignExpedition.IsAmbushed(state));
        }

        private MissionReport Fight(bool victory, params int[] dead)
        {
            List<int> team = CampaignExpedition.StartAmbush(state);
            CollectionAssert.AreEqual(new[] { 1, 2 }, team);
            Assert.IsTrue(state.soldiers[0].IsAvailable, "de retour dans l'effectif pour le combat");
            var report = new MissionReport
            {
                victory = victory, missionType = MissionType.Ambush, destination = "G4K-731",
                endReason = victory ? MissionEndReason.ObjectiveDone : MissionEndReason.SquadLost
            };
            report.sentSoldierIds.AddRange(team);
            report.deadSoldierIds.AddRange(dead);
            foreach (int id in team)
            {
                report.soldierResults.Add(new SoldierMissionResult { soldierId = id, maxHealth = 5 });
            }
            CampaignRules.ApplyMissionResult(state, report, 1, null, rules.Medical, rules.Progression, null, null, null, story);
            return report;
        }

        [Test]
        public void Ambush_StopsTime_AndAsksTheCommander()
        {
            FallIntoAmbush();
            StoryNews news = state.storyNews.Single();
            Assert.AreEqual(StoryNewsType.ExpeditionAmbush, news.type);
            Assert.AreEqual("EMBUSCADE", StoryText.FormatNewsTitle(news, story));
            string text = StoryText.FormatNewsBody(news, state, story);
            StringAssert.Contains("Alpha et Bravo rentraient de G4K-731", text);
            StringAssert.Contains("+8 naquadah", text);
            Assert.LessOrEqual(CampaignExpedition.FightLabel.Length, 22);
            Assert.LessOrEqual(CampaignExpedition.AbandonLabel.Length, 22);
            Assert.IsTrue(CampaignExpedition.IsAmbushDecision(state));
            Assert.IsTrue(CampaignExpedition.IsActive(state));
            Assert.AreEqual(SoldierStatus.Away, state.soldiers[0].status);
            Assert.AreEqual(0, state.naquadah);
            StringAssert.Contains("EMBUSCADE", CampaignExpedition.FormatProgressLine(state));

            // Le temps qui passe quand même ne la double pas, et ne la fait jamais disparaître.
            CampaignExpedition.Progress(state, Day, story, new Random(1));
            Assert.AreEqual(1, state.storyNews.Count);
            state.storyNews.Clear();
            CampaignExpedition.Progress(state, 1, story, new Random(1));
            Assert.IsTrue(CampaignExpedition.IsAmbushDecision(state));

            var loaded = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.IsTrue(CampaignExpedition.IsAmbushDecision(loaded), "la décision est sauvegardée");
        }

        [Test]
        public void Abandon_CostsTheRewardAndAWound()
        {
            FallIntoAmbush();
            Assert.IsTrue(CampaignExpedition.AbandonAmbush(state, story, new Random(2)));
            Assert.IsFalse(CampaignExpedition.IsActive(state));
            Assert.AreEqual(0, state.naquadah, "tout a été abandonné");
            Assert.AreEqual(1, state.soldiers.Count(soldier => soldier.status == SoldierStatus.Wounded));
            Assert.Greater(state.soldiers[0].xp, 0);
            Assert.AreEqual(StoryNewsType.ExpeditionBack, state.storyNews.Single().type);
            StringAssert.Contains("abandonné", state.storyNews[0].detail);
            Assert.IsFalse(CampaignExpedition.AbandonAmbush(state, story), "une seule fois");
        }

        [Test]
        public void Fight_Won_KeepsEverything()
        {
            FallIntoAmbush();
            int day = state.day;
            MissionReport report = Fight(true);
            Assert.AreEqual(day, state.day, "ils rentraient déjà");
            Assert.AreEqual(8, state.naquadah);
            Assert.IsFalse(CampaignExpedition.IsActive(state));
            Assert.AreEqual(0, state.soldiers.Count(soldier => soldier.status == SoldierStatus.Away));
            Assert.AreEqual(1, state.missionsWon);
            StoryNews news = state.storyNews.Single(item => item.type == StoryNewsType.ExpeditionBack);
            StringAssert.Contains("Alpha et Bravo sont sortis vivants", news.detail);
            StringAssert.Contains("+8 naquadah", news.detail);
            Assert.AreEqual("L'équipe a franchi la porte", MissionEndText.GetSentence(report.missionType, report.endReason));
        }

        [Test]
        public void Fight_OneSurvivorIsEnough_ButALostTeamLosesAll()
        {
            FallIntoAmbush(ExpeditionType.Trinium);
            Fight(true, 1);
            Assert.AreEqual(12, state.trinium);
            StringAssert.Contains("Bravo est sorti vivant", state.storyNews.Single(item => item.type == StoryNewsType.ExpeditionBack).detail);
            Assert.AreEqual(SoldierStatus.Dead, state.soldiers[0].status);

            CreateCampaign();
            FallIntoAmbush(ExpeditionType.Trinium);
            Fight(false, 1, 2);
            Assert.AreEqual(0, state.trinium);
            StringAssert.Contains("perdue", state.storyNews.Single(item => item.type == StoryNewsType.ExpeditionBack).detail);
            Assert.AreEqual(2, state.LivingSoldierCount);
        }

        [Test]
        public void Plan_IsAnAmbush_WithoutTheUsualExtras()
        {
            var destination = new AmbushDestination(new ExpeditionOffer { world = "G4K-731", description = "Toundra glacée. Un camp abandonné." });
            Assert.AreEqual(MissionType.Ambush, MissionAssignment.GetType(state, destination));
            MissionPlan plan = MissionPlanner.CreateCampaignPlan(state, null, destination, new Random(3));
            Assert.AreEqual(MissionType.Ambush, plan.type);
            Assert.AreEqual(EnvironmentChoice.Snow, plan.environmentId);
            plan.threatLevel = 8;
            Assert.IsFalse(CannonRules.IsPossible(plan));
            Assert.IsFalse(PriestRules.IsPossible(plan));
            Assert.IsFalse(RingPadRules.IsPossible(plan));
            Assert.IsFalse(CampaignAshrak.CanCome(plan));
            Assert.IsFalse(CacheRules.HasCaches(new CacheSettings(), plan.type));
            Assert.IsFalse(MissionConditionRules.IsPossible(plan, MissionCondition.SolarFlare));
            Assert.IsFalse(MissionConditionRules.IsPossible(plan, MissionCondition.Garrison));
            Assert.IsTrue(MissionConditionRules.IsPossible(plan, MissionCondition.Fog));
            Assert.IsFalse(MissionTypeRules.All.Contains(MissionType.Ambush));
        }

        [Test]
        public void FewEnemies_AndMoreOfThemLater()
        {
            Assert.AreEqual((2, 1), AmbushRules.GetGroupSizes(1, 2));
            Assert.AreEqual((2, 1), AmbushRules.GetGroupSizes(5, 2));
            Assert.AreEqual((2, 2), AmbushRules.GetGroupSizes(8, 2));
            Assert.AreEqual((3, 2), AmbushRules.GetGroupSizes(3, 4), "missions d'essai : à la taille de l'équipe");
            Assert.AreEqual(1, ReinforcementRules.GetWaveCount(MissionType.Ambush, 1));
            Assert.AreEqual(2, ReinforcementRules.GetWaveCount(MissionType.Ambush, 7));
            Assert.AreEqual(1, ReinforcementRules.GetMaxWaveSize(MissionType.Ambush, 5));
            Assert.Greater(ReinforcementRules.GetMaxWaveSize(MissionType.Ambush, 6), 1);
        }

        [Test]
        public void Squad_StartsFarFromTheGate_WithEnemiesInBetween()
        {
            foreach (string environment in new[] { "Forest", "Desert", "Snow" })
            {
                var data = AssetDatabase.LoadAssetAtPath<MapEnvironmentData>($"Assets/Data/Maps/Environment_{environment}.asset");
                Assert.IsNotNull(data, environment);
                for (int seed = 1; seed <= 20; seed++)
                {
                    string context = $"{environment}, graine {seed}";
                    MapGenerationSettings settings = MissionMapRules.CreateSettings(data.CreateGenerationSettings(), MissionType.Ambush, seed, 2, 4);
                    MapLayout layout = MapGenerator.Generate(settings, seed);
                    Assert.AreEqual(2, layout.SoldierStarts.Count, context);
                    Assert.IsFalse(layout.HasObjective, context);
                    Assert.AreEqual(3, layout.EnemyStarts.Count, context);
                    var start = new Vector2Int(layout.SoldierStarts[0].X, layout.SoldierStarts[0].Z);
                    Assert.IsTrue(layout.StartCells.Contains(start), context);
                    Assert.IsFalse(layout.DeploymentCells.Contains(start), context);
                    float toGate = layout.DeploymentCells.Min(cell => Vector2Int.Distance(cell, start));
                    Assert.GreaterOrEqual(toGate, 10f, context);
                    foreach (EnemyStart enemy in layout.EnemyStarts)
                    {
                        float distance = Vector2Int.Distance(start, new Vector2Int(enemy.X, enemy.Z));
                        Assert.GreaterOrEqual(distance, 11f, context + ", trop près pour rester dissimulé : ennemi " + enemy.Letter);
                        Assert.LessOrEqual(distance, 45f, context + ", ennemi " + enemy.Letter);
                    }
                    Assert.AreEqual(EnemyGroupBehavior.Patrol, layout.GetGroupBehavior(AmbushRules.BlockersGroup), context);
                    Assert.AreEqual(EnemyGroupBehavior.Post, layout.GetGroupBehavior(AmbushRules.GateGuardsGroup), context);

                    MapLayout again = MapGenerator.Generate(MissionMapRules.CreateSettings(data.CreateGenerationSettings(), MissionType.Ambush, seed, 2, 4), seed);
                    Assert.AreEqual(layout.ToText(), again.ToText(), context + " : toujours la même carte");
                }
            }
        }
    }
}
