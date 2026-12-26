using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Binômes (étape 64) : cohésion, formation, niveaux, rupture, textes, sauvegarde.</summary>
    public sealed class BondTests
    {
        private static readonly BondRules Rules = new BondRules();
        private static readonly StoryRules Story = new StoryRules(null, 8, 12, 20, 1, bonds: Rules);

        private static CampaignState NewState()
        {
            CampaignState state = CampaignRules.CreateNew(500000, 2027, 1, 1, new List<(string, string)>
            {
                ("Alpha", "Class_Soldat"), ("Bravo", "Class_Scientifique"), ("Charlie", "Class_Jaffa"), ("Delta", "Class_Soldat")
            });
            state.storyInitialized = true;
            return state;
        }

        private static MissionReport Report(bool victory, params int[] team)
        {
            var report = new MissionReport { victory = victory, missionType = MissionType.Elimination, endReason = victory ? MissionEndReason.ZoneSecured : MissionEndReason.Withdrawn };
            report.sentSoldierIds.AddRange(team);
            foreach (int id in team)
            {
                report.soldierResults.Add(new SoldierMissionResult { soldierId = id });
            }
            return report;
        }

        [Test]
        public void MissionsTogether_FormAPair_AndOnlyOnePerSoldier()
        {
            CampaignState state = NewState();
            CampaignRules.ApplyMissionResult(state, Report(true, 1, 2), 0, story: Story); // 2 points
            Assert.IsNull(CampaignBonds.FindPair(state, 1));
            StringAssert.Contains("aucun (Bravo : 2 / 4)", CampaignBonds.FormatSheet(state, 1, Rules));
            MissionReport second = Report(true, 1, 2, 3); // 4 points à deux, 2 avec Charlie
            CampaignRules.ApplyMissionResult(state, second, 0, story: Story);
            Assert.AreEqual(2, CampaignBonds.FindPartner(state, 1).id);
            Assert.AreEqual(1, second.bondNews.Count);
            Assert.IsTrue(second.bondNews[0].isNew);
            StringAssert.Contains("Alpha et Bravo forment un binôme : Coéquipiers (+5 en visée", MissionReportText.FormatBody(state, second, null, null, Rules));

            // Charlie et Alpha atteignent 4 points à leur tour, mais Alpha a déjà son binôme.
            MissionReport third = Report(true, 1, 3);
            CampaignRules.ApplyMissionResult(state, third, 0, story: Story);
            Assert.AreEqual(0, third.bondNews.Count);
            Assert.IsNull(CampaignBonds.FindPair(state, 3));
            StringAssert.Contains("Binôme : aucun", CampaignBonds.FormatSheet(state, 3, Rules));
        }

        [Test]
        public void ADefeat_CountsLess_AndTheLevelsRise()
        {
            CampaignState state = NewState();
            CampaignBonds.AddShared(state, new[] { 1, 2 }, 10, Rules);
            MissionReport report = Report(false, 1, 2);
            CampaignRules.ApplyMissionResult(state, report, 0, story: Story);
            Assert.AreEqual(11, CampaignBonds.FindPair(state, 1).points);
            Assert.AreEqual(0, report.bondNews.Count);
            report = Report(true, 1, 2);
            CampaignRules.ApplyMissionResult(state, report, 0, story: Story);
            Assert.AreEqual(2, report.bondNews[0].level);
            Assert.IsFalse(report.bondNews[0].isNew);
            StringAssert.Contains("sont maintenant : Compagnons d'armes (+5 en visée et +5 en défense", CampaignBonds.FormatNews(state, report.bondNews, Rules));
            StringAssert.Contains("<b>Bravo</b> — Compagnons d'armes (13 / 24)", CampaignBonds.FormatSheet(state, 1, Rules));
            Assert.AreEqual(3, Rules.GetLevel(24));
            Assert.IsNull(Rules.Find(4));
        }

        [Test]
        public void DeathOrDeparture_FreesTheOther_ButNotCaptivity()
        {
            CampaignState state = NewState();
            CampaignBonds.AddShared(state, new[] { 1, 2 }, 6, Rules);
            CampaignBonds.AddShared(state, new[] { 1, 3 }, 6, Rules);
            state.soldiers[1].status = SoldierStatus.Captured;
            Assert.AreEqual(2, CampaignBonds.FindPartner(state, 1).id, "on n'abandonne pas un prisonnier");
            Assert.AreEqual(0, CampaignBonds.AddShared(state, new[] { 1, 2, 3 }, 1, Rules).Count);
            Assert.AreEqual(6, CampaignBonds.FindPair(state, 1).points, "prisonnier : absent de la mission");
            state.soldiers[1].status = SoldierStatus.Dead;
            Assert.IsNull(CampaignBonds.FindPair(state, 1));
            Assert.IsFalse(CampaignBonds.HasPairs(state));
            List<BondNews> news = CampaignBonds.AddShared(state, new[] { 1, 3 }, 1, Rules);
            Assert.AreEqual(3, CampaignBonds.FindPartner(state, 1).id);
            Assert.IsTrue(news[0].isNew);
            Assert.IsTrue(CampaignRecruitment.Dismiss(state, 3));
            Assert.IsNull(CampaignBonds.FindPair(state, 1));
        }

        [Test]
        public void WithoutTheRules_NothingHappens_AndASaveKeepsThePairs()
        {
            CampaignState state = NewState();
            MissionReport report = Report(true, 1, 2);
            CampaignRules.ApplyMissionResult(state, report, 0);
            Assert.AreEqual(0, state.bonds.Count);
            Assert.IsEmpty(CampaignBonds.FormatSheet(state, 1, null));
            CampaignBonds.AddShared(state, new[] { 1, 2 }, 5, Rules);
            CampaignState loaded = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.AreEqual(2, CampaignBonds.FindPartner(loaded, 1).id);
            Assert.AreEqual(5, CampaignBonds.FindPair(loaded, 2).points);
        }

        [Test]
        public void AnExpedition_BringsThemCloser()
        {
            CampaignState state = NewState();
            var expeditions = new ExpeditionRules();
            var story = new StoryRules(null, 8, 12, 20, 1, expedition: expeditions, bonds: Rules);
            state.expedition.open = true;
            for (int i = 0; i < 2; i++)
            {
                CampaignExpedition.FillOffers(state, expeditions, new Random(3));
                Assert.AreEqual(ExpeditionCheck.Ok, CampaignExpedition.TryLaunch(state, state.expedition.offers[0], new[] { 1, 2 }, expeditions));
                state.expedition.risk = 0;
                state.storyNews.Clear();
                CampaignExpedition.Progress(state, state.expedition.hoursLeft, story, new Random(3));
            }
            StringAssert.Contains("forment un binôme", state.storyNews.Find(news => news.type == StoryNewsType.ExpeditionBack).detail);
        }
    }
}
