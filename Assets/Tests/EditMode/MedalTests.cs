using System;
using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Skills;
using NUnit.Framework;

namespace DoorToHeaven.Tests
{
    /// <summary>Décorations (étape 144) : qui en mérite une, le choix du commandant, les effets et les textes.</summary>
    public sealed class MedalTests
    {
        private static readonly MedalRules Rules = new MedalRules();

        private static CampaignState NewState(int soldiers = 4)
        {
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1, budget = 100000 };
            for (int i = 0; i < soldiers; i++)
            {
                state.soldiers.Add(new SoldierRecord { id = i + 1, name = "Essai " + (i + 1), classId = "Class_Soldat", missions = 1 });
            }
            return state;
        }

        private static MissionReport NewReport(params SoldierMissionResult[] results)
        {
            return new MissionReport { victory = true, soldierResults = results.ToList(), sentSoldierIds = results.Select(result => result.soldierId).ToList() };
        }

        private static SoldierMissionResult Result(int id, int kills = 0, int missing = 0, bool downed = false, bool saved = false, bool champion = false)
        {
            return new SoldierMissionResult
            {
                soldierId = id, maxHealth = 6, missingHealth = missing, kills = kills, downed = downed, savedComrade = saved, defeatedChampion = champion
            };
        }

        private static MedalType Choose(CampaignState state, SoldierMissionResult result) => CampaignMedals.Choose(state.FindSoldier(result.soldierId), NewReport(result), Rules);

        [Test]
        public void EachFeat_IsWorthItsMedal()
        {
            CampaignState state = NewState();
            Assert.AreEqual(MedalType.None, Choose(state, Result(1, 2, 2)), "deux ennemis, une égratignure");
            Assert.AreEqual(MedalType.BronzeStar, Choose(state, Result(1, 3)));
            Assert.AreEqual(MedalType.PurpleHeart, Choose(state, Result(1, 0, 3)), "la moitié de ses points de vie");
            Assert.AreEqual(MedalType.PurpleHeart, Choose(state, Result(1, 0, 6, true)), "revenu à terre");
            Assert.AreEqual(MedalType.SilverStar, Choose(state, Result(1, 3, 3, false, true)), "la plus rare de celles qu'il mérite");
            Assert.AreEqual(MedalType.AirForceCross, Choose(state, Result(1, 1, 0, false, true, true)));
            state.soldiers[0].missions = 10;
            Assert.AreEqual(MedalType.Air, Choose(state, Result(1)));
            Assert.AreEqual(MedalType.BronzeStar, Choose(state, Result(1, 4)));
        }

        [Test]
        public void ASoldier_NeverGetsTheSameTwice_NorMoreThanThree()
        {
            CampaignState state = NewState();
            SoldierRecord soldier = state.soldiers[0];
            soldier.medals.Add(new SoldierMedal { type = MedalType.BronzeStar });
            Assert.AreEqual(MedalType.None, Choose(state, Result(1, 5)));
            Assert.AreEqual(MedalType.PurpleHeart, Choose(state, Result(1, 5, 4)), "la suivante, s'il la mérite aussi");
            soldier.medals.Add(new SoldierMedal { type = MedalType.PurpleHeart });
            soldier.medals.Add(new SoldierMedal { type = MedalType.Air });
            Assert.AreEqual(MedalType.None, Choose(state, Result(1, 5, 4, true, true, true)));
        }

        [Test]
        public void TheMedalOfHonor_NeedsAVictory_WithHalfOfTheSquadDown()
        {
            CampaignState state = NewState();
            MissionReport report = NewReport(Result(1, 1), Result(2, 0, 6, true), Result(3), Result(4));
            Assert.AreNotEqual(MedalType.Honor, CampaignMedals.Choose(state.soldiers[0], report, Rules), "un sur quatre");
            report.deadSoldierIds.Add(3);
            Assert.AreEqual(MedalType.Honor, CampaignMedals.Choose(state.soldiers[0], report, Rules));
            Assert.AreNotEqual(MedalType.Honor, CampaignMedals.Choose(state.soldiers[3], report, Rules), "il n'a vaincu personne");
            Assert.AreNotEqual(MedalType.Honor, CampaignMedals.Choose(state.soldiers[1], report, Rules), "il était à terre");
            report.victory = false;
            Assert.AreEqual(MedalType.None, CampaignMedals.Choose(state.soldiers[0], report, Rules));
        }

