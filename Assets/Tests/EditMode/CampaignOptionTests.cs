using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Skills;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Options avancées d'une campagne (étape 113) : textes, effets, qualités des soldats, sauvegarde.</summary>
    public sealed class CampaignOptionTests
    {
        private CampaignSettings settings;

        [SetUp]
        public void SetUp()
        {
            CampaignSession.End();
            settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
        }

        [TearDown]
        public void TearDown() => CampaignSession.End();

        [Test]
        public void EveryOption_HasItsNameAndItsExplanation()
        {
            CampaignOption every = CampaignOption.None;
            foreach (CampaignOption option in CampaignOptionRules.All)
            {
                Assert.IsNotEmpty(CampaignOptionRules.GetName(option));
                Assert.Greater(CampaignOptionRules.GetDescription(option).Length, 20);
                every |= option;
            }
            Assert.AreEqual(63, (int)every, "aucune option oubliée");
            Assert.AreEqual(6, CampaignOptionRules.Count(every));
            Assert.AreEqual("Combats longs, Brouillard rouge", CampaignOptionRules.FormatList(CampaignOption.RedFog | CampaignOption.LongFights));
            Assert.AreEqual("1 option", CampaignOptionRules.FormatCount(CampaignOption.NoRescue));
            Assert.IsEmpty(CampaignOptionRules.FormatCount(CampaignOption.None));
        }

        [Test]
        public void Effects_OnlyWithTheirOption()
        {
            Assert.AreEqual(8, CampaignOptionRules.ScaleHealth(CampaignOption.LongFights, 5));
            Assert.AreEqual(5, CampaignOptionRules.ScaleHealth(CampaignOption.RedFog, 5));
            Assert.AreEqual(4, CampaignOptionRules.UnscaleWound(CampaignOption.LongFights, 6));
            Assert.AreEqual(1, CampaignOptionRules.UnscaleWound(CampaignOption.LongFights, 1));
            Assert.AreEqual(6, CampaignOptionRules.UnscaleWound(CampaignOption.None, 6));
            Assert.AreEqual(17, CampaignOptionRules.ScaleTurns(CampaignOption.LongTimers, 11));
            Assert.AreEqual(0, CampaignOptionRules.ScaleTurns(CampaignOption.LongTimers, 0), "pas de limite : toujours pas de limite");
            Assert.AreEqual(11, CampaignOptionRules.ScaleTurns(CampaignOption.LongFights, 11));
            int[] penalties = { 5, 4, 3, 2, 1 };
            CollectionAssert.AreEqual(new[] { 0, 5, 10, 15, 20 }, penalties.Select(current => CampaignOptionRules.GetWoundPenalty(CampaignOption.RedFog, current, 5)).ToArray());
            Assert.AreEqual(0, CampaignOptionRules.GetWoundPenalty(CampaignOption.None, 1, 5));
        }

        [Test]
        public void Talents_AreBalanced_AndFollowTheRecruit()
        {
            foreach (SoldierTalent talent in CampaignTalents.AllChoices)
            {
                Assert.LessOrEqual(Mathf.Abs(talent.aim / 5 + 2 * talent.health + talent.move), 1);
                Assert.IsNotEmpty(CampaignTalents.Format(talent));
            }
            CampaignState normal = CampaignRules.CreateNew(settings);
            Assert.IsFalse(normal.soldiers.Any(soldier => soldier.talent.drawn), "sans l'option, tous pareils");
            CampaignState state = CampaignRules.CreateNew(settings, new System.Random(4), CampaignDifficulty.Veteran, CampaignOption.UnequalSoldiers);
            Assert.IsTrue(state.soldiers.All(soldier => soldier.talent.drawn));
            Assert.IsTrue(state.candidates.All(candidate => candidate.talent.drawn), "connues avant de recruter");
            RecruitCandidate chosen = state.candidates[0];
            StringAssert.EndsWith(CampaignTalents.Format(chosen.talent), CampaignRecruitment.FormatCandidate(chosen, id => id));
            state.budget = 1000000;
            Assert.AreEqual(RecruitCheck.Ok, CampaignRecruitment.TryRecruit(state, 0, settings.RecruitmentRules, 50));
            CampaignRules.AdvanceHours(state, settings.RecruitmentRules.ArrivalHours + 1, null);
            SoldierRecord arrived = state.soldiers.Last();
            Assert.AreEqual(chosen.name, arrived.name);
            Assert.AreEqual(chosen.talent, arrived.talent);

            var modifiers = new List<SkillModifier>();
            CampaignTalents.CollectModifiers(new SoldierRecord { talent = new SoldierTalent { drawn = true, aim = 10, health = -1 } }, modifiers);
            Assert.AreEqual(2, modifiers.Count);
            Assert.AreEqual(-1, SkillTreeRules.Sum(modifiers, PerkType.Health));
            Assert.AreEqual("précision +10, 1 PV de moins, 1 case de plus", CampaignTalents.Format(new SoldierTalent { drawn = true, aim = 10, health = -1, move = 1 }));
        }

        [Test]
        public void SlowInvasion_StretchesThePreparations()
        {
            CampaignSession.Begin(CampaignRules.CreateNew(settings));
            int hours = settings.StoryRules.HoursPerSegment;
            CampaignSession.Begin(CampaignRules.CreateNew(settings, null, CampaignDifficulty.Veteran, CampaignOption.SlowInvasion));
            Assert.AreEqual(hours * 1.5f, settings.StoryRules.HoursPerSegment, 24f);
            CampaignSession.End();
            Assert.AreEqual(hours, settings.StoryRules.HoursPerSegment);
        }

        [Test]
        public void Options_AreSaved_AndWritten()
        {
            CampaignState state = CampaignRules.CreateNew(settings, null, CampaignDifficulty.Legend, CampaignOption.LongTimers | CampaignOption.NoRescue);
            state = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.AreEqual(CampaignOption.LongTimers | CampaignOption.NoRescue, state.options);
            Assert.AreEqual(CampaignOption.None, JsonUtility.FromJson<CampaignState>("{\"budget\":5}").options, "ancienne sauvegarde");
            var header = new SaveHeader();
            SavePolicy.FillHeader(header, state);
            StringAssert.Contains("Légende · 2 options", SavePolicy.FormatSummary(header));
            StringAssert.Contains("(2 options)", PauseMenuHud.FormatInfo(state, false, false));
            StringAssert.Contains("Options : Chronos allongés, Mort immédiate", CampaignEpilogue.FormatCampaign(state, key => key));
            Assert.AreEqual(state.options, MissionPlanner.CreateCampaignPlan(state, settings, null, new System.Random(1)).options);
        }
    }
}
