using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Ennemis capturés (étape 80) : cellules, interrogatoires l'un après l'autre, récompenses, remise au commandement, sauvegarde.</summary>
    public sealed class InterrogationTests
    {
        private const int Day = 24;

        private RoomData post;
        private TechnologyRules technology;
        private StoryRules story;
        private InterrogationRules rules;

        [SetUp]
        public void SetUp()
        {
            post = ScriptableObject.CreateInstance<RoomData>();
            technology = new TechnologyRules(null, _ => post);
            rules = new InterrogationRules();
            story = new StoryRules(null, 8, 12, 20, 1, interrogation: rules);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(post);
        }

        private static CampaignState NewState(int posts)
        {
            CampaignState state = CampaignRules.CreateNew(500000, 2027, 1, 1, new List<(string, string)> { ("Alpha", "Class_Soldat"), ("Bravo", "Class_Jaffa") });
            state.storyInitialized = true;
            state.confidence = 50;
            state.facility = new BaseFacility();
            for (int i = 0; i < posts; i++)
            {
                state.facility.rooms.Add(new BaseRoomRecord(RoomType.SecurityPost, 0, i, 0));
            }
            return state;
        }

        private static MissionReport Report(params (string key, string name)[] prisoners)
        {
            var report = new MissionReport { victory = true, missionType = MissionType.Elimination, destination = "G2R-604", turns = 6 };
            foreach ((string key, string name) in prisoners)
            {
                report.capturedEnemies.Add(new EnemyPrisoner { typeKey = key, typeName = name });
            }
            return report;
        }

        [Test]
        public void WithoutCell_ThePrisonerGoesToTheCommand()
        {
            CampaignState state = NewState(0);
            MissionReport report = Report(("jaffa", "Guerrier jaffa"));
            CampaignInterrogation.ApplyMission(state, report, story, technology);
            Assert.IsEmpty(state.enemyPrisoners);
            Assert.AreEqual(500000 + rules.TransferBudget, state.budget);
            Assert.AreEqual(51, state.confidence);
            StringAssert.Contains("faute de poste de sécurité", report.prisonerNews);
            StringAssert.Contains("Guerrier jaffa", report.prisonerNews);
        }

        [Test]
        public void Cells_AreLimited_AndInterrogationsFollowEachOther()
        {
            CampaignState state = NewState(1);
            MissionReport report = Report(("officier", "Officier jaffa"), ("jaffa", "Guerrier jaffa"), ("unas", "Unas"));
            CampaignInterrogation.ApplyMission(state, report, story, technology);
            Assert.AreEqual(2, state.enemyPrisoners.Count);
            StringAssert.Contains("Officier jaffa, Guerrier jaffa (cellules", report.prisonerNews);
            StringAssert.Contains("cellules pleines : Unas", report.prisonerNews);
            Assert.AreEqual("Interrogatoire : Officier jaffa — 5 j (1 prisonnier en attente)", CampaignInterrogation.FormatProgressLine(state, story, technology));
            StringAssert.StartsWith("Cellules occupées : 2 / 2", CampaignInterrogation.FormatRoomStatus(state, story, technology));

            state.invasionPoints = 3 * story.HoursPerSegment;
            CampaignInterrogation.Progress(state, 5 * Day - 1, story, technology, new Random(1));
            Assert.IsEmpty(state.storyNews);
            Assert.AreEqual(1, state.enemyPrisoners[0].hoursLeft);
            CampaignInterrogation.Progress(state, 1 + Day, story, technology, new Random(1));
            Assert.AreEqual(1, state.enemyPrisoners.Count);
            Assert.AreEqual(2 * Day, state.enemyPrisoners[0].hoursLeft, "le suivant est interrogé dans la foulée");
            StoryNews news = state.storyNews[0];
            Assert.AreEqual("FIN DE L'INTERROGATOIRE", StoryText.FormatNewsTitle(news, story));
            StringAssert.StartsWith("<b>Officier jaffa</b>\n\n", StoryText.FormatNewsBody(news, state, story));
        }

        [Test]
        public void WithoutActivePost_TheInterrogationWaits()
        {
            CampaignState state = NewState(1);
            CampaignInterrogation.ApplyMission(state, Report(("jaffa", "Guerrier jaffa")), story, technology);
            state.facility.rooms.Clear();
            CampaignInterrogation.Progress(state, 30 * Day, story, technology);
            Assert.AreEqual(3 * Day, state.enemyPrisoners[0].hoursLeft);
            StringAssert.Contains("aucun poste de sécurité actif", CampaignInterrogation.FormatProgressLine(state, story, technology));
        }

        [Test]
        public void EveryOutcome_BringsSomething_AndIsDrawnByWeight()
        {
            foreach (string key in new[] { "jaffa", "zat", "officier", "elite", "unas", "goauld" })
            {
                InterrogationProfile profile = rules.Find(key);
                Assert.AreEqual(key, profile.typeKey);
                int total = 0;
                foreach (InterrogationOutcome outcome in profile.outcomes)
                {
                    total += outcome.weight;
                    Assert.AreNotEqual("rien ne change", CampaignDecisions.FormatEffects(outcome.effects), key + " : " + outcome.text);
                    Assert.IsNotEmpty(outcome.text);
                }
                Assert.AreEqual(100, total, key);
            }
            Assert.AreEqual("jaffa", rules.Find("inconnu").typeKey);

            var random = new Random(5);
            var counts = new int[3];
            InterrogationProfile jaffa = rules.Find("jaffa");
            for (int i = 0; i < 1000; i++)
            {
                counts[System.Array.IndexOf(jaffa.outcomes, CampaignInterrogation.Draw(jaffa, random))]++;
            }
            Assert.That(counts[0], Is.InRange(400, 500));
            Assert.That(counts[2], Is.InRange(200, 300));
            Assert.IsNull(CampaignInterrogation.Draw(new InterrogationProfile(), random));
        }

        [Test]
        public void TheOfficer_CanDelayTheInvasion()
        {
            CampaignState state = NewState(1);
            rules.Profiles = new[] { new InterrogationProfile { typeKey = "officier", days = 1, outcomes = new[]
            {
                new InterrogationOutcome { weight = 1, text = "Il parle.", effects = new DecisionEffects { invasion = -1, naquadah = 2 } }
            } } };
            state.invasionPoints = 3 * story.HoursPerSegment;
            int naquadah = state.naquadah;
            CampaignRules.ApplyMissionResult(state, Report(("officier", "Officier jaffa")), 0, story: story, technology: technology);
            Assert.AreEqual(1, state.enemyPrisoners.Count);

            // Sauvegarde : le prisonnier et son temps restant sont gardés ; une ancienne partie n'a pas de prisonnier.
            state = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.AreEqual("officier", state.enemyPrisoners[0].typeKey);
            Assert.AreEqual(Day, state.enemyPrisoners[0].hoursLeft);
            Assert.IsEmpty(JsonUtility.FromJson<CampaignState>("{}").enemyPrisoners);

            state.storyNews.Clear();
            int before = state.invasionPoints;
            CampaignRules.AdvanceHours(state, Day, null, null, story: story, technology: technology);
            Assert.IsEmpty(state.enemyPrisoners);
            Assert.AreEqual(before - story.HoursPerSegment, state.invasionPoints, Day);
            Assert.AreEqual(naquadah + 2, state.naquadah);
            StringAssert.Contains("Naquadah +2, préparatifs de l'invasion −1 cran", state.storyNews[0].detail);
        }

        [Test]
        public void TheReport_ShowsThePrisoners()
        {
            CampaignState state = NewState(1);
            MissionReport report = Report(("goauld", "Goa'uld"));
            report.sentSoldierIds.Add(1);
            CampaignRules.ApplyMissionResult(state, report, 0, story: story, technology: technology);
            StringAssert.Contains("Prisonnier : Goa'uld (cellules du poste de sécurité)", MissionReportText.FormatBody(state, report, null));
        }
    }
}
