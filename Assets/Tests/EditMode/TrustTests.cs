using System;
using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;

namespace DoorToHeaven.Tests
{
    /// <summary>Le Trust (étape 145) : ses vols, l'enquête, ses bases, ses hommes et ses textes.</summary>
    public sealed class TrustTests
    {
        private const int Day = BaseConstruction.HoursPerDay;

        private static CampaignSettings Settings => AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
        private static StoryRules Story => Settings.StoryRules;
        private static TrustRules Rules => Story.Trust;
        private static EnemyForceData Forces => AssetDatabase.LoadAssetAtPath<EnemyForceData>("Assets/Data/Enemies/EnemyForces.asset");

        private static CampaignState NewState()
        {
            return new CampaignState { startYear = 2027, startMonth = 1, startDay = 1, budget = 500000, confidence = 60, storyInitialized = true };
        }

        private static void Pass(CampaignState state, int hours, int seed = 1)
        {
            CampaignTrust.Progress(state, hours, Story, Settings.DiscoveryRules, Settings.TechnologyRules, new Random(seed));
        }

        /// <summary>Vol, enquête payée et terminée : la base est trouvée.</summary>
        private static void FindBase(CampaignState state)
        {
            CampaignTrust.Strike(state, Rules, Settings.TechnologyRules, new Random(3));
            Assert.IsTrue(CampaignTrust.Decide(state, 0, Story, Settings.TechnologyRules));
            Pass(state, Rules.InvestigationDays * Day);
            Assert.IsTrue(CampaignTrust.IsFound(state));
        }

        private static MissionReport NewReport(CampaignState state, bool victory)
        {
            return new MissionReport { destination = state.trust.address.designation, victory = victory };
        }