        [Test]
        public void AMission_AnnouncesTheRarest_AndTheCommanderChooses()
        {
            CampaignState state = NewState();
            MissionReport report = NewReport(Result(1, 0, 3), Result(2, 3), Result(3, 1, 0, false, true), Result(4));
            CampaignMedals.ApplyMission(state, report, Rules);
            Assert.AreEqual(2, state.storyNews.Count, "deux au plus par mission");
            StringAssert.Contains("Décorations : Essai 3, ", report.medalNews.Replace(state.soldiers[2].ShortName, "Essai 3"));
            StringAssert.Contains("Étoile de bronze", report.medalNews);
            StringAssert.DoesNotContain("Cœur violet", report.medalNews);
            Assert.IsEmpty(state.soldiers[2].medals, "rien avant le choix");

            Assert.IsTrue(CampaignMedals.IsDecision(state));
            Assert.AreEqual("ESPRIT CLAIR", CampaignMedals.GetButton(state, 0));
            Assert.AreEqual("DÉCORATION", StoryText.FormatNewsTitle(state.storyNews[0], null));
            string body = StoryText.FormatNewsBody(state.storyNews[0], state, null);
            StringAssert.Contains("Étoile d'argent", body);
            StringAssert.Contains(state.soldiers[2].FullName, body);
            Assert.IsFalse(CampaignMedals.Decide(state, 2), "deux choix seulement");
            Assert.IsTrue(CampaignMedals.Decide(state, 1));
            Assert.AreEqual(1, state.soldiers[2].medals.Single().choice);
            Assert.IsTrue(CampaignMedals.Decide(state, 0));
            Assert.IsEmpty(state.storyNews);
            Assert.IsFalse(CampaignMedals.IsDecision(state));

            var modifiers = new List<SkillModifier>();
            CampaignMedals.CollectModifiers(state.soldiers[2], modifiers);
            Assert.AreEqual(5, SkillTreeRules.Sum(modifiers, PerkType.Defense));
            StringAssert.Contains("5 % plus dur à toucher", CampaignMedals.FormatSheet(state.soldiers[2]));
            StringAssert.Contains("1 décoration<", CampaignMedals.FormatMark(state.soldiers[2]));
            Assert.IsEmpty(CampaignMedals.FormatMark(state.soldiers[3]));
        }

        [Test]
        public void TheDead_ReceiveTheirsAtOnce_AndTheMemorialRemembers()
        {
            CampaignState state = NewState();
            SoldierRecord fallen = state.soldiers[0];
            fallen.status = SoldierStatus.Dead;
            MissionReport report = NewReport(Result(1, 4), Result(2));
            report.deadSoldierIds.Add(1);
            CampaignMedals.ApplyMission(state, report, Rules);
            Assert.IsEmpty(state.storyNews, "aucun choix à faire");
            Assert.IsTrue(fallen.medals.Single().posthumous);
            StringAssert.Contains("à titre posthume", report.medalNews);
            StringAssert.Contains("Étoile de bronze", CampaignEpilogue.FormatMemorial(state, ProgressionRules.CreateDefault()));
            StringAssert.Contains("Le plus décoré", CampaignEpilogue.FormatHonours(state, ProgressionRules.CreateDefault()));
        }

        [Test]
        public void NoRules_OrZeroPerMission_MeansNoMedal()
        {
            CampaignState state = NewState();
            CampaignMedals.ApplyMission(state, NewReport(Result(1, 5)), null);
            CampaignMedals.ApplyMission(state, NewReport(Result(1, 5)), new MedalRules { PerMission = 0 });
            Assert.IsEmpty(state.storyNews);
        }

        [Test]
        public void ASoldierLostBeforeTheCeremony_BlocksNothing()
        {
            CampaignState state = NewState();
            CampaignMedals.Announce(state, state.soldiers[0], MedalType.Air);
            state.soldiers.RemoveAt(0);
            Assert.IsFalse(CampaignMedals.IsDecision(state));
            StringAssert.Contains("n'est plus là", StoryText.FormatNewsBody(state.storyNews[0], state, null));
        }

        [Test]
        public void EveryMedal_HasTwoEffects_AndTextsThatFit()
        {
            Assert.AreEqual(Enum.GetValues(typeof(MedalType)).Length - 1, CampaignMedals.ByRarity.Length);
            foreach (MedalType type in CampaignMedals.ByRarity)
            {
                Assert.IsNotEmpty(CampaignMedals.GetName(type));
                Assert.IsNotEmpty(CampaignMedals.GetReason(type));
                CampaignMedals.Effect[] effects = CampaignMedals.GetEffects(type);
                Assert.AreEqual(2, effects.Length, type.ToString());
                foreach (CampaignMedals.Effect effect in effects)
                {
                    Assert.LessOrEqual(effect.Button.Length, 22, effect.Button);
                    Assert.IsNotEmpty(effect.Modifiers);
                }
            }
        }
    }
}
