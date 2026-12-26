using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Skills;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Percées et inspirations du laboratoire (étape 107) : tirage, délai, travail offert, textes, liste À FAIRE et données.</summary>
    public sealed class InsightTests
    {
        private const int Day = BaseConstruction.HoursPerDay;

        private readonly List<Object> created = new List<Object>();
        private RoomData laboratory;
        private ResearchData first;
        private ResearchData second;
        private ResearchData next;
        private ResearchData idea;

        [SetUp]
        public void SetUp()
        {
            laboratory = Create<RoomData>("Room_Laboratory");
            laboratory.Configure(RoomType.Laboratory, "Laboratoire", "Rôle.", 0, string.Empty, 0, Color.gray, null);
            first = NewProject("First", 1);
            second = NewProject("Second", 1);
            next = NewProject("Next", 8);
            idea = NewProject("Idea", 3);
            idea.SetBreakthrough(true);
            idea.ConfigureConditions(0, null, second);
            idea.ConfigureEffects(null, new SkillModifier(PerkType.Aim, 3));
        }

        [TearDown]
        public void Cleanup()
        {
            created.ForEach(Object.DestroyImmediate);
            created.Clear();
        }

        private T Create<T>(string name) where T : ScriptableObject
        {
            T asset = ScriptableObject.CreateInstance<T>();
            asset.name = name;
            created.Add(asset);
            return asset;
        }

        private ResearchData NewProject(string id, int days)
        {
            var project = Create<ResearchData>(id);
            project.Configure(ResearchBranch.Laboratory, "Projet " + id, "Texte.", 100, 0, 0, days);
            return project;
        }

        private TechnologyRules Rules(int breakthrough, int inspiration)
        {
            return new TechnologyRules(new[] { first, second, next, idea }, type => laboratory)
            {
                Insights = new InsightRules { BreakthroughChance = breakthrough, InspirationChance = inspiration, Days = 10 }
            };
        }

        private static CampaignState NewState()
        {
            CampaignState state = CampaignRules.CreateNew(100000, 2027, 1, 1, new List<(string, string)> { ("Alpha", "Soldier") });
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Laboratory, 1, 0, 1));
            state.storyNews.Clear();
            return state;
        }

        /// <summary>Lance ce projet et le termine.</summary>
        private static void Complete(CampaignState state, ResearchData project, TechnologyRules rules)
        {
            Assert.AreEqual(ResearchCheck.Ok, CampaignResearch.TryStart(state, project, rules));
            CampaignRules.AdvanceHours(state, project.Days * Day, null, technology: rules);
            Assert.IsTrue(CampaignResearch.IsCompleted(state, project));
        }

        [Test]
        public void Breakthrough_IsHidden_ThenOffered_ThenLostOrKept()
        {
            TechnologyRules rules = Rules(100, 0);
            CampaignState state = NewState();
            Complete(state, first, rules);
            Assert.IsEmpty(state.storyNews, "jamais à la première recherche");
            Assert.AreEqual(ResearchCheck.Hidden, CampaignResearch.Check(state, idea, rules));

            Complete(state, second, rules);
            Assert.AreEqual(StoryNewsType.Breakthrough, state.storyNews.Single().type);
            Assert.AreSame(idea, CampaignInsights.GetBreakthrough(state, rules));
            Assert.AreEqual(ResearchCheck.Ok, CampaignResearch.Check(state, idea, rules));
            Assert.AreEqual("PERCÉE SCIENTIFIQUE", StoryText.FormatNewsTitle(state.storyNews[0], null));
            string body = StoryText.FormatNewsBody(state.storyNews[0], state, null);
            StringAssert.Contains("Projet Idea", body);
            StringAssert.Contains("10 jours", body);
            StringAssert.Contains("PERCÉE, encore 10 j", ResearchText.FormatStatus(state, idea, rules));
            StringAssert.DoesNotContain("Projet Idea", ResearchText.FormatEffects(second, rules), "une surprise");

            // Trop tard : elle disparaît, et ne se lance plus.
            CampaignState late = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            CampaignRules.AdvanceHours(late, 10 * Day, null, technology: rules);
            Assert.IsNull(CampaignInsights.GetBreakthrough(late, rules));
            Assert.AreEqual(ResearchCheck.Hidden, CampaignResearch.TryStart(late, idea, rules));

            // Lancée à temps : elle reste, même mise de côté plus longtemps que le délai.
            Assert.AreEqual(ResearchCheck.Ok, CampaignResearch.TryStart(state, idea, rules));
            Assert.IsNull(CampaignInsights.GetBreakthrough(state, rules));
            CampaignResearch.TryStart(state, next, rules);
            CampaignRules.AdvanceHours(state, 20 * Day, null, technology: rules);
            Assert.AreEqual(ResearchCheck.Ok, CampaignResearch.Check(state, idea, rules));
            Complete(state, idea, rules);
            var modifiers = new List<SkillModifier>();
            CampaignResearch.CollectSquadModifiers(state, rules, modifiers);
            Assert.AreEqual(3, modifiers.Single().value);
        }

        [Test]
        public void Inspiration_HalvesTheWork_IfStartedInTime()
        {
            TechnologyRules rules = Rules(0, 100);
            CampaignState state = NewState();
            Complete(state, first, rules);
            Complete(state, second, rules);
            Assert.AreEqual(StoryNewsType.Inspiration, state.storyNews.Single().type);
            Assert.IsTrue(CampaignInsights.IsInspired(state, next), "le seul projet qui reste");
            StringAssert.Contains("INSPIRATION", ResearchText.FormatDetails(state, next, rules));
            StringAssert.Contains("deux fois moins de temps", StoryText.FormatNewsBody(state.storyNews[0], state, null));
            Assert.AreEqual(4 * Day, CampaignResearch.GetRemainingHours(state, next, rules), "durée annoncée avant le lancement");

            CampaignState late = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            CampaignRules.AdvanceHours(late, 10 * Day, null, technology: rules);
            Assert.AreEqual(8 * Day, CampaignResearch.GetRemainingHours(late, next, rules));

            CampaignResearch.TryStart(state, next, rules);
            Assert.IsFalse(CampaignInsights.IsInspired(state, next));
            Assert.AreEqual(4 * Day, CampaignResearch.GetRemainingHours(state, next, rules));
            CampaignRules.AdvanceHours(state, 4 * Day, null, technology: rules);
            Assert.IsTrue(CampaignResearch.IsCompleted(state, next));
        }

        [Test]
        public void SameSave_GivesTheSameIdea_AndZeroMeansNever()
        {
            for (int day = 0; day < 20; day++)
            {
                var ideas = new HashSet<string>();
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    TechnologyRules rules = Rules(35, 40);
                    CampaignState state = NewState();
                    state.day = day;
                    Complete(state, first, rules);
                    Complete(state, second, rules);
                    ideas.Add(state.insights.breakthroughId + "|" + state.insights.inspiredId);
                }
                Assert.AreEqual(1, ideas.Count, "jour " + day);
            }
            TechnologyRules none = Rules(0, 0);
            CampaignState quiet = NewState();
            Complete(quiet, first, none);
            Complete(quiet, second, none);
            Assert.IsEmpty(quiet.storyNews);
            Assert.IsEmpty(quiet.insights.breakthroughId + quiet.insights.inspiredId);
        }

        [Test]
        public void Project_HasBreakthroughs_WithSmallEffects()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            TechnologyRules rules = settings.TechnologyRules;
            Assert.IsNotNull(rules.Insights);
            List<ResearchData> ideas = rules.Projects.Where(project => project.IsBreakthrough).ToList();
            Assert.AreEqual(8, ideas.Count);
            CampaignState state = NewState();
            foreach (ResearchData project in ideas)
            {
                Assert.AreEqual(ResearchBranch.Laboratory, project.Branch, project.Id);
                Assert.AreEqual(ResearchCheck.Hidden, CampaignResearch.Check(state, project, rules), project.Id);
                Assert.AreEqual(1, project.Prerequisites.Count, project.Id);
                Assert.IsFalse(project.Prerequisites[0].IsBreakthrough, project.Id);
                Assert.LessOrEqual(project.Days, 4, project.Id);
                Assert.IsNotEmpty(ResearchText.FormatEffects(project, rules), project.Id);
            }

            // Rappel dans la liste À FAIRE, en rouge les trois derniers jours.
            state.insights.breakthroughId = ideas[0].Id;
            state.insights.breakthroughHours = 6 * Day;
            var agenda = new List<AgendaItem>();
            CampaignAgenda.Collect(state, settings, agenda);
            AgendaItem reminder = agenda.Single(item => item.Text.StartsWith("Percée"));
            Assert.AreEqual(AgendaTarget.Laboratory, reminder.Target);
            Assert.IsFalse(reminder.IsUrgent);
            state.insights.breakthroughHours = 2 * Day;
            CampaignAgenda.Collect(state, settings, agenda);
            Assert.IsTrue(agenda.Single(item => item.Text.StartsWith("Percée")).IsUrgent);
        }
    }
}
