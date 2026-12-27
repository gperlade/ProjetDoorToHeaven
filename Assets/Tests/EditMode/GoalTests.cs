using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using NUnit.Framework;
using UnityEditor;

namespace DoorToHeaven.Tests
{
    /// <summary>Objectif du mois (étape 157) : quand il est donné, comment il avance, sa prime, et rien de perdu s'il est manqué.</summary>
    public sealed class GoalTests
    {
        private CampaignSettings settings;
        private StoryRules story;
        private CampaignState state;

        [SetUp]
        public void SetUp()
        {
            settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            story = settings.StoryRules;
            state = CampaignRules.CreateNew(settings);
            CampaignFunding.EnsureFunding(state, settings.FundingRules);
            CampaignGoals.Progress(state, story); // premier mois : rien n'est demandé
        }

        private FundingReport NextMonth(int seed = 1)
        {
            DateTime next = CampaignFunding.GetNextFundingDate(state);
            state.day += (int)Math.Ceiling((next - state.CurrentDate).TotalDays);
            CampaignFunding.ProcessMonths(state, settings.FundingRules);
            CampaignGoals.Progress(state, story, new Random(seed));
            return state.pendingReports[state.pendingReports.Count - 1];
        }

        private void Ask(GoalType type, GoalReward reward = GoalReward.Money)
        {
            CampaignGoals.Set(state, story.Goals.Find(type), reward);
        }

        private MissionReport Return(bool victory, Action<MissionReport> configure = null)
        {
            var report = new MissionReport { victory = victory, destination = "P3X-157" };
            configure?.Invoke(report);
            CampaignGoals.ApplyMission(state, report, story);
            return report;
        }

        [Test]
        public void TheFirstGoal_ComesWithTheFirstReport_AndIsWrittenInIt()
        {
            Assert.IsFalse(CampaignGoals.IsRunning(state));
            Assert.IsEmpty(CampaignGoals.FormatProgressLine(state, story));
            FundingReport report = NextMonth();
            Assert.IsTrue(CampaignGoals.IsRunning(state));
            Assert.IsNotEmpty(report.newGoal);
            Assert.IsEmpty(report.missedGoal);
            string text = CampaignFunding.FormatReport(report, null, 2);
            StringAssert.Contains(report.newGoal, text);
            StringAssert.Contains("confiance +3", text);
            StringAssert.Contains($"(0/{state.goal.target})", CampaignGoals.FormatProgressLine(state, story));
        }

        [Test]
        public void ThreeVictories_PayTheReward_OnlyOnce()
        {
            NextMonth();
            Ask(GoalType.Victories);
            long budget = state.budget;
            int confidence = state.confidence;
            StringAssert.Contains("(1/3)", Return(true).goalNews);
            Assert.IsEmpty(Return(false).goalNews, "une défaite n'avance rien");
            StringAssert.Contains("(2/3)", Return(true).goalNews);
            Assert.AreEqual(budget, state.budget);

            string news = Return(true).goalNews;
            StringAssert.Contains("atteint", news);
            StringAssert.Contains(CampaignRules.FormatBudget(story.Goals.money), news);
            Assert.AreEqual(budget + story.Goals.money, state.budget);
            Assert.AreEqual(confidence + story.Goals.confidence, state.confidence);

            Assert.IsEmpty(Return(true).goalNews, "la prime n'est versée qu'une fois");
            Assert.AreEqual(budget + story.Goals.money, state.budget);
            StringAssert.Contains("atteint", CampaignGoals.FormatProgressLine(state, story));
            Assert.AreEqual(1, state.goal.reachedCount);
            Assert.IsEmpty(NextMonth().missedGoal, "il n'était pas manqué");
        }

        [Test]
        public void AMissedGoal_CostsNothing_AndAnotherOneFollows()
        {
            NextMonth();
            for (int month = 0; month < 12; month++)
            {
                state.budget = 1000000;
                state.negativeReports = 0;
                state.pendingReports.Clear();
                GoalType previous = state.goal.type;
                int confidence = state.confidence;
                FundingReport report = NextMonth(month);
                Assert.IsNotEmpty(report.missedGoal);
                Assert.IsNotEmpty(report.newGoal);
                Assert.AreEqual(confidence, state.confidence);
                Assert.AreEqual(1000000 + report.Balance, state.budget);
                Assert.AreNotEqual(previous, state.goal.type, "jamais deux fois de suite le même");
                Assert.IsEmpty(state.storyNews.FindAll(CampaignGoals.IsNews));
            }
            Assert.AreEqual(0, state.goal.reachedCount);
        }

