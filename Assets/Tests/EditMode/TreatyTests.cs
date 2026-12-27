using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Traités avec les mondes sauvés (étape 150) : signature, apport de chaque mois, attaque d'un allié.</summary>
    public sealed class TreatyTests
    {
        private const int Day = BaseConstruction.HoursPerDay;
        private static readonly DiscoveryRules Discovery = new DiscoveryRules(240, null);

        private static CampaignState CreateState()
        {
            return new CampaignState { startYear = 2027, startMonth = 1, startDay = 1, confidence = 60, storyInitialized = true };
        }

        private static StoryRules CreateStory(int alliedChance = 100)
        {
            return new StoryRules(null, 8, 12, 20, 1, string.Empty, new DistressRules { AlliedChance = alliedChance }) { Treaties = new TreatyRules() };
        }

        private static DiscoveredAddress World(string designation)
        {
            return new DiscoveredAddress { designation = designation, description = "Forêt tempérée. Un village isolé.", address = new[] { 2, 3, 4, 5, 6, 7 } };
        }

        private static MissionReport Freed(string destination, bool miners = false)
        {
            return new MissionReport { victory = true, destination = destination, inhabitants = new InhabitantReport { total = 3, helped = 3, freed = true, miners = miners } };
        }

        [Test]
        public void AFreedWorld_Signs_AndAMineSendsNaquadah()
        {
            CampaignState state = CreateState();
            StoryRules story = CreateStory();
            state.discoveredAddresses.Add(World("G1A-111"));
            state.discoveredAddresses.Add(World("G2B-222"));

            MissionReport report = Freed("G1A-111", true);
            CampaignTreaties.ApplyMission(state, report, story, Discovery);
            Assert.AreEqual(1, CampaignTreaties.Count(state));
            Assert.AreEqual(TreatyGift.Naquadah, state.treaties[0].gift);
            Assert.AreEqual("Traité signé avec G1A-111. Mineurs : +3 naquadah par mois.", report.treatyNews);

            // Le même monde encore une fois, un habitant tué, un repli, une adresse provisoire : rien.
            report = Freed("G1A-111", true);
            CampaignTreaties.ApplyMission(state, report, story, Discovery);
            Assert.IsEmpty(report.treatyNews);
            report = Freed("G2B-222");
            report.inhabitants.freed = false;
            CampaignTreaties.ApplyMission(state, report, story, Discovery);
            report = Freed("G2B-222");
            report.victory = false;
            CampaignTreaties.ApplyMission(state, report, story, Discovery);
            CampaignTreaties.ApplyMission(state, Freed("G9Z-999"), story, Discovery);
            CampaignTreaties.ApplyMission(state, Freed("G2B-222"), new StoryRules(null, 8, 12, 20, 1), Discovery);
            Assert.AreEqual(1, CampaignTreaties.Count(state));

            // Un village apporte ce qu'aucun autre allié n'apporte encore, et toujours la même chose.
            CampaignTreaties.ApplyMission(state, Freed("G2B-222"), story, Discovery);
            Assert.AreEqual(2, CampaignTreaties.Count(state));
            Assert.AreNotEqual(TreatyGift.Naquadah, state.treaties[1].gift);
            CampaignState copy = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.AreEqual(state.treaties[1].gift, copy.treaties[1].gift);
            CollectionAssert.AreEqual(new[] { 2, 3, 4, 5, 6, 7 }, copy.treaties[1].address);
        }

        [Test]
        public void FiveWorlds_BringFiveThings_AndSixIsTheMaximum()
        {
            CampaignState state = CreateState();
            var rules = new TreatyRules();
            var gifts = new HashSet<TreatyGift>();
            for (int i = 0; i < 5; i++)
            {
                Assert.AreEqual(TreatyChange.Signed, CampaignTreaties.Sign(state, World("G" + i + "C-300"), false, rules));
                gifts.Add(state.treaties[i].gift);
            }
            Assert.AreEqual(CampaignTreaties.GiftCount, gifts.Count);
            Assert.AreEqual(TreatyChange.Signed, CampaignTreaties.Sign(state, World("G7D-100"), false, rules));
            Assert.AreEqual(TreatyChange.None, CampaignTreaties.Sign(state, World("G8D-100"), false, rules));
            Assert.AreEqual(TreatyChange.Sealed, CampaignTreaties.Sign(state, World("G7D-100"), false, rules, true), "un allié défendu compte même au maximum");
            Assert.AreEqual(TreatyChange.None, CampaignTreaties.Sign(state, World("G7D-100"), false, rules, true), "une seule fois");
            Assert.AreEqual(TreatyChange.None, CampaignTreaties.Sign(state, null, false, rules));
        }

        [Test]
        public void EachMonth_TheAlliesSendMaterials_AndTheirKnowledgeHelpsTheBase()
        {
            CampaignState state = CreateState();
            var rules = new TreatyRules();
            foreach (TreatyGift gift in System.Enum.GetValues(typeof(TreatyGift)))
            {
                state.treaties.Add(new Treaty { designation = gift.ToString(), gift = gift, level = gift == TreatyGift.Trinium ? 2 : 1 });
            }
            var funding = new FundingRules(600000, 60, 5, -5, -2, 5000, 2, null) { Treaties = rules };
            CampaignFunding.EnsureFunding(state, funding);
            int naquadah = state.naquadah, trinium = state.trinium;
            state.day = 31;
            Assert.AreEqual(1, CampaignFunding.ProcessMonths(state, funding));
            Assert.AreEqual(naquadah + 3, state.naquadah);
            Assert.AreEqual(trinium + 10, state.trinium, "alliance scellée : le double");
            StringAssert.Contains("Mondes alliés (5) : +3 naquadah, 10 trinium", CampaignFunding.FormatReport(state.pendingReports[0], null, 2));
            Assert.IsEmpty(CampaignTreaties.FormatMonth(new FundingReport()));

            Assert.AreEqual(8, CampaignTreaties.GetSpeedPercent(state, RoomType.Infirmary, rules));
            Assert.AreEqual(5, CampaignTreaties.GetSpeedPercent(state, RoomType.Laboratory, rules));
            Assert.AreEqual(0, CampaignTreaties.GetSpeedPercent(state, RoomType.Workshop, rules));
            Assert.AreEqual(5, CampaignTreaties.GetTotal(state, TreatyGift.Watch, rules));
            Assert.AreEqual(0, CampaignTreaties.GetTotal(state, TreatyGift.Watch, null));
        }

        [Test]
        public void TheEnemy_AttacksAnAlly_WhoIsSealedOrLost()
        {
            CampaignState state = CreateState();
            StoryRules story = CreateStory();
            CampaignTreaties.Sign(state, World("G1A-111"), true, story.Treaties);
            CampaignDistress.StartCall(state, story.Distress, Discovery, new System.Random(3));
            Assert.IsTrue(state.distress.allied);
            Assert.AreEqual("G1A-111", state.distress.address.designation);
            Assert.AreEqual("Forêt tempérée. " + CampaignDistress.Detail, state.distress.address.description);
            StringAssert.Contains("notre allié", CampaignDistress.FormatNewsBody(state.storyNews[0], state, story));
            StringAssert.Contains("ATTAQUÉ", CampaignTreaties.FormatList(state, story.Treaties));
            Assert.AreEqual(MissionType.Defense, MissionAssignment.GetType(state, World("G1A-111")));

            // Défendu : l'alliance est scellée.
            var report = new MissionReport { victory = true, destination = "G1A-111", missionType = MissionType.Defense };
            CampaignTreaties.ApplyMission(state, report, story, Discovery);
            CampaignDistress.ApplyMission(state, report, story, new System.Random(1));
            Assert.AreEqual("Alliance scellée avec G1A-111 : son apport est doublé. Mineurs : +6 naquadah par mois.", report.treatyNews);
            Assert.IsFalse(CampaignDistress.IsActive(state));
            Assert.AreEqual(2, state.treaties[0].level);

            // Attaqué de nouveau, et perdu.
            CampaignDistress.StartCall(state, story.Distress, Discovery, new System.Random(3));
            report = new MissionReport { destination = "G1A-111", missionType = MissionType.Defense };
            CampaignTreaties.ApplyMission(state, report, story, Discovery);
            CampaignDistress.ApplyMission(state, report, story, new System.Random(1));
            Assert.AreEqual("Notre allié G1A-111 est tombé, le traité est rompu. Nous perdons ses mineurs (+6 naquadah par mois).", report.treatyNews);
            Assert.AreEqual(0, CampaignTreaties.Count(state));
        }

        [Test]
        public void AnUnansweredCall_BreaksTheTreaty_AndAStrangerCanStillCall()
        {
            CampaignState state = CreateState();
            StoryRules story = CreateStory();
            CampaignTreaties.Sign(state, World("G1A-111"), false, story.Treaties);
            CampaignDistress.StartCall(state, story.Distress, Discovery, new System.Random(3));
            state.storyNews.Clear();
            CampaignDistress.Progress(state, 6 * Day, story, Discovery, new System.Random(3));
            Assert.AreEqual(0, CampaignTreaties.Count(state));
            Assert.AreEqual(StoryNewsType.DistressLost, state.storyNews[0].type);
            StringAssert.Contains("traité avec ce monde est rompu", CampaignDistress.FormatNewsBody(state.storyNews[0], state, story));

            CampaignTreaties.Sign(state, World("G2B-222"), false, story.Treaties);
            CampaignDistress.StartCall(state, CreateStory(0).Distress, Discovery, new System.Random(3));
            Assert.IsFalse(state.distress.allied);
            Assert.AreNotEqual("G2B-222", state.distress.address.designation);
            var report = new MissionReport { victory = true, destination = state.distress.address.designation, missionType = MissionType.Defense };
            CampaignTreaties.ApplyMission(state, report, story, Discovery);
            Assert.AreEqual(2, CampaignTreaties.Count(state), "un village sauvé signe aussi");
        }

        [Test]
        public void InTheProject_TheGateShowsAnAttackedAllyOnce()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            Assert.IsNotNull(settings.StoryRules.Treaties);
            Assert.AreSame(settings.StoryRules.Treaties, settings.FundingRules.Treaties);
            Assert.AreSame(settings.StoryRules.Treaties, settings.StaffRules.Treaties);
            CampaignState state = CreateState();
            state.discoveredAddresses.Add(World("G1A-111"));
            CampaignTreaties.Sign(state, World("G1A-111"), false, settings.StoryRules.Treaties);
            var rules = new DistressRules { AlliedChance = 100 };
            CampaignDistress.StartCall(state, rules, Discovery, new System.Random(3));
            var gate = new List<IGateDestination>();
            settings.GetGateDestinations(state, gate);
            Assert.AreEqual("G1A-111", gate[0].Designation, "l'urgence d'abord");
            Assert.AreEqual(1, gate.FindAll(world => world.Designation == "G1A-111").Count);
        }
    }
}
