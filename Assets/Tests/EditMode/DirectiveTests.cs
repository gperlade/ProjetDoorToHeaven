using System;
using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Directives du mois (étape 98) : tirage, choix, durée, effet de chacune.</summary>
    public sealed class DirectiveTests
    {
        private const int Day = BaseConstruction.HoursPerDay;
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
            CampaignDirectives.Progress(state, story); // premier mois : rien à choisir
        }

        private void NextMonth(int seed = 1)
        {
            DateTime next = CampaignFunding.GetNextFundingDate(state);
            state.day += (int)Math.Ceiling((next - state.CurrentDate).TotalDays);
            CampaignFunding.ProcessMonths(state, settings.FundingRules);
            CampaignDirectives.Progress(state, story, new System.Random(seed));
        }

        /// <summary>Met cette directive en vigueur, comme si elle avait été proposée et choisie.</summary>
        private int Adopt(DirectiveType type)
        {
            state.directives.offers = new List<DirectiveType> { type };
            Assert.IsTrue(CampaignDirectives.Choose(state, type, story));
            return story.Directives.Find(type).value;
        }

        [Test]
        public void TheFirstChoice_ComesWithTheFirstReport_AndLastsOneMonth()
        {
            Assert.IsFalse(CampaignDirectives.IsPending(state), "rien le premier mois");
            NextMonth();
            Assert.IsTrue(CampaignDirectives.IsPending(state));
            Assert.AreEqual(3, state.directives.offers.Distinct().Count());

            DirectiveType chosen = state.directives.offers[1];
            DirectiveType absent = Enum.GetValues(typeof(DirectiveType)).Cast<DirectiveType>()
                .First(type => type != DirectiveType.None && !state.directives.offers.Contains(type));
            Assert.IsFalse(CampaignDirectives.Choose(state, absent, story), "elle n'est pas proposée");
            Assert.IsTrue(CampaignDirectives.Choose(state, chosen, story));
            Assert.IsFalse(CampaignDirectives.IsPending(state));
            Assert.IsFalse(CampaignDirectives.Choose(state, chosen, story), "un seul choix par mois");
            Assert.AreEqual(story.Directives.Find(chosen).value, CampaignDirectives.GetValue(state, chosen));
            StringAssert.Contains(story.Directives.Find(chosen).name, CampaignDirectives.FormatProgressLine(state, story));

            NextMonth();
            Assert.AreEqual(0, CampaignDirectives.GetValue(state, chosen), "elle prend fin au bilan suivant");
            Assert.IsEmpty(CampaignDirectives.FormatProgressLine(state, story));
        }

        [Test]
        public void TheDirectiveOfTheMonthBefore_IsNotOfferedAgain()
        {
            NextMonth();
            DirectiveType chosen = state.directives.offers[0];
            Assert.IsTrue(CampaignDirectives.Choose(state, chosen, story));
            for (int seed = 0; seed < 40; seed++)
            {
                state.directives.active = chosen;
                state.directives.monthIndex--; // le même mois, tiré une nouvelle fois
                CampaignDirectives.Progress(state, story, new System.Random(seed));
                CollectionAssert.DoesNotContain(state.directives.offers, chosen);
            }
        }

        [Test]
        public void ARoomNotBuiltYet_HasNoDirective()
        {
            state.facility.rooms.RemoveAll(room => room.type == RoomType.Laboratory || room.type == RoomType.Workshop);
            for (int seed = 0; seed < 40; seed++)
            {
                state.directives.monthIndex--;
                CampaignDirectives.Progress(state, story, new System.Random(seed));
                CollectionAssert.DoesNotContain(state.directives.offers, DirectiveType.Research);
                CollectionAssert.DoesNotContain(state.directives.offers, DirectiveType.Workshop);
            }
        }

        [Test]
        public void EveryDirective_HasItsTexts()
        {
            foreach (DirectiveType type in Enum.GetValues(typeof(DirectiveType)))
            {
                if (type == DirectiveType.None)
                {
                    continue;
                }
                DirectiveProfile profile = story.Directives.Find(type);
                Assert.IsNotNull(profile, type.ToString());
                StringAssert.Contains("{0}", profile.description);
                StringAssert.Contains("{0}", profile.summary);
                StringAssert.DoesNotContain("{0}", CampaignDirectives.FormatOffer(profile));
                Assert.LessOrEqual(profile.name.Length, 26, "le nom tient sur une ligne de la colonne");
            }
        }

        [Test]
        public void Funding_RaisesTheReportOfItsMonth()
        {
            CampaignState without = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            int value = Adopt(DirectiveType.Funding);
            NextMonth();
            FundingReport report = state.pendingReports[0];
            Assert.AreEqual(value, report.directiveBonus);
            without.day = state.day;
            CampaignFunding.ProcessMonths(without, settings.FundingRules);
            Assert.AreEqual(without.pendingReports[0].funding * (100 + value) / 100, report.funding);
            StringAssert.Contains("directive du mois", CampaignFunding.FormatReport(report, null, 2));

            NextMonth();
            Assert.AreEqual(0, state.pendingReports[1].directiveBonus);
        }

        [Test]
        public void Research_And_Workshop_GoFaster()
        {
            TechnologyRules technology = settings.TechnologyRules;
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Generator, 3, 8, 8));
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Generator, 3, 12, 12));
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Laboratory, 3, 4, 4));
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Workshop, 3, 0, 0));
            int research = CampaignResearch.GetRate(state, ResearchBranch.Laboratory, technology);
            int training = CampaignResearch.GetRate(state, ResearchBranch.Training, technology);
            int workshop = CampaignWorkshop.GetRate(state, technology);
            Assert.Greater(research, 0);
            Assert.Greater(workshop, 0);

            Adopt(DirectiveType.Research);
            Assert.Greater(CampaignResearch.GetRate(state, ResearchBranch.Laboratory, technology), research);
            Assert.AreEqual(training, CampaignResearch.GetRate(state, ResearchBranch.Training, technology), "l'entraînement n'est pas une recherche");
            Assert.AreEqual(workshop, CampaignWorkshop.GetRate(state, technology));
            int value = Adopt(DirectiveType.Workshop);
            Assert.AreEqual(workshop * (100 + value) / 100, CampaignWorkshop.GetRate(state, technology));
            Assert.AreEqual(research, CampaignResearch.GetRate(state, ResearchBranch.Laboratory, technology));
        }

        [Test]
        public void Healing_Discovery_And_Recruits()
        {
            int healing = CampaignMedical.GetHealingSpeed(state);
            Assert.AreEqual(healing + Adopt(DirectiveType.Healing), CampaignMedical.GetHealingSpeed(state));

            int hours = CampaignDiscovery.GetHoursPerAddress(state, settings.DiscoveryRules);
            Adopt(DirectiveType.Discovery);
            Assert.Less(CampaignDiscovery.GetHoursPerAddress(state, settings.DiscoveryRules), hours);

            RecruitmentRules recruits = settings.RecruitmentRules;
            CampaignRecruitment.EnsureCandidates(state, recruits);
            Adopt(DirectiveType.Recruitment);
            Assert.AreEqual(recruits.Cost / 2, CampaignRecruitment.GetCost(state, recruits));
            state.budget = recruits.Cost / 2;
            Assert.AreEqual(RecruitCheck.Ok, CampaignRecruitment.TryRecruit(state, 0, recruits, 100));
            Assert.AreEqual(0, state.budget);
        }

        [Test]
        public void AMission_TiresLess_TeachesMore_AndBringsMoreBack()
        {
            MissionReport Send()
            {
                var report = new MissionReport { victory = true, naquadah = 10, trinium = 10 };
                int id = state.soldiers[0].id;
                report.sentSoldierIds.Add(id);
                report.soldierResults.Add(new SoldierMissionResult { soldierId = id, kills = 2 });
                state.soldiers[0].xp = 0;
                state.soldiers[0].fatigueHours = 0;
                CampaignRules.ApplyMissionResult(state, report, 1, medical: settings.MedicalRules, progression: settings.ProgressionRules);
                return report;
            }
            Send();
            int tired = state.soldiers[0].fatigueHours, xp = state.soldiers[0].xp;

            int days = Adopt(DirectiveType.Rest);
            Send();
            Assert.AreEqual(tired - days * Day, state.soldiers[0].fatigueHours);
            Assert.AreEqual(xp, state.soldiers[0].xp);
            Adopt(DirectiveType.Experience);
            Send();
            Assert.Greater(state.soldiers[0].xp, xp);
            Assert.AreEqual(tired, state.soldiers[0].fatigueHours);
            Adopt(DirectiveType.Materials);
            Assert.Greater(Send().naquadah, 10);
        }

        [Test]
        public void Disinformation_SlowsTheInvasion()
        {
            CampaignStory.EnsureStory(state, story);
            int Wait()
            {
                int before = state.invasionPoints;
                for (int i = 0; i < 100; i++)
                {
                    state.hour++;
                    CampaignStory.Progress(state, 1, story);
                }
                return state.invasionPoints - before;
            }
            Assert.AreEqual(100, Wait());
            int value = Adopt(DirectiveType.Invasion);
            Assert.AreEqual(100 - value, Wait(), 1);
        }

        [Test]
        public void ASave_KeepsTheDirective_AndTheAgendaReminds()
        {
            NextMonth();
            var items = new List<AgendaItem>();
            CampaignAgenda.Collect(state, settings, items);
            Assert.IsTrue(items.Any(item => item.Target == AgendaTarget.Directive));
            Adopt(DirectiveType.Healing);
            CampaignState copy = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.AreEqual(state.directives.value, CampaignDirectives.GetValue(copy, DirectiveType.Healing));
            CampaignAgenda.Collect(copy, settings, items);
            Assert.IsFalse(items.Any(item => item.Target == AgendaTarget.Directive));
        }
    }
}
