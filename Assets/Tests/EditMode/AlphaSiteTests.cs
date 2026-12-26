using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.AI;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Site Alpha (étape 123) : fondation, évacuation quand la base tombe, reconquête, et plan de la base occupée.</summary>
    public sealed class AlphaSiteTests
    {
        private AlphaSiteRules rules;
        private StoryRules story;
        private CampaignState state;

        [SetUp]
        public void CreateCampaign()
        {
            rules = new AlphaSiteRules { Recruitment = new RecruitmentRules(25000, 3 * BaseConstruction.HoursPerDay, 4, new[] { "Class_Soldat" }) };
            story = new StoryRules(null, 8, 12, 20, 1, string.Empty, null, null, new BaseAttackRules(), null, new ExpeditionRules()) { AlphaSite = rules };
            state = CampaignRules.CreateNew(500000, 2027, 1, 1, new List<(string, string)>
            {
                ("Alpha", "Class_Soldat"), ("Bravo", "Class_Scientifique"), ("Charlie", "Class_Jaffa"), ("Delta", "Class_Soldat"), ("Echo", "Class_Soldat")
            });
            state.storyInitialized = true;
            state.confidence = 60;
            state.naquadah = state.trinium = 10;
            state.expedition.open = true;
        }

        private MissionReport Finish(MissionType type, bool victory, params int[] dead)
        {
            var report = new MissionReport
            {
                victory = victory, missionType = type, destination = BaseDefenseDestination.BaseDesignation,
                endReason = victory ? MissionEndReason.ZoneSecured : MissionEndReason.SquadLost
            };
            report.sentSoldierIds.AddRange(state.soldiers.Where(soldier => soldier.IsAvailable).Select(soldier => soldier.id));
            report.deadSoldierIds.AddRange(dead);
            CampaignRules.ApplyMissionResult(state, report, 1, null, null, null, null, null, null, story);
            return report;
        }

        private void LoseTheBase(params int[] dead)
        {
            state.baseAttack.underAttack = true;
            Assert.AreSame(CampaignBaseAttack.Destination, CampaignBaseAttack.GetDestination(state));
            Finish(MissionType.BaseDefense, false, dead);
        }

        [Test]
        public void Site_IsPaid_ThenReadyAfterTheWorks()
        {
            state.expedition.open = false;
            Assert.AreEqual(AlphaSiteCheck.Closed, CampaignAlphaSite.Check(state, rules), "avec les expéditions");
            state.expedition.open = true;
            state.trinium = 7;
            Assert.AreEqual(AlphaSiteCheck.NotEnoughMaterials, CampaignAlphaSite.TryFound(state, rules));
            state.trinium = 10;
            Assert.AreEqual(AlphaSiteCheck.Ok, CampaignAlphaSite.TryFound(state, rules));
            Assert.AreEqual(380000, state.budget);
            Assert.AreEqual(6, state.naquadah);
            Assert.AreEqual(2, state.trinium);
            Assert.AreEqual(AlphaSiteCheck.InProgress, CampaignAlphaSite.TryFound(state, rules));
            StringAssert.Contains("Site Alpha", CampaignAlphaSite.FormatProgressLine(state));
            CampaignRules.AdvanceHours(state, rules.days * BaseConstruction.HoursPerDay - 1, null, story: story);
            Assert.IsFalse(CampaignAlphaSite.IsBuilt(state));
            CampaignRules.AdvanceHours(state, 1, null, story: story);
            Assert.IsTrue(CampaignAlphaSite.IsBuilt(state));
            StoryNews news = state.storyNews.Single(item => item.type == StoryNewsType.AlphaSite);
            Assert.AreEqual("LE SITE ALPHA EST PRÊT", StoryText.FormatNewsTitle(news, story));
            StringAssert.Contains("reprendre la base", StoryText.FormatNewsBody(news, state, story));
            Assert.AreEqual(string.Empty, CampaignAlphaSite.FormatProgressLine(state));
            Assert.AreEqual(AlphaSiteCheck.Built, CampaignAlphaSite.Check(state, rules));
            StringAssert.Contains("Site Alpha", StoryText.FormatNewsBody(new StoryNews { type = StoryNewsType.BaseAttack }, state, story));
        }

        [Test]
        public void BaseLost_WithoutTheSite_EndsTheCampaign()
        {
            LoseTheBase(1, 2, 3);
            Assert.IsTrue(state.campaignLost);
            Assert.AreEqual(CampaignLossReason.BaseLost, state.lossReason);
        }

        [Test]
        public void BaseLost_WithTheSite_CanBeRetaken()
        {
            state.alphaSite.built = true;
            LoseTheBase(1, 2, 3);
            Assert.IsFalse(state.campaignLost);
            Assert.IsTrue(CampaignAlphaSite.IsBaseLost(state));
            Assert.IsTrue(CampaignBaseAttack.IsUnderAttack(state), "le temps reste arrêté");
            Assert.AreEqual(4, state.soldiers.Count(soldier => soldier.IsAvailable), "deux survivants et deux volontaires");
            Assert.Less(state.confidence, 60 - rules.lossConfidence + 1);
            Assert.AreEqual(StoryNewsType.BaseFallen, state.storyNews.Last().type);
            StringAssert.Contains("<b>4</b>", StoryText.FormatNewsBody(state.storyNews.Last(), state, story));
            StringAssert.Contains("il faut la reprendre", CampaignBaseAttack.FormatProgressLine(state));

            var loaded = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.IsTrue(CampaignAlphaSite.IsBaseLost(loaded));
            IGateDestination destination = CampaignBaseAttack.GetDestination(loaded);
            Assert.AreEqual(MissionType.Recapture, MissionAssignment.GetType(loaded, destination));

            // Une première équipe échoue, il reste du monde : on peut recommencer.
            Finish(MissionType.Recapture, false, 4);
            Assert.IsTrue(CampaignAlphaSite.IsBaseLost(state));
            Assert.IsFalse(state.campaignLost);

            int confidence = state.confidence;
            long budget = state.budget;
            int day = state.day;
            MissionReport report = Finish(MissionType.Recapture, true);
            Assert.IsFalse(CampaignAlphaSite.IsBaseLost(state));
            Assert.IsFalse(CampaignBaseAttack.IsUnderAttack(state));
            Assert.AreEqual(budget - rules.repairCost, state.budget);
            Assert.Greater(state.confidence, confidence);
            Assert.AreEqual(day, state.day);
            StringAssert.Contains("La base est reprise", CampaignAlphaSite.FormatReport(report));
            Assert.AreEqual("La base est reprise", MissionEndText.GetSentence(report.missionType, report.endReason));
            Assert.IsTrue(CampaignAlphaSite.IsBuilt(state), "le site sert encore");
        }

        [Test]
        public void NobodyLeft_LosesTheCampaign()
        {
            state.alphaSite.built = true;
            LoseTheBase(1, 2, 3, 4, 5);
            Assert.AreEqual(4, state.soldiers.Count(soldier => soldier.IsAvailable), "les volontaires du site");
            Finish(MissionType.Recapture, false, state.soldiers.Where(soldier => soldier.IsAvailable).Select(soldier => soldier.id).ToArray());
            Assert.IsTrue(state.campaignLost);
            Assert.AreEqual(CampaignLossReason.BaseLost, state.lossReason);
            Assert.IsFalse(CampaignBaseAttack.IsUnderAttack(state));
        }

        [Test]
        public void Disabled_KeepsTheOldRule()
        {
            state.alphaSite.built = true;
            rules.enabled = false;
            Assert.AreEqual(AlphaSiteCheck.Closed, CampaignAlphaSite.Check(state, rules));
            LoseTheBase(1);
            Assert.IsTrue(state.campaignLost);
        }

        [Test]
        public void Plan_IsInsideTheBase_WithFewerEnemies_AndNoExtras()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            state.missionsWon = 9;
            state.alphaSite.built = state.alphaSite.baseLost = true;
            int level = CampaignRespite.GetMissionLevel(state, settings);
            for (int seed = 1; seed <= 20; seed++)
            {
                MissionPlan plan = MissionPlanner.CreateCampaignPlan(state, settings, CampaignBaseAttack.GetDestination(state), new Random(seed));
                Assert.AreEqual(MissionType.Recapture, plan.type);
                Assert.IsTrue(plan.IsInsideBase);
                Assert.AreEqual(TimeOfDay.Day, plan.timeOfDay);
                Assert.AreEqual(MissionCondition.None, plan.condition);
                Assert.AreEqual(0, plan.cannons);
                Assert.IsFalse(plan.rings || plan.lookout || plan.priest || plan.infested || plan.securityPost);
                Assert.LessOrEqual(plan.threatLevel, Mathf.Max(1, level));
            }
            Assert.IsTrue(MissionTypeRules.StartsConcealed(MissionType.Recapture));
            Assert.IsTrue(MissionTypeRules.StartsConcealed(MissionType.Elimination));
            Assert.IsFalse(MissionTypeRules.StartsConcealed(MissionType.BaseDefense));
            Assert.AreEqual(0, ReinforcementRules.GetWaveCount(MissionType.Recapture, 8));
            CollectionAssert.DoesNotContain(MissionTypeRules.All, MissionType.Recapture);
        }

        [Test]
        public void OccupiedBase_HidesItsEnemies_FromTheGate()
        {
            for (int seed = 1; seed <= 30; seed++)
            {
                int level = 1 + seed % 8;
                MapGenerationSettings settings = MissionMapRules.CreateSettings(new MapGenerationSettings(), MissionType.Recapture, seed, 4, level);
                MapLayout layout = BaseMapPlanner.GenerateOccupied(seed, 4, settings.EnemyGroups, settings.GroupBehaviors);
                string context = $"graine {seed}, niveau {level}";
                Assert.AreEqual(4, layout.SoldierStarts.Count, context);
                Assert.IsFalse(layout.HasObjective, context);
                Assert.AreEqual(settings.EnemyGroups.Sum(group => group.Length), layout.EnemyStarts.Count, context);
                foreach (SoldierStart start in layout.SoldierStarts)
                {
                    Assert.IsTrue(layout.DeploymentCells.Contains(new Vector2Int(start.X, start.Z)), context);
                    foreach (EnemyStart enemy in layout.EnemyStarts)
                    {
                        Assert.Greater(Vector2.Distance(new Vector2(start.X, start.Z), new Vector2(enemy.X, enemy.Z)), 5f, context + ", ennemi " + enemy.Letter);
                    }
                }
                MapLayout again = BaseMapPlanner.GenerateOccupied(seed, 4, settings.EnemyGroups, settings.GroupBehaviors);
                Assert.AreEqual(layout.ToText(), again.ToText(), context);
            }
        }
    }
}
