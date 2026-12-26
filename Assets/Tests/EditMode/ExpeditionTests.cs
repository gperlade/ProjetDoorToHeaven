using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Expéditions (étape 59) : ouverture, propositions, départ, risque, retour avec récompense, expérience et embuscade.</summary>
    public sealed class ExpeditionTests
    {
        private const int Day = 24;

        private static ExpeditionRules CreateRules() => new ExpeditionRules
        {
            Progression = ProgressionRules.CreateDefault(), Medical = MedicalRules.Default, Discovery = new DiscoveryRules(240, _ => null),
            Recruitment = new RecruitmentRules(25000, 3 * Day, 4, new[] { "Class_Soldat" }), VolunteerRank = _ => 1
        };

        private static StoryRules Story(ExpeditionRules rules) => new StoryRules(null, 8, 12, 20, 1, string.Empty, null, null, null, null, rules);

        private static CampaignState NewState(int day = 10)
        {
            CampaignState state = CampaignRules.CreateNew(500000, 2027, 1, 1, new List<(string, string)>
            {
                ("Alpha", "Class_Soldat"), ("Bravo", "Class_Scientifique"), ("Charlie", "Class_Jaffa"), ("Delta", "Class_Soldat")
            });
            state.storyInitialized = true;
            state.day = day;
            state.confidence = 50;
            return state;
        }

        private static CampaignState OpenState(ExpeditionRules rules)
        {
            CampaignState state = NewState();
            CampaignExpedition.Progress(state, 1, Story(rules), new Random(1));
            state.storyNews.Clear();
            return state;
        }

        /// <summary>Envoie Alpha et Bravo vers ce but, avec un risque choisi, puis fait passer le temps jusqu'au retour.</summary>
        private static string RunExpedition(CampaignState state, ExpeditionRules rules, ExpeditionType type, int risk = 0)
        {
            var offer = new ExpeditionOffer { type = type, world = "G4K-731" };
            state.expedition.offers.Insert(0, offer);
            Assert.AreEqual(ExpeditionCheck.Ok, CampaignExpedition.TryLaunch(state, offer, new[] { 1, 2 }, rules));
            state.expedition.risk = risk;
            CampaignExpedition.Progress(state, state.expedition.hoursLeft, Story(rules), new Random(4));
            StoryNews news = state.storyNews.Single();
            Assert.AreEqual(StoryNewsType.ExpeditionBack, news.type);
            state.storyNews.Clear();
            return news.detail;
        }

        [Test]
        public void Opens_AfterAFewDays_WithDifferentGoals_RenewedEachMonth()
        {
            ExpeditionRules rules = CreateRules();
            CampaignState state = NewState(5);
            CampaignExpedition.Progress(state, 1, Story(rules), new Random(1));
            Assert.IsFalse(CampaignExpedition.IsOpen(state));

            state.day = 6;
            CampaignExpedition.Progress(state, 1, Story(rules), new Random(1));
            Assert.IsTrue(CampaignExpedition.IsOpen(state));
            Assert.AreEqual(StoryNewsType.Expeditions, state.storyNews.Single().type);
            Assert.AreEqual("DES MONDES À EXPLORER", StoryText.FormatNewsTitle(state.storyNews[0], Story(rules)));
            StringAssert.Contains("2 soldats", StoryText.FormatNewsBody(state.storyNews[0], state, Story(rules)));
            List<ExpeditionOffer> offers = state.expedition.offers.ToList();
            Assert.AreEqual(3, offers.Count);
            Assert.AreEqual(3, offers.Select(offer => offer.type).Distinct().Count());
            Assert.IsTrue(offers.All(offer => offer.world.Length > 0));
            Assert.IsFalse(offers.Any(offer => offer.type == ExpeditionType.Espionage), "l'invasion n'a pas encore commencé");

            CampaignExpedition.Progress(state, Day, Story(rules), new Random(2));
            CollectionAssert.AreEqual(offers, state.expedition.offers);
            state.day = 31; // 1er février
            CampaignExpedition.Progress(state, 1, Story(rules), new Random(2));
            CollectionAssert.IsEmpty(offers.Intersect(state.expedition.offers));
            Assert.AreEqual(3, state.expedition.offers.Count);
        }

        [Test]
        public void NoExpedition_WhenDisabledOrCampaignOver()
        {
            CampaignState state = NewState();
            CampaignExpedition.Progress(state, 1, Story(null), new Random(1));
            Assert.IsFalse(CampaignExpedition.IsOpen(state));
            state.campaignWon = true;
            CampaignExpedition.Progress(state, 1, Story(CreateRules()), new Random(1));
            Assert.IsFalse(CampaignExpedition.IsOpen(state));
        }

        [Test]
        public void Launch_ChecksTheTeam_AndMakesItUnavailable()
        {
            ExpeditionRules rules = CreateRules();
            CampaignState state = OpenState(rules);
            ExpeditionOffer offer = state.expedition.offers[0];
            Assert.AreEqual(ExpeditionCheck.IncompleteTeam, CampaignExpedition.Check(state, offer, new[] { 1 }, rules));
            Assert.AreEqual(ExpeditionCheck.IncompleteTeam, CampaignExpedition.Check(state, offer, new[] { 1, 1 }, rules));
            state.soldiers[1].status = SoldierStatus.Wounded;
            Assert.AreEqual(ExpeditionCheck.SoldierUnavailable, CampaignExpedition.Check(state, offer, new[] { 1, 2 }, rules));
            Assert.AreEqual(ExpeditionCheck.GateDisabled, CampaignExpedition.Check(state, offer, new[] { 1, 3 }, rules, false));
            Assert.AreEqual(ExpeditionCheck.Closed, CampaignExpedition.Check(state, new ExpeditionOffer(), new[] { 1, 3 }, rules));

            Assert.AreEqual(ExpeditionCheck.Ok, CampaignExpedition.TryLaunch(state, offer, new[] { 1, 3 }, rules));
            Assert.IsTrue(CampaignExpedition.IsActive(state));
            Assert.AreEqual(rules.Find(offer.type).days * Day, state.expedition.hoursLeft);
            Assert.AreEqual(2, state.expedition.offers.Count);
            Assert.IsFalse(state.soldiers[0].IsAvailable);
            Assert.IsTrue(state.soldiers[0].IsAlive);
            Assert.IsFalse(CampaignRecruitment.Dismiss(state, 1), "absent : impossible de le renvoyer");
            StringAssert.EndsWith("en expédition", CampaignRecruitment.FormatSoldier(state.soldiers[0], _ => "Soldat"));
            Assert.AreEqual(ExpeditionCheck.AlreadyAway, CampaignExpedition.Check(state, state.expedition.offers[0], new[] { 4, 3 }, rules));
            StringAssert.Contains("Expédition sur " + offer.world, CampaignExpedition.FormatProgressLine(state));

            // Sauvegarde et rechargement : l'équipe est toujours en route.
            var loaded = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.IsTrue(CampaignExpedition.IsActive(loaded));
            CollectionAssert.AreEqual(new[] { 1, 3 }, loaded.expedition.team);
            Assert.AreEqual(SoldierStatus.Away, loaded.soldiers[0].status);
        }

        [Test]
        public void Risk_IsHalvedByTheRightClass_AndReducedByRanks()
        {
            ExpeditionRules rules = CreateRules();
            CampaignState state = NewState();
            ExpeditionTemplate espionage = rules.Find(ExpeditionType.Espionage);
            Assert.AreEqual(35, CampaignExpedition.GetRisk(state, espionage, new[] { 1, 2 }, rules));
            Assert.AreEqual(18, CampaignExpedition.GetRisk(state, espionage, new[] { 1, 3 }, rules));
            state.soldiers[0].rank = 3;
            Assert.AreEqual(12, CampaignExpedition.GetRisk(state, espionage, new[] { 1, 3 }, rules));
            state.soldiers[2].rank = 20;
            Assert.AreEqual(0, CampaignExpedition.GetRisk(state, espionage, new[] { 1, 3 }, rules));
        }

        [Test]
        public void Return_GivesTheRewardOfEachGoal()
        {
            ExpeditionRules rules = CreateRules();
            CampaignState state = OpenState(rules);
            state.invasionPoints = 3 * 8 * Day;
            long budget = state.budget;
            int addresses = state.discoveredAddresses.Count;

            StringAssert.Contains("Alpha et Bravo sont rentrés de G4K-731.", RunExpedition(state, rules, ExpeditionType.Naquadah));
            Assert.AreEqual(8, state.naquadah);
            Assert.IsTrue(state.soldiers[0].IsAvailable && state.soldiers[1].IsAvailable);
            Assert.IsFalse(CampaignExpedition.IsActive(state));
            Assert.AreEqual(3, state.expedition.offers.Count, "les propositions sont complétées au retour");

            RunExpedition(state, rules, ExpeditionType.Trinium);
            Assert.AreEqual(12, state.trinium);
            RunExpedition(state, rules, ExpeditionType.Convoy);
            Assert.AreEqual(budget + 50000, state.budget);
            RunExpedition(state, rules, ExpeditionType.Treaty);
            Assert.AreEqual(54, state.confidence);
            RunExpedition(state, rules, ExpeditionType.Espionage);
            Assert.AreEqual(2 * 8 * Day, state.invasionPoints);
            RunExpedition(state, rules, ExpeditionType.Ruins);
            Assert.AreEqual(addresses + 1, state.discoveredAddresses.Count);
            StringAssert.Contains("rejoint la base", RunExpedition(state, rules, ExpeditionType.Volunteer));
            Assert.AreEqual(1, state.incomingRecruits.Single().rank);
        }

        [Test]
        public void Return_GivesExperience_AndTheAmbushWoundsOneSoldier()
        {
            ExpeditionRules rules = CreateRules();
            rules.PlayableAmbush = false; // sans combat à jouer (étape 122 : AmbushTests)
            CampaignState state = OpenState(rules);
            string report = RunExpedition(state, rules, ExpeditionType.Naquadah);
            Assert.AreEqual(15, state.soldiers[0].xp);
            Assert.AreEqual(15, state.soldiers[1].xp);
            Assert.AreEqual(0, state.soldiers[2].xp);
            StringAssert.DoesNotContain("Embuscade", report);
            StringAssert.DoesNotContain("Promotion", report);

            report = RunExpedition(state, rules, ExpeditionType.Training, 100);
            Assert.AreEqual(15 + 55, state.soldiers[0].xp);
            StringAssert.Contains("Promotion", report);
            StringAssert.Contains("Embuscade", report);
            Assert.AreEqual(1, state.soldiers.Count(soldier => soldier.status == SoldierStatus.Wounded));
            Assert.AreEqual(4, state.LivingSoldierCount, "personne ne meurt en expédition");
        }

        [Test]
        public void BaseAttack_WaitsForTheTeam_AndNobodyLeavesDuringTheAlert()
        {
            ExpeditionRules rules = CreateRules();
            CampaignState state = OpenState(rules);
            var story = new StoryRules(null, 8, 12, 20, 1, string.Empty, null, null, new BaseAttackRules { MinSoldiers = 1 }, null, rules);
            Assert.AreEqual(ExpeditionCheck.Ok, CampaignExpedition.TryLaunch(state, state.expedition.offers[0], new[] { 1, 2 }, rules));
            state.baseAttack = new BaseAttackState { hoursLeft = 1 };
            CampaignBaseAttack.Progress(state, 5, story, new Random(1));
            Assert.IsTrue(CampaignBaseAttack.IsExpected(state));
            Assert.IsFalse(CampaignBaseAttack.IsUnderAttack(state), "l'équipe est encore dehors");

            CampaignExpedition.Progress(state, 30 * Day, story, new Random(1));
            Assert.AreEqual(ExpeditionCheck.BaseUnderAttack, CampaignExpedition.Check(state, state.expedition.offers[0], new[] { 3, 4 }, rules));
            CampaignBaseAttack.Progress(state, 1, story, new Random(1));
            Assert.IsTrue(CampaignBaseAttack.IsUnderAttack(state));
        }

        [Test]
        public void Team_StillComesBack_WhenExpeditionsAreDisabledLater()
        {
            ExpeditionRules rules = CreateRules();
            CampaignState state = OpenState(rules);
            Assert.AreEqual(ExpeditionCheck.Ok, CampaignExpedition.TryLaunch(state, state.expedition.offers[0], new[] { 1, 2 }, rules));
            CampaignExpedition.Progress(state, 30 * Day, Story(null), new Random(1));
            Assert.IsTrue(state.soldiers[0].IsAvailable);
        }

        [Test]
        public void Details_ShowDurationRewardAndRisk_AndTheGameUsesTheExpeditions()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            ExpeditionRules rules = settings.StoryRules.Expedition;
            Assert.IsNotNull(rules);
            CampaignState state = NewState();
            foreach (ExpeditionType type in System.Enum.GetValues(typeof(ExpeditionType)))
            {
                ExpeditionTemplate template = rules.Find(type);
                Assert.IsNotNull(template, type.ToString());
                Assert.AreNotEqual(template.classId, settings.GetClassName(template.classId), "la classe adaptée existe : " + template.classId);
                string details = CampaignExpedition.FormatDetails(state, new ExpeditionOffer { type = type, world = "G4K-731" }, new int[0], rules, settings.GetClassName);
                StringAssert.Contains($"{template.risk} %", details);
                StringAssert.Contains(settings.GetClassName(template.classId), details);
                StringAssert.Contains(CampaignExpedition.FormatReward(template), details);
            }
        }
    }
}