        [Test]
        public void TheFirstStrike_TakesMoney_WithinTheFirstMonth()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                CampaignState state = NewState();
                Pass(state, (Rules.FirstMinDays - 1) * Day, seed);
                Assert.AreEqual(0, state.trust.strikes, "trop tôt");
                state = NewState();
                Pass(state, Rules.FirstMaxDays * Day, seed);
                Assert.AreEqual(1, state.trust.strikes);
                Assert.AreEqual(500000 - 40000, state.budget, "8 % du budget");
                Assert.AreEqual(40000, state.trust.stolenMoney);
                Assert.AreEqual(StoryNewsType.TrustStrike, state.storyNews.Single().type);
            }
        }

        [Test]
        public void EachStrike_HasItsLimits()
        {
            CampaignState state = NewState();
            state.budget = 5000;
            CampaignTrust.Ensure(state);
            CampaignTrust.Apply(state, TrustStrikeKind.Money, Rules, null);
            Assert.AreEqual(0, state.budget, "jamais de dette");
            CampaignTrust.Apply(state, TrustStrikeKind.Money, Rules, null);
            Assert.AreEqual(TrustStrikeKind.Press, (TrustStrikeKind)state.storyNews.Last().chapter, "caisses vides : la presse");
            state.budget = 9000000;
            CampaignTrust.Apply(state, TrustStrikeKind.Money, Rules, null);
            Assert.AreEqual(9000000 - Rules.MaxMoney, state.budget);
            state.naquadah = 20;
            state.trinium = 9;
            CampaignTrust.Apply(state, TrustStrikeKind.Materials, Rules, null);
            Assert.AreEqual(15, state.naquadah);
            Assert.AreEqual(7, state.trinium);
            var research = new ResearchProgress { id = "x", points = 100 };
            CampaignTrust.Apply(state, TrustStrikeKind.Laboratory, Rules, research);
            Assert.AreEqual(0, research.points);
            state.confidence = 2;
            CampaignTrust.Apply(state, TrustStrikeKind.Press, Rules, null);
            Assert.AreEqual(0, state.confidence);
            StringAssert.Contains("Confiance −2", StoryText.FormatNewsBody(state.storyNews.Last(), state, Story));
        }

        [Test]
        public void AnInvestigation_CostsMoney_ThenFindsABaseForSomeDays()
        {
            CampaignState state = NewState();
            CampaignTrust.Strike(state, Rules, Settings.TechnologyRules, new Random(3));
            Assert.IsTrue(CampaignTrust.IsDecision(state));
            long budget = state.budget;
            Assert.IsTrue(CampaignTrust.Decide(state, 0, Story, Settings.TechnologyRules));
            Assert.AreEqual(budget - Rules.InvestigationCost, state.budget);
            Assert.IsEmpty(state.storyNews);
            StringAssert.Contains("Enquête sur le Trust", CampaignTrust.FormatProgressLine(state));
            Pass(state, Rules.InvestigationDays * Day - 1);
            Assert.IsFalse(CampaignTrust.IsFound(state));
            Pass(state, 1);
            Assert.IsTrue(CampaignTrust.IsFound(state));
            Assert.AreEqual("UNE CELLULE DU TRUST", StoryText.FormatNewsTitle(state.storyNews.Last(), Story));
            var destinations = new List<IGateDestination>();
            Settings.GetGateDestinations(state, destinations);
            Assert.IsTrue(destinations.Any(destination => CampaignTrust.IsTarget(state, destination.Designation)), "proposée par la porte");
            Assert.AreEqual(MissionType.Recovery, MissionAssignment.GetType(state, state.trust.address));
            Pass(state, Rules.StayDays * Day);
            Assert.IsFalse(CampaignTrust.IsFound(state), "vidée");
        }

        [Test]
        public void WithoutMoney_OnlyIgnoringIsPossible()
        {
            CampaignState state = NewState();
            CampaignTrust.Strike(state, Rules, Settings.TechnologyRules, new Random(3));
            state.budget = Rules.InvestigationCost - 1;
            Assert.IsFalse(CampaignTrust.CanInvestigate(state, Rules));
            Assert.IsFalse(CampaignTrust.Decide(state, 0, Story, Settings.TechnologyRules));
            Assert.IsTrue(CampaignTrust.Decide(state, 1, Story, Settings.TechnologyRules));
            Assert.IsFalse(CampaignTrust.IsInvestigating(state));
        }

        [Test]
        public void TwoCells_LeadToTheHeadquarters_AndItsFallEndsTheTrust()
        {
            CampaignState state = NewState();
            foreach (MissionType expected in new[] { MissionType.Recovery, MissionType.Capture })
            {
                FindBase(state);
                Assert.AreEqual(expected, CampaignTrust.GetMission(state));
                Assert.IsFalse(CampaignTrust.IsHeadquarters(state, Rules));
                long budget = state.budget, stolen = state.trust.stolenMoney;
                int confidence = state.confidence;
                MissionReport report = NewReport(state, true);
                CampaignTrust.ApplyMission(state, report, Story, new Random(5));
                Assert.AreEqual(budget + stolen + Rules.CellMoney, state.budget, "l'argent volé est retrouvé");
                Assert.AreEqual(confidence + Rules.CellConfidence, state.confidence);
                Assert.AreEqual(0, state.trust.stolenMoney);
                Assert.IsFalse(CampaignTrust.IsFound(state));
                StringAssert.StartsWith("Cellule du Trust détruite", CampaignTrust.FormatReport(report));
                state.storyNews.Clear();
            }
            FindBase(state);
            Assert.IsTrue(CampaignTrust.IsHeadquarters(state, Rules));
            Assert.AreEqual(1, state.storyNews.Last().chapter);
            MissionReport last = NewReport(state, true);
            CampaignTrust.ApplyMission(state, last, Story, new Random(5));
            Assert.IsTrue(state.trust.defeated);
            StringAssert.StartsWith("Quartier général", CampaignTrust.FormatReport(last));
            Assert.AreEqual(StoryNewsType.TrustFallen, state.storyNews.Last().type);
            state.storyNews.Clear();
            Pass(state, 200 * Day);
            Assert.IsEmpty(state.storyNews, "plus jamais");
        }

        [Test]
        public void ALostMission_LosesTheBase_ButNotTheTrail()
        {
            CampaignState state = NewState();
            FindBase(state);
            long stolen = state.trust.stolenMoney;
            CampaignTrust.ApplyMission(state, NewReport(state, false), Story, new Random(5));
            Assert.IsFalse(CampaignTrust.IsFound(state));
            Assert.AreEqual(0, state.trust.cellsDestroyed);
            Assert.AreEqual(stolen, state.trust.stolenMoney, "il sera retrouvé plus tard");
        }

        [Test]
        public void APrisonerWhoTalks_SavesAnInvestigation()
        {
            CampaignState state = NewState();
            Assert.IsNotEmpty(CampaignTrust.AddLead(state));
            Pass(state, Day);
            Assert.IsTrue(CampaignTrust.IsFound(state));
            Assert.IsEmpty(CampaignTrust.AddLead(state), "déjà une base à attaquer");
            InterrogationRules interrogation = Story.Interrogation;
            Assert.AreEqual(CampaignTrust.AgentKey, interrogation.Find(CampaignTrust.CommandoKey).typeKey);
            Assert.AreEqual(CampaignTrust.ChiefKey, interrogation.Find(CampaignTrust.ChiefKey).typeKey);
            Assert.AreEqual("goauld", interrogation.Find(CampaignTrust.DirectorKey).typeKey);
        }

        [Test]
        public void ThePlan_HasOnlyTheMenOfTheTrust()
        {
            CampaignState state = NewState();
            FindBase(state);
            for (int level = EnemyForceRules.MinLevel; level <= EnemyForceRules.MaxLevel; level++)
            {
                for (int seed = 1; seed < 40; seed++)
                {
                    MissionPlan plan = MissionPlanner.CreatePlan(state.trust.address, false, seed, MissionType.Recovery);
                    plan.threatLevel = level;
                    CampaignTrust.PreparePlan(state, state.trust.address, Story, plan);
                    Assert.IsTrue(plan.trust);
                    Assert.AreEqual(SiteKind.EarthOutpost, plan.ImposedSite);
                    Assert.AreEqual(0, CannonRules.Draw(plan, 100));
                    Assert.IsFalse(PriestRules.Draw(plan, 100) || SniperRules.Draw(plan, 100) || CampaignAshrak.CanCome(plan));
                    List<string> enemies = CampaignProbe.GetEnemies(plan, Forces.CreateTrustTable(), out _, out _);
                    Assert.IsTrue(enemies.All(CampaignTrust.IsTrustKey), string.Join(", ", enemies));
                    Assert.AreEqual(CampaignTrust.ChiefKey, enemies[0], "le chef garde le site");
                }
            }
            state.trust.cellsDestroyed = Rules.CellsBeforeHeadquarters;
            MissionPlan headquarters = MissionPlanner.CreatePlan(state.trust.address, false, 7, MissionType.Elimination);
            headquarters.threatLevel = 5;
            CampaignTrust.PreparePlan(state, state.trust.address, Story, headquarters);
            Assert.AreEqual(CampaignTrust.DirectorKey, CampaignProbe.GetEnemies(headquarters, Forces.CreateTrustTable(), out _, out _)[0]);
        }

        [Test]
        public void TheFiles_AreComplete()
        {
            foreach (string key in new[] { CampaignTrust.AgentKey, CampaignTrust.CommandoKey, CampaignTrust.ChiefKey, CampaignTrust.DirectorKey })
            {
                EnemyTypeData type = Forces.FindSpecial(key);
                Assert.IsNotNull(type, key);
                Assert.IsNotNull(type.Weapon, key);
                Assert.AreEqual(key != CampaignTrust.DirectorKey, type.IsHuman, key);
                Assert.IsTrue(Forces.GetAllTypes().Contains(type), key);
                Assert.IsNotEmpty(EnemyAdvice.Get(key));
            }
            Assert.IsTrue(SurrenderRules.IsLeader(Forces.FindSpecial(CampaignTrust.ChiefKey)));
            Assert.AreEqual(TrustForceRules.CreateDefault().Groups.Count, Forces.CreateTrustTable().Groups.Count, "mêmes groupes que les valeurs de départ");
            Assert.IsFalse(Forces.CreateTable().Groups.Any(group => group.Members.Any(CampaignTrust.IsTrustKey)), "jamais avec les Goa'uld");
        }

        [Test]
        public void EveryText_IsWritten()
        {
            CampaignState state = NewState();
            Assert.LessOrEqual(CampaignTrust.GetInvestigateLabel(Rules).Length, 22);
            CampaignTrust.Ensure(state).strikes = 2;
            foreach (TrustStrikeKind kind in Enum.GetValues(typeof(TrustStrikeKind)))
            {
                var news = new StoryNews { type = StoryNewsType.TrustStrike, chapter = (int)kind, detail = "Volé : 40 000 $" };
                StringAssert.Contains("Volé : 40 000 $", StoryText.FormatNewsBody(news, state, Story));
            }
            Assert.AreEqual("LE TRUST EST TOMBÉ", StoryText.FormatNewsTitle(new StoryNews { type = StoryNewsType.TrustFallen }, Story));
            StringAssert.StartsWith("Forêt tempérée. ", CampaignTrust.CreateDescription("Forêt tempérée. Quelques ruines.", false));
        }
    }
}
