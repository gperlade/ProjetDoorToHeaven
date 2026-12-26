using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using NUnit.Framework;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Soldats capturés (étape 63) : qui est emmené, trace retrouvée, mission de sauvetage, retour, transfert et disparition.</summary>
    public sealed class CaptivityTests
    {
        private const int Day = 24;

        private static readonly DiscoveryRules Discovery = new DiscoveryRules(240, _ => null);
        private static readonly CaptivityRules Rules = new CaptivityRules();
        private static readonly StoryRules Story = new StoryRules(null, 8, 12, 20, 1, captivity: Rules);

        private static CampaignState NewState()
        {
            CampaignState state = CampaignRules.CreateNew(500000, 2027, 1, 1, new List<(string, string)>
            {
                ("Alpha", "Class_Soldat"), ("Bravo", "Class_Scientifique"), ("Charlie", "Class_Jaffa"), ("Delta", "Class_Soldat")
            });
            state.storyInitialized = true;
            state.confidence = 50;
            for (int i = 0; i < 4; i++)
            {
                state.soldiers[i].xp = i * 100;
                state.soldiers[i].weaponId = "fusil";
            }
            return state;
        }

        private static MissionReport Defeat(params int[] leftBehind)
        {
            var report = new MissionReport { missionType = MissionType.Elimination, endReason = MissionEndReason.SquadLost, destination = "G2R-604", turns = 6 };
            report.sentSoldierIds.AddRange(new[] { 1, 2, 3, 4 });
            report.capturedSoldierIds.AddRange(leftBehind);
            foreach (int id in report.sentSoldierIds)
            {
                report.soldierResults.Add(new SoldierMissionResult { soldierId = id, kills = 1 });
                if (!leftBehind.Contains(id))
                {
                    report.deadSoldierIds.Add(id);
                }
            }
            return report;
        }

        /// <summary>Charlie et Delta sont capturés ; les délais sont fixés pour que Charlie soit retrouvé le premier.</summary>
        private static CampaignState StateWithCaptives()
        {
            CampaignState state = NewState();
            CampaignRules.ApplyMissionResult(state, Defeat(2, 3, 4), 0, story: Story);
            state.captives.Find(captive => captive.soldierId == 3).hoursToTrace = 5 * Day;
            state.captives.Find(captive => captive.soldierId == 4).hoursToTrace = 9 * Day;
            state.storyNews.Clear();
            return state;
        }

        [Test]
        public void TheMostExperienced_AreCaptured_AndTheOthersAreDead()
        {
            CampaignState state = NewState();
            MissionReport report = Defeat(2, 3, 4);
            CampaignRules.ApplyMissionResult(state, report, 0, story: Story);
            CollectionAssert.AreEquivalent(new[] { 3, 4 }, report.capturedSoldierIds);
            CollectionAssert.AreEquivalent(new[] { 1, 2 }, report.deadSoldierIds);
            Assert.AreEqual(2, state.captives.Count);
            Assert.AreEqual(SoldierStatus.Captured, state.soldiers[3].status);
            Assert.AreEqual(SoldierStatus.Dead, state.soldiers[1].status);

            // Vivant, mais il ne compte plus à la base : ni lit, ni solde, ni équipement, ni renvoi.
            Assert.IsTrue(state.soldiers[3].IsAlive);
            Assert.IsFalse(state.soldiers[3].IsAvailable);
            Assert.AreEqual(0, state.LivingSoldierCount);
            Assert.IsEmpty(state.soldiers[3].weaponId);
            Assert.IsFalse(CampaignRecruitment.Dismiss(state, 4));
            Assert.AreEqual(1, state.soldiers[3].kills);
            Assert.AreEqual(0, report.FindResult(4).xpGained);

            string line = MissionReportText.FormatSoldier(state, report, 4, MedicalRules.Default, 0);
            StringAssert.Contains("emmené par l'ennemi", line);
            StringAssert.Contains("(capturé)", CampaignHistory.FormatMission(state, state.missionLog.Single(), null));
            StringAssert.Contains("2 prisonniers", CampaignHistory.FormatSummary(state, null));
            StringAssert.Contains("trace recherchée", CampaignCaptivity.FormatProgressLines(state));
        }

        [Test]
        public void WithoutTheRules_OrInTheBase_TheyAreDead()
        {
            CampaignState state = NewState();
            CampaignRules.ApplyMissionResult(state, Defeat(3, 4), 0, story: new StoryRules(null, 8, 12, 20, 1));
            Assert.AreEqual(0, state.captives.Count);
            Assert.IsTrue(state.soldiers.TrueForAll(soldier => !soldier.IsAlive));

            state = NewState();
            MissionReport report = Defeat(3, 4);
            report.missionType = MissionType.BaseDefense;
            CampaignRules.ApplyMissionResult(state, report, 0, story: Story);
            Assert.AreEqual(0, state.captives.Count);
        }

        [Test]
        public void HisTrace_IsFound_AndTheGateOffersARescueWithHim()
        {
            CampaignState state = StateWithCaptives();
            CampaignCaptivity.Progress(state, 5 * Day - 1, Story, Discovery, new Random(1));
            Assert.AreEqual(0, state.storyNews.Count);
            CampaignCaptivity.Progress(state, 1, Story, Discovery, new Random(1));
            CapturedSoldier captive = state.captives.Find(candidate => candidate.IsFound);
            Assert.AreEqual(3, captive.soldierId);
            Assert.AreEqual(8 * Day, captive.hoursLeft);

            StoryNews news = state.storyNews.Single();
            Assert.AreEqual(StoryNewsType.CaptiveFound, news.type);
            Assert.AreEqual("SOLDAT RETROUVÉ", StoryText.FormatNewsTitle(news, Story));
            string body = StoryText.FormatNewsBody(news, state, Story);
            StringAssert.Contains("Charlie", body);
            StringAssert.Contains(captive.address.designation, body);
            StringAssert.Contains("8 j", body);

            var destinations = new List<IGateDestination>();
            CampaignCaptivity.AddDestinations(state, destinations);
            Assert.AreEqual(captive.address.designation, destinations.Single().Designation);
            Assert.AreEqual(MissionType.Rescue, MissionAssignment.GetType(state, destinations[0]));
            var plan = new MissionPlan();
            CampaignCaptivity.PreparePlan(state, destinations[0], plan);
            Assert.AreEqual(3, plan.captiveSoldierId);
            Assert.AreEqual("Class_Jaffa", plan.captiveClassId);
            state.soldiers[2].nickname = "Rempart";
            Assert.AreEqual("Rempart", CaptivePlanner.CreateIdentity(CaptivePlanner.FindSoldier(plan, state)).Name);
        }

        [Test]
        public void Freed_HeComesBackWounded_WithHisRank_AndNobodyElseJoins()
        {
            CampaignState state = StateWithCaptives();
            CampaignCaptivity.Progress(state, 5 * Day, Story, Discovery, new Random(1));
            string designation = state.captives.Find(captive => captive.IsFound).address.designation;
            state.soldiers[2].rank = 4;
            var report = new MissionReport { victory = true, missionType = MissionType.Rescue, destination = designation, endReason = MissionEndReason.ObjectiveDone };
            report.sentSoldierIds.Add(1);
            report.rescued = new RescuedPrisoner { soldierId = 3, name = "Charlie", classId = "Class_Jaffa" };
            CampaignRules.ApplyMissionResult(state, report, 0, story: Story);
            Assert.AreEqual(4, state.soldiers.Count, "pas un nouveau soldat");
            Assert.AreEqual(SoldierStatus.Wounded, state.soldiers[2].status);
            Assert.AreEqual(4, state.soldiers[2].rank);
            Assert.AreEqual(CaptiveOutcome.Freed, report.captiveOutcome);
            Assert.AreEqual(4, state.captives.Single().soldierId);
            Assert.IsNull(CampaignCaptivity.Find(state, designation), "la prison n'est plus proposée");
            string text = MissionReportText.FormatBody(state, report, null);
            StringAssert.Contains("est libre et revient à la base", text);
            StringAssert.DoesNotContain("rejoint la base", text);
        }

        [Test]
        public void NotFreed_HeIsMovedOnce_ThenLostForever()
        {
            CampaignState state = StateWithCaptives();
            state.captives.RemoveAll(captive => captive.soldierId == 4);
            CapturedSoldier charlie = state.captives.Single();
            CampaignCaptivity.Progress(state, 5 * Day, Story, Discovery, new Random(1));

            // Mission manquée : l'ennemi l'emmène ailleurs, puis sa trace est retrouvée sur un autre monde.
            string first = charlie.address.designation;
            var report = new MissionReport { missionType = MissionType.Rescue, destination = first, endReason = MissionEndReason.Withdrawn };
            CampaignRules.ApplyMissionResult(state, report, 0, story: Story);
            Assert.AreEqual(CaptiveOutcome.Moved, report.captiveOutcome);
            Assert.IsFalse(charlie.IsFound);
            Assert.That(charlie.hoursToTrace, Is.InRange(5 * Day, 10 * Day));
            state.storyNews.Clear();
            CampaignCaptivity.Progress(state, 10 * Day, Story, Discovery, new Random(2));
            Assert.IsTrue(charlie.IsFound);
            StringAssert.Contains("dernière chance", StoryText.FormatNewsBody(state.storyNews.Single(), state, Story));

            // Personne ne vient : il est perdu, et le mémorial le dit.
            state.storyNews.Clear();
            int confidence = state.confidence;
            CampaignCaptivity.Progress(state, 8 * Day, Story, Discovery, new Random(3));
            Assert.AreEqual(0, state.captives.Count);
            Assert.AreEqual(SoldierStatus.Dead, state.soldiers[2].status);
            Assert.AreEqual(confidence - 3, state.confidence);
            Assert.AreEqual("DISPARITION", StoryText.FormatNewsTitle(state.storyNews.Single(), Story));
            StringAssert.Contains("disparu aux mains de l'ennemi", CampaignRecruitment.FormatMemorial(state, state.soldiers[2], id => id));
        }

        [Test]
        public void KilledDuringTheRescue_HeIsBuried()
        {
            CampaignState state = StateWithCaptives();
            CampaignCaptivity.Progress(state, 5 * Day, Story, Discovery, new Random(1));
            var report = new MissionReport { missionType = MissionType.Rescue, captiveKilled = true, endReason = MissionEndReason.ObjectiveFailed };
            report.sentSoldierIds.Add(1);
            report.destination = state.captives.Find(captive => captive.IsFound).address.designation;
            CampaignRules.ApplyMissionResult(state, report, 0, story: Story);
            Assert.AreEqual(CaptiveOutcome.Killed, report.captiveOutcome);
            Assert.IsFalse(state.soldiers[2].IsAlive);
            StringAssert.Contains("mort pendant l'opération", MissionReportText.FormatBody(state, report, null));
        }
    }
}
