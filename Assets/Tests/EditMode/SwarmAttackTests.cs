using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Les Réplicateurs attaquent la base (étape 129) : ce qui les fait venir, l'alerte, les vagues, ce que le combat change.</summary>
    public sealed class SwarmAttackTests
    {
        private const int Day = BaseConstruction.HoursPerDay;

        private ReplicatorRules rules;
        private StoryRules story;
        private CampaignState state;

        [SetUp]
        public void CreateCampaign()
        {
            rules = new ReplicatorRules();
            story = new StoryRules(null, 8, 12, 20, 1, string.Empty, null, null, new BaseAttackRules { FirstDay = 0 }, alliances: new AllianceRules(), replicators: rules)
            {
                AlphaSite = new AlphaSiteRules()
            };
            state = CampaignRules.CreateNew(500000, 2027, 1, 1, new List<(string, string)>
            {
                ("Alpha", "Class_Soldat"), ("Bravo", "Class_Scientifique"), ("Charlie", "Class_Soldat"), ("Delta", "Class_Soldat")
            });
            state.storyInitialized = true;
            state.confidence = 60;
        }

        private void AbandonAWorld()
        {
            CampaignReplicators.Invade(state, rules, new DiscoveryRules(240, null), new Random(5));
            CampaignReplicators.Progress(state, rules.StayDays * Day, story, new DiscoveryRules(240, null), new Random(5));
        }

        private MissionReport Finish(MissionType type, bool victory)
        {
            var report = new MissionReport
            {
                victory = victory, missionType = type, destination = BaseDefenseDestination.BaseDesignation,
                endReason = victory ? MissionEndReason.ZoneSecured : MissionEndReason.SquadLost
            };
            report.sentSoldierIds.AddRange(state.soldiers.Select(soldier => soldier.id));
            CampaignRules.ApplyMissionResult(state, report, 1, null, null, null, null, null, null, story);
            return report;
        }

        /// <summary>Deux mondes abandonnés, puis le temps passe jusqu'à l'attaque.</summary>
        private void BeAttacked()
        {
            AbandonAWorld();
            AbandonAWorld();
            CampaignBaseAttack.Progress(state, 20 * Day, story, new Random(3));
            Assert.IsTrue(CampaignBaseAttack.IsUnderAttack(state) && CampaignBaseAttack.IsSwarm(state));
        }

        [Test]
        public void TheSecondAbandonedWorld_SendsTheSwarmToEarth_AndThePlayerIsWarnedBefore()
        {
            AbandonAWorld();
            Assert.IsFalse(state.replicators.seeksBase);
            CampaignBaseAttack.Progress(state, 5 * Day, story, new Random(3));
            Assert.IsFalse(CampaignBaseAttack.IsExpected(state), "un seul monde abandonné");
            StringAssert.DoesNotContain("adresse de la Terre", StoryText.FormatNewsBody(state.storyNews[1], state, story));

            CampaignReplicators.Invade(state, rules, new DiscoveryRules(240, null), new Random(6));
            Assert.IsTrue(CampaignReplicators.ThreatensBase(state, rules));
            StringAssert.Contains("le chemin de la Terre", StoryText.FormatNewsBody(state.storyNews.Last(), state, story));
            CampaignReplicators.Progress(state, rules.StayDays * Day, story, new DiscoveryRules(240, null), new Random(5));
            StringAssert.Contains("adresse de la Terre", StoryText.FormatNewsBody(state.storyNews.Last(), state, story));

            CampaignBaseAttack.Progress(state, 1, story, new Random(3));
            Assert.IsTrue(CampaignBaseAttack.IsExpected(state) && CampaignBaseAttack.IsSwarm(state));
            Assert.IsFalse(state.replicators.seeksBase, "ils ne viennent qu'une fois par monde abandonné");
            Assert.AreEqual(StoryNewsType.BaseWarning, state.storyNews.Last().type);
            StringAssert.Contains("Les Réplicateurs seront là", StoryText.FormatNewsBody(state.storyNews.Last(), state, story));
            StringAssert.Contains("Réplicateurs en route", CampaignBaseAttack.FormatProgressLine(state));

            var loaded = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            CampaignBaseAttack.Progress(loaded, 20 * Day, story, new Random(3));
            Assert.IsTrue(CampaignBaseAttack.IsUnderAttack(loaded) && CampaignBaseAttack.IsSwarm(loaded));
            Assert.AreEqual(0, loaded.baseAttack.attacks, "les attaques de Montu sont comptées à part");
            StringAssert.Contains("Les Réplicateurs arrivent", StoryText.FormatNewsBody(loaded.storyNews.Last(), loaded, story));
            StringAssert.DoesNotContain("Jaffa", StoryText.FormatNewsBody(loaded.storyNews.Last(), loaded, story));
        }

        [Test]
        public void MontuComesFirst_ThenTheSwarm()
        {
            state.invasionPoints = 5 * story.HoursPerSegment;
            state.replicators.seeksBase = true;
            state.replicators.swarm = 2;
            CampaignBaseAttack.Progress(state, 20 * Day, story, new Random(3));
            Assert.IsTrue(CampaignBaseAttack.IsUnderAttack(state));
            Assert.IsFalse(CampaignBaseAttack.IsSwarm(state));
            StringAssert.Contains("Jaffas de Montu", StoryText.FormatNewsBody(state.storyNews.Last(), state, story));
            Assert.IsFalse(MissionPlanner.CreateCampaignPlan(state, null, CampaignBaseAttack.GetDestination(state), new Random(1)).infested);
            MissionReport report = Finish(MissionType.BaseDefense, true);
            Assert.IsFalse(report.infested);
            Assert.AreEqual(2, state.replicators.swarm);

            CampaignBaseAttack.Progress(state, 1, story, new Random(3));
            Assert.IsTrue(CampaignBaseAttack.IsExpected(state) && CampaignBaseAttack.IsSwarm(state));
        }

        [Test]
        public void SetToZero_TheSwarmNeverComes()
        {
            rules.BaseSwarm = 0;
            AbandonAWorld();
            AbandonAWorld();
            Assert.AreEqual(2, state.replicators.swarm);
            Assert.IsFalse(CampaignReplicators.ThreatensBase(state, rules));
            CampaignBaseAttack.Progress(state, 20 * Day, story, new Random(3));
            Assert.IsFalse(CampaignBaseAttack.IsExpected(state) || CampaignBaseAttack.IsUnderAttack(state));
        }

        [Test]
        public void Repulsed_TheWholeSwarmIsGone_AndMontuDoesNotCare()
        {
            BeAttacked();
            state.invasionPoints = 3 * story.HoursPerSegment;
            MissionPlan plan = MissionPlanner.CreateCampaignPlan(state, null, CampaignBaseAttack.GetDestination(state), new Random(1));
            Assert.AreEqual(MissionType.BaseDefense, plan.type);
            Assert.IsTrue(plan.infested && plan.IsInsideBase);
            Assert.AreEqual(2, plan.swarm);

            int confidence = state.confidence;
            MissionReport report = Finish(MissionType.BaseDefense, true);
            Assert.IsTrue(report.infested);
            Assert.AreEqual(0, state.replicators.swarm);
            Assert.IsFalse(CampaignBaseAttack.IsSwarm(state) || CampaignBaseAttack.IsUnderAttack(state));
            Assert.Greater(state.confidence, confidence);
            Assert.AreEqual(3, CampaignStory.GetSegments(state, story), "la flotte de Montu n'a rien perdu");
            Assert.AreEqual(story.Alliances.worldCleansed, CampaignAlliances.GetPoints(state, AllyFaction.Asgard));
            StringAssert.Contains("L'essaim entier est détruit", CampaignReplicators.FormatReport(report));
        }

        [Test]
        public void Lost_TheBaseIsTheirs_UntilItIsRetaken()
        {
            BeAttacked();
            state.alphaSite.built = true;
            Finish(MissionType.BaseDefense, false);
            Assert.IsTrue(CampaignAlphaSite.IsBaseLost(state) && CampaignBaseAttack.IsSwarm(state));
            StringAssert.Contains("les Réplicateurs démontent la base", StoryText.FormatNewsBody(state.storyNews.Last(), state, story));
            MissionPlan plan = MissionPlanner.CreateCampaignPlan(state, null, CampaignBaseAttack.GetDestination(state), new Random(1));
            Assert.AreEqual(MissionType.Recapture, plan.type);
            Assert.IsTrue(plan.infested);
            MissionReport failed = Finish(MissionType.Recapture, false);
            StringAssert.DoesNotContain("Jaffas", CampaignAlphaSite.FormatReport(failed));
            Assert.IsTrue(CampaignBaseAttack.IsSwarm(state));

            Finish(MissionType.Recapture, true);
            Assert.IsFalse(CampaignAlphaSite.IsBaseLost(state) || CampaignBaseAttack.IsSwarm(state));
            Assert.AreEqual(0, state.replicators.swarm);
        }

        [Test]
        public void WithoutTheSite_TheLastPageNamesThem()
        {
            BeAttacked();
            Finish(MissionType.BaseDefense, false);
            Assert.IsTrue(state.campaignLost);
            StringAssert.Contains("Les Réplicateurs la démontent", CampaignBaseAttack.FormatDefeat(state));
        }

        [Test]
        public void TheWaves_EndWithTheMother_AndLettersNeverRunOut()
        {
            for (int level = 1; level <= 8; level++)
            {
                for (int swarm = 0; swarm <= InfestationRules.MaxSwarm; swarm++)
                {
                    int waves = BaseDefenseRules.GetWaveCount(level), total = 0, previous = 0;
                    for (int wave = 0; wave < waves; wave++)
                    {
                        List<string> keys = InfestationRules.CreateAssault(level, swarm, wave, waves, 4);
                        Assert.GreaterOrEqual(keys.Count, previous);
                        Assert.AreEqual(wave == waves - 1 ? 1 : 0, keys.Count(key => key == InfestationRules.MotherKey));
                        Assert.Less(InfestationRules.CreateAssault(level, swarm, wave, waves, 2).Count, keys.Count + 1);
                        previous = keys.Count;
                        total += keys.Count;
                    }
                    Assert.LessOrEqual(total, 26);
                }
            }
        }
    }
}
