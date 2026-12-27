using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Skills;
using NUnit.Framework;
using UnityEditor;

namespace DoorToHeaven.Tests
{
    /// <summary>Réentraînement et tri des soldats (étape 148).</summary>
    public sealed class RetrainingTests
    {
        private CampaignSettings settings;
        private CampaignState state;
        private SoldierRecord soldier;

        [SetUp]
        public void SetUp()
        {
            CampaignSession.End();
            settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            state = CampaignRules.CreateNew(settings, new System.Random(3));
            state.facility.rooms.RemoveAll(room => room.type == RoomType.TrainingCenter);
            soldier = state.soldiers.First(record => record.classId == "Class_Soldat");
        }

        [TearDown]
        public void TearDown() => CampaignSession.End();

        private RetrainCheck Check() => CampaignRetraining.Check(state, soldier, settings.RetrainRules, settings.ProgressionRules, settings.TechnologyRules);

        private RetrainCheck Retrain()
        {
            return CampaignRetraining.TryRetrain(state, soldier, settings.RetrainRules, settings.ProgressionRules, settings.TechnologyRules, settings.MedicalRules.Fatigue);
        }

        private void Promote(int rank, bool firstChoice)
        {
            soldier.rank = rank;
            while (CampaignProgression.TryChooseSkill(soldier, firstChoice, settings.ProgressionRules))
            {
            }
            Assert.AreEqual(rank, soldier.skills.Count);
        }

        [Test]
        public void ItNeedsASkill_ARoom_MoneyAndTheSoldier()
        {
            Assert.AreEqual(RetrainCheck.NotOffered, Check(), "une recrue n'a rien à oublier");
            Promote(3, true);
            Assert.AreEqual(RetrainCheck.NoRoom, Check());
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.TrainingCenter, 2, 3, 1));
            long budget = state.budget;
            state.budget = settings.RetrainRules.Cost - 1;
            Assert.AreEqual(RetrainCheck.NotEnoughMoney, Check());
            state.budget = budget;
            foreach (SoldierStatus status in new[] { SoldierStatus.Wounded, SoldierStatus.Away })
            {
                soldier.status = status;
                Assert.AreEqual(RetrainCheck.NotAvailable, Check());
                Assert.AreEqual(RetrainCheck.NotAvailable, Retrain());
            }
            soldier.status = SoldierStatus.Dead;
            Assert.AreEqual(RetrainCheck.NotOffered, Check());
            Assert.AreEqual(3, soldier.skills.Count, "rien n'a changé");
            Assert.AreEqual(budget, state.budget);
        }

        [Test]
        public void HeForgetsEverything_ThenChoosesTheOtherSpecialization()
        {
            ProgressionRules rules = settings.ProgressionRules;
            IReadOnlyList<SkillTreeNode> tree = CampaignProgression.GetSkillTree(soldier, rules);
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.TrainingCenter, 2, 3, 1));
            Promote(rules.MaxRank, true);
            int branch = SkillTreeRules.GetSpecializationBranch(tree, soldier.skills);
            SkillTreeNode learned = tree.First(node => CampaignTactics.IsOffered(soldier, node, rules));
            state.tacticsPoints = CampaignTactics.GetCost(learned.rank);
            Assert.AreEqual(LearnCheck.Ok, CampaignTactics.TryLearn(state, soldier, learned.id, rules, settings.TechnologyRules));
            Assert.AreEqual(0, state.tacticsPoints);
            StringAssert.Contains($"ses {rules.MaxRank} compétences", CampaignRetraining.FormatDetails(soldier, Check(), settings.RetrainRules, rules));

            long budget = state.budget;
            int xp = soldier.xp;
            soldier.fatigueHours = 10;
            Assert.AreEqual(RetrainCheck.Ok, Retrain());
            Assert.AreEqual(budget - settings.RetrainRules.Cost, state.budget);
            Assert.AreEqual(CampaignTactics.GetCost(learned.rank), state.tacticsPoints, "points rendus");
            Assert.AreEqual(10 + settings.RetrainRules.RestDays * BaseConstruction.HoursPerDay, soldier.fatigueHours);
            Assert.IsEmpty(soldier.skills);
            Assert.IsEmpty(soldier.extraSkills);
            Assert.AreEqual((rules.MaxRank, xp), (soldier.rank, soldier.xp), "grade et expérience gardés");
            Assert.AreEqual(rules.MaxRank, CampaignProgression.GetPendingChoices(soldier));
            Assert.AreEqual(RetrainCheck.NotOffered, Check());

            Promote(rules.MaxRank, false);
            Assert.AreNotEqual(branch, SkillTreeRules.GetSpecializationBranch(tree, soldier.skills));
        }

        [Test]
        public void EachSort_KeepsEveryone_AndIsStable()
        {
            var list = new List<SoldierRecord>
            {
                new SoldierRecord { id = 1, classId = "b", rank = 1, fatigueHours = 50 },
                new SoldierRecord { id = 2, classId = "a", rank = 3, status = SoldierStatus.Wounded, woundPoints = 90 },
                new SoldierRecord { id = 3, classId = "b", rank = 3, status = SoldierStatus.Captured },
                new SoldierRecord { id = 4, classId = "a", rank = 0 },
                new SoldierRecord { id = 5, classId = "a", rank = 1, status = SoldierStatus.Wounded, woundPoints = 10 },
                new SoldierRecord { id = 6, classId = "b", rank = 1 }
            };
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 6 }, Ids(list, SoldierSort.Arrival));
            CollectionAssert.AreEqual(new[] { 2, 3, 1, 5, 6, 4 }, Ids(list, SoldierSort.Rank));
            CollectionAssert.AreEqual(new[] { 2, 5, 4, 3, 1, 6 }, Ids(list, SoldierSort.Class));
            CollectionAssert.AreEqual(new[] { 6, 4, 1, 5, 2, 3 }, Ids(list, SoldierSort.State), "reposés, blessés, prisonniers");
            Assert.AreEqual(1, list[0].id, "la liste de la campagne ne bouge pas");

            var seen = new HashSet<SoldierSort>();
            for (SoldierSort sort = SoldierSort.Arrival; seen.Add(sort); sort = SoldierSorting.GetNext(sort))
            {
                Assert.IsNotEmpty(SoldierSorting.GetName(sort));
            }
            Assert.AreEqual(4, seen.Count);
        }

        private static int[] Ids(List<SoldierRecord> list, SoldierSort sort) => SoldierSorting.Sort(list, sort).Select(soldier => soldier.id).ToArray();
    }
}
