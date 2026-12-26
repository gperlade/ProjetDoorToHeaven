using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Opérations ennemies (étape 67) : calendrier, mission qui les empêche, effets sur chaque règle du jeu, textes, sauvegarde.</summary>
    public sealed class OperationTests
    {
        private const int Day = 24;

        private static readonly DiscoveryRules Discovery = new DiscoveryRules(240, _ => null);
        private static readonly OperationRules Rules = new OperationRules();
        private static readonly StoryRules Story = new StoryRules(null, 8, 12, 20, 1, operations: Rules);

        private static CampaignState NewState()
        {
            CampaignState state = CampaignRules.CreateNew(500000, 2027, 1, 1, new List<(string, string)> { ("Alpha", "Class_Soldat"), ("Bravo", "Class_Jaffa") });
            state.storyInitialized = true;
            state.confidence = 50;
            return state;
        }

        private static CampaignState Prepared(string id)
        {
            CampaignState state = NewState();
            CampaignOperations.Prepare(state, Rules, Discovery, new Random(3), id);
            return state;
        }

        /// <summary>Opération en cours, dont les effets agissent.</summary>
        private static CampaignState Active(string id)
        {
            CampaignState state = Prepared(id);
            CampaignOperations.Progress(state, Rules.PrepareDays * Day, Story, Discovery, new Random(3));
            Assert.IsTrue(state.operation.IsActive);
            Assert.AreEqual(id, CampaignOperations.GetEffects(state).id);
            return state;
        }

        private static void Advance(CampaignState state, int hours, FundingRules funding = null)
        {
            CampaignRules.AdvanceHours(state, hours, null, funding, discovery: Discovery, story: Story);
        }

        [Test]
        public void Schedule_Prepares_ThenStarts_ThenEnds_AndNeverRepeatsTooSoon()
        {
            CampaignState state = NewState();
            Advance(state, 19 * Day);
            Assert.IsFalse(state.operation.Exists);
            var names = new List<string>();
            for (int i = 0; i < Rules.Operations.Count; i++)
            {
                state.invasionPoints = 0; // l'invasion ne doit pas finir la campagne pendant ce test
                for (int hour = 0; hour < 60 * Day && !state.operation.Exists; hour++)
                {
                    Advance(state, 1);
                }
                Assert.IsTrue(state.operation.IsPrepared);
                Assert.That(state.operation.hoursLeft, Is.EqualTo(Rules.PrepareDays * Day));
                Assert.AreEqual(StoryNewsType.OperationPrepared, state.storyNews.Last().type);
                Assert.AreEqual(string.Empty, CampaignOperations.GetEffects(state).id, "pas d'effet pendant la préparation");
                names.Add(state.operation.current.id);
                Advance(state, Rules.PrepareDays * Day);
                Assert.IsTrue(state.operation.IsActive);
                Assert.AreEqual(StoryNewsType.OperationStarted, state.storyNews.Last().type);
                Advance(state, Rules.DurationDays * Day - 1);
                Assert.IsTrue(state.operation.IsActive);
                Advance(state, 1);
                Assert.IsFalse(state.operation.Exists);
                Assert.That(state.operation.hoursToNext, Is.InRange(Rules.DelayMin * Day, Rules.DelayMax * Day));
            }
            CollectionAssert.AllItemsAreUnique(names);
        }

        [Test]
        public void DestroyingTheRelay_StopsTheOperation()
        {
            CampaignState state = Prepared("alloy");
            string target = state.operation.address.designation;
            var destinations = new List<IGateDestination>();
            CampaignOperations.AddDestinations(state, destinations);
            Assert.AreEqual(target, destinations[0].Designation);
            Assert.AreEqual(MissionType.Sabotage, MissionAssignment.GetType(state, destinations[0]));
            StringAssert.Contains("8 j pour l'empêcher", CampaignOperations.FormatDestination(state, target));

            // Mission ratée : on peut réessayer.
            CampaignRules.ApplyMissionResult(state, new MissionReport { destination = target, missionType = MissionType.Sabotage }, 1, story: Story, discovery: Discovery);
            Assert.IsTrue(CampaignOperations.IsTarget(state, target));

            var report = new MissionReport { destination = target, missionType = MissionType.Sabotage, victory = true, endReason = MissionEndReason.ObjectiveDone };
            CampaignRules.ApplyMissionResult(state, report, 1, story: Story, discovery: Discovery);
            Assert.IsFalse(state.operation.Exists);
            Assert.IsFalse(CampaignOperations.IsTarget(state, target));
            Assert.AreEqual("Alliage de guerre", report.operationStopped);
            report.sentSoldierIds.Add(1);
            CampaignState elsewhere = NewState();
            CampaignRules.ApplyMissionResult(elsewhere, new MissionReport { destination = "G1A-001", missionType = MissionType.Sabotage, victory = true }, 1, story: Story);
            Assert.AreEqual(elsewhere.confidence + Rules.StoppedConfidence, state.confidence);
            StringAssert.Contains("Opération ennemie « Alliage de guerre » empêchée.", MissionReportText.FormatBody(state, report, null, null, null));
        }

        [Test]
        public void ActiveOperation_StrengthensTheEnemies_OfEveryMission()
        {
            var destination = new DiscoveredAddress { designation = "G9Z-111", description = "Forêt." };
            MissionPlan normal = MissionPlanner.CreateCampaignPlan(NewState(), null, destination, new Random(1));
            Assert.AreEqual(normal.enemyHealthBonus + 1, MissionPlanner.CreateCampaignPlan(Active("alloy"), null, destination, new Random(1)).enemyHealthBonus);
            Assert.AreEqual(normal.enemyAimBonus + 10, MissionPlanner.CreateCampaignPlan(Active("training"), null, destination, new Random(1)).enemyAimBonus);
            Assert.AreEqual(normal.threatLevel + 1, MissionPlanner.CreateCampaignPlan(Active("guard"), null, destination, new Random(1)).threatLevel);
        }

        [Test]
        public void ActiveOperation_ReducesFunding_AndTheReportSaysWhy()
        {
            var funding = new FundingRules(600000, 50, 10, -10, -3, 5000, 2, null);
            CampaignState normal = NewState();
            CampaignState state = Active("leak");
            normal.day = state.day = 5; // commencée le 6 janvier : le bilan de janvier tombe pendant l'opération
            CampaignFunding.EnsureFunding(normal, funding);
            CampaignFunding.EnsureFunding(state, funding);
            for (int day = 0; day < 28; day++)
            {
                Advance(normal, Day, funding);
                Advance(state, Day, funding);
            }
            FundingReport report = state.pendingReports.Last();
            Assert.AreEqual(normal.pendingReports.Last().funding * 75 / 100, report.funding);
            StringAssert.Contains("−25 % : opération ennemie « Fuites dans la presse »", CampaignFunding.FormatReport(report, null, 2));
            StringAssert.DoesNotContain("opération ennemie", CampaignFunding.FormatReport(normal.pendingReports.Last(), null, 2));
        }

        [Test]
        public void ActiveOperation_SpeedsUpTheInvasion_AndSlowsHealingAndDiscovery()
        {
            CampaignState state = Active("shipyard");
            for (int i = 0; i < 10 * Day; i++)
            {
                CampaignRules.AdvanceHours(state, 1, null, story: Story); // heure par heure, comme à la base
            }
            Assert.AreEqual(15 * Day, state.invasionPoints);

            var medical = MedicalRules.Default;
            CampaignState poisoned = Active("poison");
            CampaignState healthy = NewState();
            CampaignMedical.ApplyWound(healthy.soldiers[0], 2, medical, CampaignMedical.GetHealingSpeed(healthy));
            CampaignMedical.ApplyWound(poisoned.soldiers[0], 2, medical, CampaignMedical.GetHealingSpeed(poisoned));
            Assert.AreEqual(healthy.soldiers[0].woundPoints * 2, poisoned.soldiers[0].woundPoints);

            Assert.AreEqual(CampaignDiscovery.GetHoursPerAddress(healthy, Discovery) * 2, CampaignDiscovery.GetHoursPerAddress(Active("jamming"), Discovery));
        }

        [Test]
        public void ActiveOperation_ClosesTheTradePost_JamsTheProbe_AndThreatensExpeditions()
        {
            var destination = new DiscoveredAddress { designation = "G9Z-111", description = "Forêt." };
            var probe = new ProbeRules(20000, 2, null, null);
            Assert.AreEqual(ProbeCheck.Ok, CampaignProbe.Check(NewState(), destination, probe));
            Assert.AreEqual(ProbeCheck.Jammed, CampaignProbe.Check(Active("jamming"), destination, probe));

            CampaignState blocked = Active("blockade");
            blocked.trade = new TradeState { open = true };
            Assert.IsFalse(CampaignTrade.IsOpen(blocked));
            var template = new ExpeditionTemplate { risk = 10 };
            Assert.AreEqual(30, CampaignExpedition.GetRisk(blocked, template, new List<int>(), new ExpeditionRules()));
            CampaignOperations.Progress(blocked, Rules.DurationDays * Day, Story, Discovery, new Random(3));
            Assert.IsTrue(CampaignTrade.IsOpen(blocked));
            Assert.AreEqual(10, CampaignExpedition.GetRisk(blocked, template, new List<int>(), new ExpeditionRules()));
        }

        [Test]
        public void EveryOperation_HasAnEffect_AndTexts_AndSurvivesASave()
        {
            CollectionAssert.AllItemsAreUnique(Rules.Operations.Select(operation => operation.id));
            foreach (EnemyOperation operation in Rules.Operations)
            {
                Assert.IsNotEmpty(operation.text, operation.id);
                Assert.IsNotEmpty(CampaignOperations.FormatEffects(operation), operation.id);
                CampaignState state = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(Prepared(operation.id)));
                Assert.IsTrue(state.operation.IsPrepared);
                StoryNews news = state.storyNews.Last();
                Assert.AreEqual("L'ENNEMI PRÉPARE UNE OPÉRATION", StoryText.FormatNewsTitle(news, Story));
                string body = StoryText.FormatNewsBody(news, state, Story);
                StringAssert.Contains(operation.name, body);
                StringAssert.Contains(state.operation.address.designation, body);
                StringAssert.Contains(state.operation.address.designation, CampaignOperations.FormatProgressLine(state));
                state = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(Active(operation.id)));
                Assert.AreEqual(CampaignOperations.FormatEffects(operation), CampaignOperations.FormatEffects(CampaignOperations.GetEffects(state)));
                StringAssert.Contains("Personne n'a pu l'empêcher", StoryText.FormatNewsBody(state.storyNews.Last(), state, Story));
                StringAssert.Contains("encore 31 j", CampaignOperations.FormatProgressLine(state));
            }
            // Sauvegarde d'avant l'étape 67, et partie sans opération.
            Assert.IsFalse(JsonUtility.FromJson<CampaignState>("{}").operation.Exists);
            Assert.AreEqual(string.Empty, CampaignOperations.FormatProgressLine(NewState()));
            CampaignState off = NewState();
            CampaignRules.AdvanceHours(off, 200 * Day, null, discovery: Discovery, story: new StoryRules(null, 8, 12, 20, 1));
            Assert.IsFalse(off.operation.Exists);
        }
    }
}
