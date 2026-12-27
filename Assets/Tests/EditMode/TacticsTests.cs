using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Skills;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Faits d'armes et points de tactique (étape 114) : décompte, retour de mission, compétences apprises en plus.</summary>
    public sealed class TacticsTests
    {
        private CampaignSettings settings;
        private CampaignState state;
        private SoldierRecord soldier;
        private List<SkillTreeNode> tree;

        [SetUp]
        public void SetUp()
        {
            CampaignSession.End();
            settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            state = CampaignRules.CreateNew(settings, new System.Random(3));
            state.facility.rooms.RemoveAll(room => room.type == RoomType.TrainingCenter);
            soldier = state.soldiers.First(record => record.classId == "Class_Soldat");
            tree = CampaignProgression.GetSkillTree(soldier, settings.ProgressionRules).ToList();
        }

        [TearDown]
        public void TearDown() => CampaignSession.End();

        [Test]
        public void EachFeat_IsWorthOnePoint()
        {
            Assert.AreEqual(255, FeatRules.All.Sum(feat => (int)feat), "aucun oublié");
            Assert.IsTrue(FeatRules.All.All(feat => FeatRules.GetName(feat).Length > 0));
            TacticalFeat feats = TacticalFeat.Flank | TacticalFeat.Ambush;
            Assert.AreEqual(2, FeatRules.Count(feats));
            Assert.AreEqual("Embuscade, Prise de flanc", FeatRules.FormatList(feats));
            Assert.AreEqual(TacticalFeat.Reaction, FeatRules.FromShot(null, true));
            Assert.AreEqual(TacticalFeat.None, FeatRules.FromShot(null, false));
        }

        [Test]
        public void Return_AddsTheCapture_AndTheUntouchedSquad()
        {
            var report = new MissionReport { victory = true, feats = TacticalFeat.Melee };
            report.sentSoldierIds.AddRange(new[] { 1, 2, 3 });
            report.soldierResults.AddRange(new[] { 1, 2, 3 }.Select(id => new SoldierMissionResult { soldierId = id }));
            report.capturedEnemies.Add(new EnemyPrisoner { typeKey = "jaffa", typeName = "Guerrier jaffa" });
            state.tacticsPoints = 4;
            CampaignTactics.ApplyMission(state, report);
            Assert.AreEqual(7, state.tacticsPoints);
            Assert.AreEqual("Faits d'armes : Corps à corps, Capture, Sans une égratignure (+3 points de tactique)", CampaignTactics.FormatReport(report));

            report.soldierResults[1].missingHealth = 1;
            Assert.IsFalse(CampaignTactics.IsUntouched(report));
            report.soldierResults[1].missingHealth = 0;
            report.sentSoldierIds.RemoveAt(0);
            Assert.IsFalse(CampaignTactics.IsUntouched(report), "trop peu de soldats");
            Assert.IsEmpty(CampaignTactics.FormatReport(new MissionReport()));
        }

        [Test]
        public void ASkillLeftAside_CanBeLearned()
        {
            ProgressionRules rules = settings.ProgressionRules;
            soldier.rank = 1;
            List<SkillTreeNode> first = tree.Where(node => node.rank == 1).ToList();
            Assert.AreEqual(LearnCheck.NotOffered, Check(first[1]), "il n'a pas encore choisi");
            Assert.IsTrue(CampaignProgression.TryChooseNode(soldier, first[0].id, rules));
            Assert.AreEqual(LearnCheck.NotOffered, Check(first[0]), "il l'a déjà");
            Assert.AreEqual(LearnCheck.NotOffered, Check(tree.First(node => node.rank == 2)), "grade pas encore atteint");
            Assert.AreEqual(LearnCheck.NoRoom, Check(first[1]));
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.TrainingCenter, 2, 3, 1));
            Assert.AreEqual(LearnCheck.NotEnoughPoints, Check(first[1]));
            state.tacticsPoints = 7;
            soldier.status = SoldierStatus.Away;
            Assert.AreEqual(LearnCheck.Away, Check(first[1]));
            soldier.status = SoldierStatus.Active;
            Assert.AreEqual(LearnCheck.Ok, CampaignTactics.TryLearn(state, soldier, first[1].id, rules, settings.TechnologyRules));
            Assert.AreEqual(1, state.tacticsPoints);
            Assert.AreEqual(LearnCheck.NotOffered, Check(first[1]));

            // Ses effets s'ajoutent, et sa prochaine promotion n'est pas dérangée.
            var known = new List<SkillTreeNode>();
            CampaignProgression.GetAcquiredNodes(soldier, rules, known);
            CollectionAssert.AreEquivalent(new[] { first[0].id, first[1].id }, known.Select(node => node.id));
            Assert.AreEqual(SkillNodeState.Acquired, CampaignProgression.GetNodeState(soldier, tree, first[1]));
            Assert.AreEqual(0, CampaignProgression.GetPendingChoices(soldier));
            soldier.rank = 2;
            Assert.AreEqual(1, CampaignProgression.GetPendingChoices(soldier));
            Assert.AreEqual(2, CampaignProgression.GetNextChoiceRank(soldier));
            SoldierRecord loaded = JsonUtility.FromJson<SoldierRecord>(JsonUtility.ToJson(soldier));
            CollectionAssert.AreEqual(soldier.extraSkills, loaded.extraSkills);
        }

        [Test]
        public void TheOtherSpecialization_StaysClosed()
        {
            ProgressionRules rules = settings.ProgressionRules;
            soldier.rank = rules.MaxRank;
            while (CampaignProgression.TryChooseSkill(soldier, true, rules))
            {
            }
            int branch = SkillTreeRules.GetSpecializationBranch(tree, soldier.skills);
            Assert.Greater(branch, 0);
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.TrainingCenter, 2, 3, 1));
            state.tacticsPoints = 100;
            foreach (SkillTreeNode node in tree)
            {
                bool other = node.branch != 0 && node.branch != branch;
                Assert.AreEqual(other || soldier.skills.Contains(node.id) ? LearnCheck.NotOffered : LearnCheck.Ok, Check(node), node.id);
            }
            Assert.AreEqual(6, CampaignTactics.GetCost(1));
            Assert.AreEqual(14, CampaignTactics.GetCost(5));
            Assert.IsTrue(CampaignTactics.ShouldRemind(state, rules, settings.TechnologyRules));
            state.tacticsPoints = 6;
            Assert.IsFalse(CampaignTactics.ShouldRemind(state, rules, settings.TechnologyRules), "le joueur économise peut-être");
        }

        private LearnCheck Check(SkillTreeNode node) => CampaignTactics.Check(state, soldier, node, settings.ProgressionRules, settings.TechnologyRules);
    }
}
