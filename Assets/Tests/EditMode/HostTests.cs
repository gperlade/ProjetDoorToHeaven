using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Skills;
using NUnit.Framework;
using UnityEditor;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Hôte de la Tok'ra (étape 162) : quand la proposition arrive, à qui, et ce qu'elle change.</summary>
    public sealed class HostTests
    {
        private static CampaignSettings Settings => AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");

        private static CampaignState NewState()
        {
            CampaignState state = CampaignRules.CreateNew(100000, 2027, 1, 1,
                new List<(string, string)> { ("Alpha", "Class_Soldat"), ("Bravo", "Class_Jaffa"), ("Charlie", "Class_Scientifique") });
            state.storyInitialized = true;
            state.confidence = 50;
            state.soldiers[0].missions = 4;
            state.soldiers[1].missions = 12;
            state.soldiers[1].formerGod = "Montu";
            state.soldiers[2].missions = 7;
            return state;
        }

        private static CampaignDecisionData Next(CampaignState state, StoryRules story, int days = 60)
        {
            for (int day = 0; day < days && CampaignDecisions.GetPending(state, story) == null; day++)
            {
                CampaignDecisions.Progress(state, 24, story, new Random(day));
            }
            return CampaignDecisions.GetPending(state, story);
        }

        [Test]
        public void TheOffer_NeedsTheAlliance_ThenPassesBeforeTheOthers()
        {
            StoryRules story = Settings.StoryRules;
            CampaignState state = NewState();
            state.day = 60;
            for (int i = 0; i < 6; i++)
            {
                Assert.AreNotEqual("Decision_Host", Next(state, story).name, "pas encore alliés");
                state.storyNews.Clear();
            }

            CampaignAlliances.AddPoints(state, AllyFaction.Tokra, 10, story, new Random(1));
            state.storyNews.Clear();
            Assert.AreEqual("Decision_Host", Next(state, story).name);
            Assert.AreEqual(state.soldiers[2].id, state.storyNews[0].soldierId, "le Terrien le plus aguerri : un Jaffa a déjà un symbiote");
            StringAssert.Contains("+2 PV, +1 PV par tour, insensible au Nish'ta, jamais secoué, sent les symbiotes cachés", StoryText.FormatNewsBody(state.storyNews[0], state, story));
        }

        [Test]
        public void Accepting_ChangesTheSoldier_ForTheWholeCampaign()
        {
            CampaignSettings settings = Settings;
            StoryRules story = settings.StoryRules;
            CampaignState state = NewState();
            SoldierRecord soldier = state.soldiers[2];
            state.storyNews.Add(new StoryNews { type = StoryNewsType.Decision, detail = "Decision_Host", soldierId = soldier.id });
            Assert.IsTrue(CampaignDecisions.Choose(state, 0, story, new Random(1)));
            Assert.IsTrue(CampaignHosts.IsHost(soldier));
            Assert.AreSame(soldier, CampaignHosts.Find(state));
            Assert.AreEqual(24 * 10, soldier.fatigueHours);
            Assert.AreEqual(47, state.confidence);
            StringAssert.Contains(soldier.symbiote, CampaignDecisions.FormatNewsBody(state.storyNews[0], state, story));

            var modifiers = new List<SkillModifier>();
            CampaignHosts.CollectModifiers(state.soldiers[0], modifiers);
            Assert.IsEmpty(modifiers);
            CampaignHosts.CollectModifiers(soldier, modifiers);
            Assert.AreEqual(2, SkillTreeRules.Sum(modifiers, PerkType.Health));
            Assert.AreEqual(1, SkillTreeRules.Sum(modifiers, PerkType.Regeneration));
            Assert.IsNull(DecisionSubjects.Find(state, DecisionSubject.Volunteer, new Random(1)), "un seul hôte par campagne");
            StringAssert.Contains(soldier.symbiote, CampaignHosts.FormatSheet(soldier));
            StringAssert.Contains("Hôte de la Tok'ra", CampaignEpilogue.FormatHonours(state, settings.ProgressionRules));
        }

        [Test]
        public void AHost_HealsFaster_AndRefusesTheSarcophagus()
        {
            MedicalRules medical = Settings.MedicalRules;
            CampaignState state = NewState();
            SoldierRecord human = state.soldiers[0];
            SoldierRecord host = state.soldiers[2];
            CampaignHosts.Join(host, new Random(1));
            CampaignMedical.ApplyWound(human, 4, medical);
            CampaignMedical.ApplyWound(host, 4, medical);
            Assert.AreEqual(human.woundPoints / 2, host.woundPoints);

            state.sarcophagus = new SarcophagusState { owned = true };
            Assert.AreEqual(SarcophagusCheck.Ok, CampaignSarcophagus.Check(state, human, medical));
            Assert.AreEqual(SarcophagusCheck.Refused, CampaignSarcophagus.TryUse(state, host, medical));
            StringAssert.Contains("refuse", CampaignSarcophagus.FormatButton(state, host, medical));
        }

        [Test]
        public void TheDeathOfTheHost_CostsAlliancePoints()
        {
            StoryRules story = Settings.StoryRules;
            CampaignState state = NewState();
            CampaignAlliances.AddPoints(state, AllyFaction.Tokra, 5, story, new Random(1));
            SoldierRecord host = state.soldiers[2];
            CampaignHosts.Join(host, new Random(1));
            var report = new MissionReport { victory = true };
            report.deadSoldierIds.Add(state.soldiers[0].id);
            Assert.AreEqual(0, CampaignHosts.GetLoss(state, report));
            report.deadSoldierIds.Add(host.id);
            CampaignAlliances.ApplyMission(state, report, story);
            Assert.AreEqual(3, CampaignAlliances.GetPoints(state, AllyFaction.Tokra));
        }
    }
}
