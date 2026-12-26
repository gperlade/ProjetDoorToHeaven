using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Skills;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Gène des Anciens (étape 91) : qui le porte, éveil à l'infirmerie, niveaux, textes et données.</summary>
    public sealed class AncientTests
    {
        private const int Day = 24;
        private readonly List<UnityEngine.Object> created = new List<UnityEngine.Object>();
        private SkillData wave;
        private SkillData shield;

        [SetUp]
        public void SetUp()
        {
            wave = Power("Wave", SkillKind.AncientWave, 4, 0, 2);
            shield = Power("Shield", SkillKind.AncientShield, 2, 2, 4);
        }

        [TearDown]
        public void Cleanup()
        {
            created.ForEach(UnityEngine.Object.DestroyImmediate);
            created.Clear();
        }

        private SkillData Power(string id, SkillKind kind, int cooldown, int uses, int power)
        {
            var data = ScriptableObject.CreateInstance<SkillData>();
            data.name = id;
            data.Configure(id, kind, 1, cooldown, uses, power, 10f, "Effet de " + id + ".");
            created.Add(data);
            return data;
        }

        private AncientRules NewRules(int chance = 30) => new AncientRules { Powers = new[] { wave, shield }, CarrierChance = chance };

        private static StoryRules NewStory(AncientRules rules) => new StoryRules(null, 10, 12, 20, 1, ancients: rules);

        private static CampaignState NewState(int humans, bool unlocked = true)
        {
            var state = new CampaignState { budget = 100000, storyInitialized = true };
            for (int i = 0; i < humans; i++)
            {
                state.soldiers.Add(new SoldierRecord { id = i + 1, name = "Soldat " + (i + 1), classId = "Class_Soldat" });
            }
            state.bonuses.ancientGene = unlocked ? 1 : 0;
            return state;
        }

        [Test]
        public void Test_WaitsForTheResearch_ThenAlwaysFindsACarrier_ButNeverAJaffa()
        {
            StoryRules never = NewStory(NewRules(0));
            CampaignState state = NewState(3, false);
            state.soldiers.Add(new SoldierRecord { id = 9, name = "Rak'el", formerGod = "Montu" });
            CampaignAncients.Progress(state, never, new System.Random(1));
            Assert.AreEqual(AncientGeneStatus.Unknown, state.soldiers[0].gene, "la recherche n'est pas faite");

            state.bonuses.ancientGene = 1;
            CampaignAncients.Progress(state, never, new System.Random(1));
            Assert.AreEqual(1, state.soldiers.FindAll(soldier => soldier.gene == AncientGeneStatus.Carrier).Count, "au moins un porteur");
            Assert.AreEqual(AncientGeneStatus.Absent, state.soldiers[3].gene);
            Assert.AreEqual(1, state.storyNews.Count);
            string carrier = state.soldiers.Find(soldier => soldier.gene == AncientGeneStatus.Carrier).name;
            StringAssert.Contains($"<b>{carrier}</b> porte leur gène", StoryText.FormatNewsBody(state.storyNews[0], state, never));
            Assert.AreEqual("LE GÈNE DES ANCIENS", StoryText.FormatNewsTitle(state.storyNews[0], never));

            // Une recrue est testée à son arrivée ; sans le gène, personne n'en parle.
            state.soldiers.Add(new SoldierRecord { id = 10, name = "Recrue" });
            CampaignAncients.Progress(state, never, new System.Random(1));
            Assert.AreEqual(AncientGeneStatus.Absent, state.soldiers[4].gene);
            Assert.AreEqual(1, state.storyNews.Count);
            state.soldiers.Add(new SoldierRecord { id = 11, name = "Ada" });
            state.soldiers.Add(new SoldierRecord { id = 12, name = "Lou" });
            CampaignAncients.Progress(state, NewStory(NewRules(100)), new System.Random(1));
            StringAssert.Contains("<b>Ada et Lou</b> portent leur gène", StoryText.FormatNewsBody(state.storyNews[1], state, never));
        }

        [Test]
        public void ACampOfJaffas_IsTestedAgain_WhenAHumanArrives()
        {
            CampaignState state = NewState(0);
            state.soldiers.Add(new SoldierRecord { id = 1, name = "Rak'el", formerGod = "Montu" });
            StoryRules never = NewStory(NewRules(0));
            CampaignAncients.Progress(state, never, new System.Random(1));
            Assert.IsEmpty(state.storyNews);
            state.soldiers.Add(new SoldierRecord { id = 2, name = "Ada" });
            CampaignAncients.Progress(state, never, new System.Random(1));
            Assert.AreEqual(AncientGeneStatus.Carrier, state.soldiers[1].gene);
        }

        [Test]
        public void Awakening_IsPaidOnce_AndTakesEightDaysInABed()
        {
            AncientRules rules = NewRules();
            CampaignState state = NewState(1);
            SoldierRecord soldier = state.soldiers[0];
            Assert.AreEqual(AwakeningCheck.NotCarrier, CampaignAncients.Check(state, soldier, "Wave", rules));
            soldier.gene = AncientGeneStatus.Carrier;
            Assert.AreEqual(AwakeningCheck.UnknownPower, CampaignAncients.Check(state, soldier, "Autre", rules));
            state.budget = 29999;
            Assert.AreEqual(AwakeningCheck.NotEnoughBudget, CampaignAncients.TryAwaken(state, soldier, "Wave", rules, null));
            Assert.AreEqual(29999, state.budget);
            state.budget = 50000;
            soldier.status = SoldierStatus.Away;
            Assert.AreEqual(AwakeningCheck.Unavailable, CampaignAncients.Check(state, soldier, "Wave", rules));
            soldier.status = SoldierStatus.Active;
            StringAssert.Contains("à éveiller", CampaignAncients.FormatMark(soldier));

            Assert.AreEqual(AwakeningCheck.Ok, CampaignAncients.TryAwaken(state, soldier, "Wave", rules, null));
            Assert.AreEqual(20000, state.budget);
            Assert.IsFalse(soldier.IsAvailable);
            Assert.AreEqual(8 * Day, CampaignMedical.GetRemainingHours(soldier, true, null));
            StringAssert.StartsWith("éveil du gène — 8 j", CampaignMedical.FormatWound(soldier, true, null));
            Assert.IsEmpty(CampaignAncients.FormatMark(soldier));
            Assert.AreEqual(AwakeningCheck.AlreadyAwakened, CampaignAncients.TryAwaken(state, soldier, "Shield", rules, null));

            CampaignMedical.Progress(state, 16 * Day, null); // sans lit : deux fois plus long
            Assert.IsTrue(soldier.IsAvailable);
            Assert.IsFalse(soldier.awakening);
            Assert.AreSame(wave, CampaignAncients.GetPower(soldier, rules));
        }

        [Test]
        public void Power_GrowsEveryThreeMissions_UpToLevelThree()
        {
            AncientRules rules = NewRules();
            StoryRules story = NewStory(rules);
            CampaignState state = NewState(2);
            SoldierRecord soldier = state.soldiers[0];
            Assert.AreEqual(0, CampaignAncients.GetLevel(soldier, rules));
            soldier.gene = AncientGeneStatus.Carrier;
            soldier.ancientPower = "Wave";
            var report = new MissionReport { sentSoldierIds = new List<int> { 1, 2 } };
            var levels = new List<int>();
            for (int mission = 0; mission < 8; mission++)
            {
                CampaignAncients.ApplyMission(state, report, story);
                levels.Add(CampaignAncients.GetLevel(soldier, rules));
                Assert.AreEqual(mission == 2 || mission == 5, report.ancientNews.Length > 0, "mission " + (mission + 1));
            }
            CollectionAssert.AreEqual(new[] { 1, 1, 2, 2, 2, 3, 3, 3 }, levels);
            Assert.AreEqual(0, CampaignAncients.GetMissionsToNextLevel(soldier, rules));
            soldier.ancientMissions = 4;
            Assert.AreEqual(2, CampaignAncients.GetMissionsToNextLevel(soldier, rules));
            Assert.AreEqual("Wave, niveau 2 sur 3 (niveau suivant dans 2 missions)", CampaignAncients.FormatProgress(soldier, rules));

            var modifiers = new List<SkillModifier>();
            CampaignAncients.CollectModifiers(wave, 1, modifiers);
            Assert.IsEmpty(modifiers);
            CampaignAncients.CollectModifiers(wave, 3, modifiers);
            Assert.AreEqual(2, SkillTreeRules.SumForSkill(modifiers, PerkType.SkillPower, SkillKind.AncientWave));
            Assert.AreEqual(2, SkillTreeRules.SumForSkill(modifiers, PerkType.SkillCooldown, SkillKind.AncientWave));
            Assert.AreEqual("4 dégâts, portée 10 cases, repos 2 tours", SoldierSheetHud.FormatPowerStats(wave, 3));
            Assert.AreEqual("bouclier 5 points, portée 10 cases, 3 par mission, repos 2 tours", SoldierSheetHud.FormatPowerStats(shield, 2));
        }

        [Test]
        public void EnergyShield_CanBeGivenToASoldier_AndDoesNotAddUp()
        {
            var soldier = new GameObject("Soldat");
            created.Add(soldier);
            UnitEnergyShield bubble = UnitEnergyShield.GetOrAdd(soldier.transform);
            Assert.AreSame(bubble, UnitEnergyShield.GetOrAdd(soldier.transform));
            Assert.IsFalse(bubble.IsActive);
            bubble.Charge(4);
            Assert.AreEqual(3, bubble.Absorb(3));
            Assert.AreEqual(1, bubble.Current);
            bubble.Charge(4);
            Assert.AreEqual(4, bubble.Current);
            bubble.Charge(2);
            Assert.AreEqual(4, bubble.Current, "le meilleur des deux compte");
        }

        [Test]
        public void ThirdSlot_IsIndependent()
        {
            var soldier = new GameObject("Soldat");
            created.Add(soldier);
            UnitSkills skills = soldier.AddComponent<UnitSkills>();
            Assert.IsFalse(skills.HasAnySkill);
            skills.SetAncientSkill(wave);
            Assert.IsTrue(skills.HasAnySkill);
            Assert.AreEqual(UnitSkills.AncientSlot, skills.FindSlot(wave));
            skills.MarkUsed(UnitSkills.AncientSlot, 2);
            Assert.AreEqual(4, skills.GetRestTurnsLeft(UnitSkills.AncientSlot, 2));
            skills.Capture(out int[] turns, out int[] uses);
            Assert.AreEqual(3, turns.Length);
            skills.RestoreState(new[] { 1, 1 }, new[] { 0, 0 });
            Assert.IsTrue(skills.IsReady(UnitSkills.AncientSlot, 3), "une sauvegarde d'avant l'étape 91 n'a que deux emplacements");
            skills.RestoreState(turns, uses);
            Assert.IsFalse(skills.IsReady(UnitSkills.AncientSlot, 3));
            Assert.AreEqual("F", SkillHud.GetSlotKey(UnitSkills.AncientSlot));
            Assert.AreEqual("ONDE DE FORCE", TargetingHud.FormatAimTitle(AimPurpose.AncientWave));
            Assert.IsFalse(TargetIconsHud.ShowsHitChance(AimPurpose.AncientWave));
        }

        [Test]
        public void ActionBar_ShrinksOnlyWhenItIsTooWide()
        {
            Assert.AreEqual(1f, ActionBarFit.GetScale(800f, 900f));
            Assert.AreEqual(0.75f, ActionBarFit.GetScale(1200f, 900f));
            Assert.AreEqual(1f, ActionBarFit.GetScale(0f, 900f));
        }

        [Test]
        public void GameData_HasTheResearchAndThreePowers()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            AncientRules rules = settings.StoryRules.Ancients;
            Assert.IsNotNull(rules);
            CollectionAssert.AreEquivalent(new[] { SkillKind.AncientWave, SkillKind.AncientShield, SkillKind.AncientHealing },
                Array.ConvertAll(new List<SkillData>(rules.Powers).ToArray(), power => power.Kind));
            foreach (SkillData power in rules.Powers)
            {
                Assert.AreSame(power, rules.FindPower(power.name));
                Assert.IsNotEmpty(power.Description);
                Assert.Greater(power.Power, 0);
                Assert.Greater(power.RangeInCells, 0f);
                Assert.AreEqual(power.DisplayName, SkillTreeText.GetKindName(power.Kind));
            }
            ResearchData gene = settings.TechnologyRules.Find("Research_AncientGene");
            Assert.IsNotNull(gene);
            var state = new CampaignState();
            state.research.Add(new ResearchProgress { id = gene.Id, completed = true });
            CampaignResearch.RefreshBonuses(state, settings.TechnologyRules);
            Assert.IsTrue(CampaignAncients.IsUnlocked(state));
            StringAssert.Contains("gène des Anciens", ResearchText.FormatEffects(gene, settings.TechnologyRules));
        }
    }
}