        [Test]
        public void Research_IsRewardedBetweenMissions_AndOldProjectsDoNotCount()
        {
            state.research = new List<ResearchProgress> { new ResearchProgress { id = "ancien", completed = true }, new ResearchProgress { id = "un" }, new ResearchProgress { id = "deux" } };
            NextMonth();
            Ask(GoalType.Research, GoalReward.Materials);
            int naquadah = state.naquadah;
            CampaignGoals.Progress(state, story);
            Assert.AreEqual(0, CampaignGoals.GetProgress(state));
            state.research[1].completed = true;
            CampaignGoals.Progress(state, story);
            Assert.AreEqual(1, CampaignGoals.GetProgress(state));
            state.research[2].completed = true;
            CampaignGoals.Progress(state, story);
            CampaignGoals.Progress(state, story);
            List<StoryNews> news = state.storyNews.FindAll(CampaignGoals.IsNews);
            Assert.AreEqual(1, news.Count);
            Assert.AreEqual(naquadah + story.Goals.naquadah, state.naquadah);
            string body = StoryText.FormatNewsBody(news[0], state, story);
            StringAssert.Contains("terminer 2 projets", body);
            StringAssert.Contains("naquadah", body);
            Assert.AreEqual("OBJECTIF DU MOIS ATTEINT", StoryText.FormatNewsTitle(news[0], story));
        }

        [Test]
        public void MissionGoals_CountWhatTheMissionBrought()
        {
            NextMonth();
            Ask(GoalType.CleanVictories);
            Return(true, report => report.deadSoldierIds.Add(1));
            Return(true, report => report.capturedSoldierIds.Add(1));
            Assert.AreEqual(0, CampaignGoals.GetProgress(state));
            Return(true);
            Assert.AreEqual(1, CampaignGoals.GetProgress(state));

            Ask(GoalType.Kills);
            Return(false, report => report.soldierResults.Add(new SoldierMissionResult { kills = 4 }));
            Assert.AreEqual(4, CampaignGoals.GetProgress(state), "même après une mission ratée");

            Ask(GoalType.Leaders);
            Return(true, report =>
            {
                DefeatedEnemy.Add(report.defeatedEnemies, "jaffa", 5);
                DefeatedEnemy.Add(report.defeatedEnemies, "officier", 1);
            });
            Assert.AreEqual(1, CampaignGoals.GetProgress(state));

            Ask(GoalType.Materials);
            Return(true, report =>
            {
                report.naquadah = 2;
                report.cacheTrinium = 3;
            });
            Assert.AreEqual(5, CampaignGoals.GetProgress(state));

            Ask(GoalType.Captures);
            StringAssert.Contains("atteint", Return(false, report => report.capturedEnemies.Add(new EnemyPrisoner())).goalNews);
        }

        [Test]
        public void OnlyNewWorlds_Count()
        {
            MissionAssignment.RecordVisit(state, "P1X-001");
            NextMonth();
            Ask(GoalType.Worlds);
            MissionAssignment.RecordVisit(state, "P1X-001");
            Assert.IsEmpty(Return(true, report => report.destination = "P1X-001").goalNews, "déjà visité");
            MissionAssignment.RecordVisit(state, "P1X-002");
            StringAssert.Contains("(1/2)", Return(false, report => report.destination = "P1X-002").goalNews);
            MissionAssignment.RecordVisit(state, "P1X-003");
            StringAssert.Contains("atteint", Return(true, report => report.destination = "P1X-003").goalNews);
        }

        [Test]
        public void ASpecialist_IsReplacedByMoney_WhenTheBaseIsFull()
        {
            NextMonth();
            int staff = CampaignStaff.Ensure(state).count;
            Ask(GoalType.Captures, GoalReward.Specialist);
            StringAssert.Contains("spécialiste", Return(true, report => report.capturedEnemies.Add(new EnemyPrisoner())).goalNews);
            Assert.AreEqual(staff + 1, state.staff.count);

            state.staff.count = story.Staff.MaxCount;
            long budget = state.budget;
            Ask(GoalType.Captures, GoalReward.Specialist);
            Return(true, report => report.capturedEnemies.Add(new EnemyPrisoner()));
            Assert.AreEqual(story.Staff.MaxCount, state.staff.count);
            Assert.AreEqual(budget + story.Goals.money, state.budget);
        }

        [Test]
        public void EveryGoal_HasItsText_AndNeedsItsRoom()
        {
            foreach (GoalType type in Enum.GetValues(typeof(GoalType)))
            {
                if (type != GoalType.None)
                {
                    StringAssert.Contains("{0}", story.Goals.Find(type).text, type.ToString());
                }
            }
            state.facility.rooms.RemoveAll(room => room.type == RoomType.Laboratory || room.type == RoomType.Supercomputer);
            for (int seed = 0; seed < 60; seed++)
            {
                CampaignGoals.Give(state, story, new Random(seed));
                Assert.AreNotEqual(GoalType.Research, state.goal.type);
                Assert.AreNotEqual(GoalType.Worlds, state.goal.type);
            }
        }
    }
}
