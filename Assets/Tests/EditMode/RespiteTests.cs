using System.Collections.Generic;
using DoorToHeaven.Campaign;
using NUnit.Framework;
using UnityEditor;

namespace DoorToHeaven.Tests
{
    /// <summary>Répit après un désastre et fonds d'urgence (étape 88).</summary>
    public sealed class RespiteTests
    {
        private const int Day = 24;

        private static CampaignState NewState(int day, int soldiers = 6)
        {
            var list = new List<(string, string)>();
            for (int i = 0; i < soldiers; i++)
            {
                list.Add(("Soldat " + i, "Class_Soldat"));
            }
            CampaignState state = CampaignRules.CreateNew(500000, 2027, 1, 1, list);
            state.day = day;
            return state;
        }

        private static MissionReport Report(bool victory, int sent, int dead, int captured = 0)
        {
            var report = new MissionReport { victory = victory };
            for (int id = 1; id <= sent; id++)
            {
                report.sentSoldierIds.Add(id);
                if (id <= dead)
                {
                    report.deadSoldierIds.Add(id);
                }
                else if (id <= dead + captured)
                {
                    report.capturedSoldierIds.Add(id);
                }
            }
            return report;
        }

        private static StoryRules Story(RespiteRules rules) => new StoryRules(null, 8, 12, 20, 1, respite: rules);

        [Test]
        public void OnlyALostSquad_IsADisaster()
        {
            var rules = new RespiteRules();
            Assert.IsTrue(CampaignRespite.IsDisaster(Report(false, 4, 1, 1), rules), "la moitié, morts et prisonniers ensemble");
            Assert.IsFalse(CampaignRespite.IsDisaster(Report(false, 4, 1), rules));
            Assert.IsFalse(CampaignRespite.IsDisaster(Report(true, 4, 3), rules), "une victoire coûteuse ne rassure pas l'ennemi");
            Assert.IsFalse(CampaignRespite.IsDisaster(Report(false, 2, 2), rules), "une équipe trop petite");
            Assert.IsFalse(CampaignRespite.IsDisaster(null, rules));
        }

        [Test]
        public void ADisaster_LowersTheMissions_ForAMonth()
        {
            CampaignState state = NewState(180); // menace 5 sans victoire
            int threat = CampaignThreat.GetLevel(state, null);
            StoryRules story = Story(new RespiteRules());
            MissionReport report = Report(false, 4, 3);
            CampaignRespite.ApplyMission(state, report, story);
            Assert.AreEqual(threat - 2, CampaignRespite.GetMissionLevel(state, null));
            Assert.AreEqual(threat, CampaignThreat.GetLevel(state, null), "les volontaires gardent leur grade");
            StringAssert.Contains("pendant 30 j", CampaignRespite.FormatReport(report));

            CampaignRespite.Progress(state, 10 * Day);
            CampaignRespite.ApplyMission(state, Report(false, 4, 4), story);
            CampaignRespite.ApplyMission(state, Report(false, 4, 4), story);
            Assert.AreEqual(4, state.respiteLevels, "au plus quatre niveaux");
            Assert.AreEqual(30 * Day, state.respiteHours, "le mois repart de zéro");
            CampaignRespite.Progress(state, 30 * Day - 1);
            Assert.AreEqual(4, state.respiteLevels);
            CampaignRespite.Progress(state, 1);
            Assert.AreEqual(threat, CampaignRespite.GetMissionLevel(state, null));
        }

        [Test]
        public void TheLevel_NeverGoesBelowTheFirst_AndLegendHasNoRespite()
        {
            CampaignState state = NewState(0);
            state.respiteLevels = 4;
            Assert.AreEqual(1, CampaignRespite.GetMissionLevel(state, null));

            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            Assert.AreEqual(4, settings.GetDifficulty(CampaignDifficulty.Veteran).respiteLevels);
            Assert.AreEqual(0, settings.GetDifficulty(CampaignDifficulty.Legend).respiteLevels);
            CampaignState legend = NewState(180);
            CampaignRespite.ApplyMission(legend, Report(false, 4, 4), Story(new RespiteRules(maxLevels: 0)));
            Assert.AreEqual(0, legend.respiteLevels);
            CampaignRespite.ApplyMission(legend, Report(false, 4, 4), new StoryRules(null, 8, 12, 20, 1));
            Assert.AreEqual(0, legend.respiteLevels, "sans réglage, rien");
        }

        [Test]
        public void Volunteers_ComeWithEmergencyFunds_WhenTheBaseIsRuined()
        {
            var recruitment = new RecruitmentRules(25000, 3 * Day, 4, new[] { "Class_Soldat" });
            var story = new StoryRules(null, 8, 12, 20, 1, string.Empty, null, new SupportRules(4, 30, string.Empty, recruitment, _ => 2, 100000));
            CampaignState poor = NewState(90, 1);
            poor.budget = -5000;
            Assert.AreEqual(3, CampaignSupport.Progress(poor, 1, story, new System.Random(1)));
            Assert.AreEqual(100000, poor.budget);
            string body = StoryText.FormatNewsBody(poor.storyNews[0], null, story);
            StringAssert.Contains("Fonds d'urgence : +105 000 $", body);
            StringAssert.Contains("2 promotions déjà gagnées", body);

            CampaignState rich = NewState(90, 1);
            CampaignSupport.Progress(rich, 1, story, new System.Random(1));
            Assert.AreEqual(500000, rich.budget);
            StringAssert.DoesNotContain("Fonds d'urgence", StoryText.FormatNewsBody(rich.storyNews[0], null, story));
        }
    }
}
