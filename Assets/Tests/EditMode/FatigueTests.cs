using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Units;
using NUnit.Framework;

namespace DoorToHeaven.Tests
{
    /// <summary>Fatigue des soldats (étape 86) : heures de repos, seuils, retour de mission, textes.</summary>
    public sealed class FatigueTests
    {
        private const int Day = 24;

        private static CampaignState NewState(params string[] names)
        {
            var soldiers = new List<(string, string)>();
            foreach (string name in names)
            {
                soldiers.Add((name, "Soldier"));
            }
            return CampaignRules.CreateNew(1000000, 2027, 1, 1, soldiers);
        }

        private static MissionReport Send(CampaignState state, params int[] ids)
        {
            var report = new MissionReport { victory = true };
            foreach (int id in ids)
            {
                report.sentSoldierIds.Add(id);
                report.soldierResults.Add(new SoldierMissionResult { soldierId = id });
            }
            return report;
        }

        private static MedicalRules Medical(FatigueRules fatigue) => new MedicalRules(48, 2, null, fatigue);

        [Test]
        public void Levels_FollowTheHoursOfRestToTake()
        {
            var rules = new FatigueRules();
            Assert.AreEqual(FatigueLevel.Rested, rules.GetLevel(0));
            Assert.AreEqual(FatigueLevel.Rested, rules.GetLevel(7 * Day), "une seule mission ne fatigue pas");
            Assert.AreEqual(FatigueLevel.Tired, rules.GetLevel(8 * Day + 1));
            Assert.AreEqual(FatigueLevel.Exhausted, rules.GetLevel(16 * Day + 1));
            Assert.Less(rules.GetAimPenalty(FatigueLevel.Tired), rules.GetAimPenalty(FatigueLevel.Exhausted));
            Assert.AreEqual(0, rules.GetAimPenalty(FatigueLevel.Rested));
            Assert.AreEqual(FatigueLevel.Rested, new FatigueRules(missionDays: 0).GetLevel(5000), "réglage à 0 : pas de fatigue");
        }

        [Test]
        public void Missions_AddUp_AndTheBaseGivesRest()
        {
            CampaignState state = NewState("Alpha", "Bravo", "Charlie");
            var rules = new FatigueRules();
            SoldierRecord alpha = state.soldiers[0];
            CampaignRules.ApplyMissionResult(state, Send(state, 1, 2), 1, medical: Medical(rules));
            Assert.AreEqual(7 * Day, alpha.fatigueHours);
            Assert.AreEqual(0, state.soldiers[2].fatigueHours, "il est resté à la base");
            Assert.AreEqual(FatigueLevel.Rested, CampaignFatigue.GetLevel(alpha, rules));

            CampaignRules.ApplyMissionResult(state, Send(state, 1), 1, medical: Medical(rules));
            Assert.AreEqual(13 * Day, alpha.fatigueHours, "le jour de mission a passé avant");
            Assert.AreEqual(FatigueLevel.Tired, CampaignFatigue.GetLevel(alpha, rules));
            Assert.AreEqual(5 * Day, CampaignFatigue.GetHoursLeft(alpha, rules));
            StringAssert.Contains("fatigué, reposé dans 5 j", CampaignFatigue.Format(alpha, rules));

            CampaignRules.AdvanceHours(state, 5 * Day, null, medical: Medical(rules));
            Assert.AreEqual(FatigueLevel.Rested, CampaignFatigue.GetLevel(alpha, rules));
            Assert.IsEmpty(CampaignFatigue.Format(alpha, rules));
            CampaignRules.AdvanceHours(state, 50 * Day, null, medical: Medical(rules));
            Assert.AreEqual(0, alpha.fatigueHours);
        }

        [Test]
        public void ALostComrade_WeighsOnTheOthers_UpToALimit()
        {
            CampaignState state = NewState("Alpha", "Bravo");
            var rules = new FatigueRules();
            MissionReport report = Send(state, 1, 2);
            report.deadSoldierIds.Add(2);
            CampaignRules.ApplyMissionResult(state, report, 0, medical: Medical(rules));
            Assert.AreEqual(10 * Day, state.soldiers[0].fatigueHours);
            Assert.AreEqual(FatigueLevel.Rested, CampaignFatigue.GetLevel(state.soldiers[1], rules), "il est mort");
            for (int i = 0; i < 6; i++)
            {
                CampaignRules.ApplyMissionResult(state, Send(state, 1), 0, medical: Medical(rules));
            }
            Assert.AreEqual(rules.MaxHours, state.soldiers[0].fatigueHours, "jamais plus que quelques jours après l'épuisement");
            StringAssert.StartsWith("Épuisé : Alpha.", CampaignFatigue.FormatReport(state, new[] { 1, 2 }, rules));
        }

        [Test]
        public void AwayFromTheBase_NobodyRests()
        {
            CampaignState state = NewState("Alpha", "Bravo");
            state.soldiers[0].fatigueHours = state.soldiers[1].fatigueHours = 100;
            state.soldiers[0].status = SoldierStatus.Away;
            CampaignFatigue.Progress(state, 10, new FatigueRules());
            Assert.AreEqual(100, state.soldiers[0].fatigueHours);
            Assert.AreEqual(90, state.soldiers[1].fatigueHours);
        }

        [Test]
        public void WithoutRules_NothingChanges()
        {
            CampaignState state = NewState("Alpha");
            CampaignRules.ApplyMissionResult(state, Send(state, 1), 1);
            Assert.AreEqual(0, state.soldiers[0].fatigueHours);
            Assert.AreEqual(FatigueLevel.Rested, CampaignFatigue.GetLevel(state.soldiers[0], null));
            Assert.IsEmpty(CampaignFatigue.FormatPenalty(null, new FatigueRules()));
        }
    }
}
