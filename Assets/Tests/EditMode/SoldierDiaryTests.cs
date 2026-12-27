using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Parcours et biographie des soldats (étape 166).</summary>
    public sealed class SoldierDiaryTests
    {
        private static CampaignSettings Settings => AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");

        private static CampaignState NewState(int soldiers = 2)
        {
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1, budget = 1000000, confidence = 50 };
            string[] names = { "Lena Weber", "Lucas Moreau", "Omar Khalil" };
            for (int i = 0; i < soldiers; i++)
            {
                CampaignRules.AddSoldier(state, names[i], "Class_Soldat", "France");
            }
            return state;
        }

        private static MissionReport Report(params int[] sent)
        {
            var report = new MissionReport { victory = true, destination = "G5X-204", missionType = MissionType.Elimination };
            report.sentSoldierIds.AddRange(sent);
            foreach (int id in sent)
            {
                report.soldierResults.Add(new SoldierMissionResult { soldierId = id, maxHealth = 8 });
            }
            return report;
        }

        private static List<SoldierEventType> Types(CampaignState state, int id) => state.FindSoldier(id).diary.events.Select(entry => entry.type).ToList();

        private static string Text(CampaignState state, int id) => SoldierDiaries.Format(state, state.FindSoldier(id), Settings.ProgressionRules);

        [Test]
        public void ARecruit_ArrivesThenLeavesForTheFirstMission()
        {
            CampaignState state = NewState();
            CampaignRules.ApplyMissionResult(state, Report(1), 0);
            CollectionAssert.AreEqual(new[] { SoldierEventType.Joined, SoldierEventType.FirstMission }, Types(state, 1));
            CollectionAssert.AreEqual(new[] { SoldierEventType.Joined }, Types(state, 2), "resté à la base");
            StringAssert.Contains("1 janvier 2027</color> — Première mission, sur G5X-204", Text(state, 1));
            CampaignRules.ApplyMissionResult(state, Report(1), 0);
            Assert.AreEqual(2, Types(state, 1).Count, "la deuxième mission n'est pas un moment à part");
        }

        [Test]
        public void AWound_IsWrittenOnce_WithItsPlace()
        {
            CampaignState state = NewState();
            MissionReport report = Report(1);
            report.soldierResults[0].missingHealth = 6;
            CampaignRules.ApplyMissionResult(state, report, 0, medical: Settings.MedicalRules);
            Assert.AreEqual(SoldierStatus.Wounded, state.FindSoldier(1).status);
            Assert.AreEqual(1, Types(state, 1).Count(type => type == SoldierEventType.Wounded));
            StringAssert.Contains("Blessure, sur G5X-204", Text(state, 1));
            CampaignRules.AdvanceHours(state, 24, null, medical: Settings.MedicalRules);
            Assert.AreEqual(1, Types(state, 1).Count(type => type == SoldierEventType.Wounded));
        }

        [Test]
        public void ADeath_IsTheLastLine_AndTheFriendRemembers()
        {
            CampaignState state = NewState();
            state.bonds = new List<SoldierBond> { new SoldierBond { first = 1, second = 2, points = 50, paired = true } };
            SoldierDiaries.Update(state);
            state.bonds.Clear();
            SoldierDiaries.Update(state);
            state.bonds.Add(new SoldierBond { first = 1, second = 2, points = 50, paired = true });
            SoldierDiaries.Update(state);
            StringAssert.Contains("Binôme avec Lucas Moreau", Text(state, 1));

            MissionReport report = Report(1, 2);
            report.deadSoldierIds.Add(2);
            CampaignRules.ApplyMissionResult(state, report, 2);
            Assert.AreEqual(SoldierEventType.Died, Types(state, 2).Last());
            StringAssert.Contains("Mort au combat, sur G5X-204, dès la première mission", Text(state, 2));
            StringAssert.Contains("Perte de son binôme, Lucas Moreau", Text(state, 1));
            Assert.AreEqual(1, Types(state, 1).Count(type => type == SoldierEventType.PartnerLost));
        }

        [Test]
        public void ACareer_WritesEveryMoment()
        {
            CampaignState state = NewState();
            SoldierDiaries.Update(state);
            SoldierRecord soldier = state.FindSoldier(1);
            soldier.missions = 4;
            soldier.kills = 27;
            soldier.rank = 2;
            soldier.nickname = "Faucon";
            soldier.trauma = (SoldierTrauma)1;
            soldier.ancientPower = "Power";
            soldier.symbiote = "Selmar";
            soldier.medals.Add(new SoldierMedal { type = MedalType.BronzeStar });
            SoldierDiaries.Update(state);
            soldier.trauma = SoldierTrauma.None;
            soldier.hardened = true;
            soldier.status = SoldierStatus.Captured;
            SoldierDiaries.Update(state);
            soldier.status = SoldierStatus.Active;
            SoldierDiaries.Update(state);
            CollectionAssert.AreEqual(new[]
            {
                SoldierEventType.Joined, SoldierEventType.FirstMission, SoldierEventType.Kills, SoldierEventType.Kills, SoldierEventType.Promotion,
                SoldierEventType.Medal, SoldierEventType.Trauma, SoldierEventType.AncientPower, SoldierEventType.Host, SoldierEventType.Nickname,
                SoldierEventType.Captured, SoldierEventType.Overcome, SoldierEventType.Freed
            }, Types(state, 1));
            string text = Text(state, 1);
            foreach (string expected in new[] { "10e ennemi éliminé", "25e ennemi éliminé", "Étoile de bronze", "« Faucon »", "Selmar", "Retour de captivité" })
            {
                StringAssert.Contains(expected, text);
            }
            foreach (string line in text.Split('\n'))
            {
                Assert.IsFalse(line.EndsWith("— "), "ligne vide : " + line);
            }
        }

        [Test]
        public void ADisappearance_IsNotADeathInCombat()
        {
            CampaignState state = NewState();
            SoldierRecord soldier = state.FindSoldier(1);
            soldier.status = SoldierStatus.Captured;
            SoldierDiaries.Update(state);
            soldier.status = SoldierStatus.Dead;
            soldier.lostInCaptivity = true;
            SoldierDiaries.Update(state);
            Assert.AreEqual(SoldierEventType.Lost, Types(state, 1).Last());
        }

        [Test]
        public void AnOlderSave_StartsTodayWithoutInventingAnything()
        {
            CampaignState state = NewState();
            SoldierRecord soldier = state.FindSoldier(1);
            soldier.missions = 9;
            soldier.kills = 30;
            soldier.rank = 3;
            soldier.diary = null;
            SoldierDiaries.Update(state);
            Assert.IsEmpty(soldier.diary.events);
            StringAssert.Contains("Rien de noté", Text(state, 1));
        }

        [Test]
        public void ALongCareer_KeepsItsBeginningAndItsEnd()
        {
            CampaignState state = NewState();
            SoldierDiaries.Update(state);
            SoldierRecord soldier = state.FindSoldier(1);
            for (int i = 1; i < 60; i++)
            {
                soldier.diary.events.Add(new SoldierEvent { type = SoldierEventType.Wounded, day = i, place = "sur G1A-" + (100 + i) });
            }
            string[] lines = Text(state, 1).Split('\n');
            Assert.AreEqual(SoldierDiaries.MaxLines, lines.Length);
            StringAssert.Contains("Arrivée à la base", lines[0]);
            StringAssert.Contains("autres moments", lines[4]);
            StringAssert.Contains("G1A-159", lines.Last());
        }

        [Test]
        public void TheDiary_IsSaved()
        {
            CampaignState state = NewState();
            CampaignRules.ApplyMissionResult(state, Report(1), 0);
            CampaignState loaded = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.AreEqual(Text(state, 1), Text(loaded, 1));
            SoldierDiaries.Update(loaded);
            Assert.AreEqual(2, Types(loaded, 1).Count, "rien n'est écrit deux fois");
        }

        [Test]
        public void TheBiography_StaysTheSame_EvenRenamed()
        {
            CampaignState state = NewState();
            SoldierDiaries.Update(state);
            SoldierRecord soldier = state.FindSoldier(1);
            string before = SoldierBiography.Format(soldier);
            soldier.name = "Quelqu'un d'autre";
            Assert.AreEqual(before, SoldierBiography.Format(soldier));
            StringAssert.Contains(", en France.", before);
            Assert.AreNotEqual(before, SoldierBiography.Format(state.FindSoldier(2)));
        }

        [Test]
        public void EveryNationality_HasItsTowns_AndAJaffaHisGod()
        {
            var random = new System.Random(5);
            for (int i = 0; i < 400; i++)
            {
                string country = SoldierNames.RandomCountry(random);
                Assert.IsTrue(SoldierBiography.Knows(country), country);
            }
            var jaffa = new SoldierRecord { id = 3, name = "Kel'dan", classId = "Class_Jaffa", formerGod = "Sobek" };
            StringAssert.StartsWith("A servi Sobek pendant ", SoldierBiography.Format(jaffa));
        }
    }
}
