using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Surnoms, historique des missions et mémorial (étape 61).</summary>
    public sealed class HistoryTests
    {
        private static readonly ProgressionRules Progression = ProgressionRules.CreateDefault();

        private static CampaignState NewState()
        {
            return CampaignRules.CreateNew(500000, 2027, 1, 1, new List<(string, string)>
            {
                ("Ren Nakamura", "Class_Soldat"), ("Lena Weber", "Class_Scientifique"), ("Kel'dan", "Class_Jaffa")
            });
        }

        private static MissionReport CreateReport(bool victory, int kills = 0, params int[] dead)
        {
            var report = new MissionReport { victory = victory, turns = 8, destination = "G3X-219", missionType = MissionType.Rescue };
            report.sentSoldierIds.AddRange(new[] { 1, 2 });
            report.deadSoldierIds.AddRange(dead);
            report.soldierResults.Add(new SoldierMissionResult { soldierId = 1, kills = kills });
            report.soldierResults.Add(new SoldierMissionResult { soldierId = 2 });
            return report;
        }

        [Test]
        public void Nickname_IsShownInsideTheName_AndTypedBetweenQuotes()
        {
            Assert.AreEqual("Ren « Faucon » Nakamura", SoldierNicknames.Format("Ren Nakamura", "Faucon"));
            Assert.AreEqual("Kel'dan « Lame »", SoldierNicknames.Format("Kel'dan", "Lame"));
            Assert.AreEqual("Kel'dan", SoldierNicknames.Format("Kel'dan", string.Empty));

            foreach (string typed in new[] { "Ren \"Faucon\" Nakamura", " Ren «Faucon»  Nakamura", "Ren “ Faucon ” Nakamura" })
            {
                SoldierNicknames.Split(typed, out string name, out string nickname);
                Assert.AreEqual("Ren Nakamura", name, typed);
                Assert.AreEqual("Faucon", nickname, typed);
            }
            string text = SoldierNicknames.FormatForInput("Kel'dan", "Vieux Sage");
            SoldierNicknames.Split(text, out string jaffa, out string jaffaNickname);
            Assert.AreEqual("Kel'dan", jaffa);
            Assert.AreEqual("Vieux Sage", jaffaNickname);

            SoldierNicknames.Split("<b>Ren</b> \"Nakamura", out string odd, out string none);
            Assert.AreEqual("bRen/b Nakamura", odd, "ni mise en forme, ni guillemet seul");
            Assert.IsEmpty(none);
        }

        [Test]
        public void Rename_ChangesOrRemovesTheNickname()
        {
            CampaignState state = NewState();
            SoldierRecord soldier = state.soldiers[0];
            Assert.IsTrue(CampaignRecruitment.TryRename(state, 1, "Ren \"Un surnom vraiment trop long\" Nakamura"));
            Assert.AreEqual("Ren Nakamura", soldier.name);
            Assert.LessOrEqual(soldier.nickname.Length, SoldierNicknames.MaxLength);
            Assert.IsFalse(CampaignRecruitment.TryRename(state, 1, "\"Faucon\""), "il faut un nom");

            Assert.IsTrue(CampaignRecruitment.TryRename(state, 1, "Ren Nakamura"));
            Assert.IsEmpty(soldier.nickname);
            soldier.rank = SoldierNicknames.EarnRank;
            SoldierNicknames.GiveEarned(state, new Random(1));
            Assert.IsEmpty(soldier.nickname, "un surnom enlevé par le joueur ne revient pas");
        }

        [Test]
        public void Nickname_IsEarnedAtSergeant_OnceAndNeverTwiceTheSame()
        {
            CampaignState state = NewState();
            state.soldiers[1].xp = Progression.Thresholds[SoldierNicknames.EarnRank - 1] - 1;
            MissionReport report = CreateReport(true);
            CampaignRules.ApplyMissionResult(state, report, 1, progression: Progression);
            SoldierRecord promoted = state.soldiers[1];
            Assert.AreEqual(SoldierNicknames.EarnRank, promoted.rank);
            Assert.IsNotEmpty(promoted.nickname);
            Assert.AreEqual(promoted.nickname, report.FindResult(2).nickname);
            Assert.IsEmpty(state.soldiers[0].nickname);
            StringAssert.Contains($"surnom gagné : « {promoted.nickname} »", MissionReportText.FormatSoldier(state, report, 2, MedicalRules.Default, 2, Progression));
            Assert.AreEqual($"Équipe : Rec Ren Nakamura, Sgt « {promoted.nickname} »", BaseScreenView.FormatSquad(state, new[] { 1, 2 }, Progression));

            string first = promoted.nickname;
            CampaignRules.ApplyMissionResult(state, CreateReport(true), 1, progression: Progression);
            Assert.AreEqual(first, promoted.nickname);

            // Beaucoup de sergents : tous les surnoms sont différents, puis il n'y en a plus.
            for (int i = 0; i < 60; i++)
            {
                CampaignRules.AddSoldier(state, "Soldat " + i, "Class_Soldat").rank = SoldierNicknames.EarnRank;
            }
            SoldierNicknames.GiveEarned(state, new Random(3));
            List<string> given = state.soldiers.Select(soldier => soldier.nickname).Where(nickname => nickname.Length > 0).ToList();
            Assert.AreEqual(given.Count, given.Distinct().Count());
            Assert.Greater(given.Count, 20);
            Assert.IsTrue(SoldierNicknames.All().All(nickname => nickname.Length <= SoldierNicknames.MaxLength));
        }

        [Test]
        public void Missions_AreRecorded_AndTheMemorialTellsWhere()
        {
            CampaignState state = NewState();
            Assert.AreEqual("Jour 1 — aucune mission — aucun ennemi éliminé — aucun mort\nMeilleur tireur : —", CampaignHistory.FormatSummary(state, Progression));

            state.day = 11;
            CampaignRules.ApplyMissionResult(state, CreateReport(true, 3), 1, progression: Progression);
            CampaignRules.ApplyMissionResult(state, CreateReport(false, 0, 2), 1, progression: Progression);
            Assert.AreEqual(2, state.missionLog.Count);
            Assert.AreEqual(11, state.missionLog[0].day, "le jour du combat, pas celui du retour");
            Assert.AreEqual(3, state.missionLog[0].kills);

            string text = CampaignHistory.FormatMission(state, state.missionLog[0], Progression);
            StringAssert.StartsWith("<b>12 janvier 2027</b> — G3X-219 — Sauvetage : <color=#8CFF8C>victoire</color> en 8 tours — 3 ennemis éliminés", text);
            StringAssert.Contains("Ren Nakamura", text);
            StringAssert.Contains("Lena Weber (mort)", CampaignHistory.FormatMission(state, state.missionLog[1], Progression));
            StringAssert.EndsWith("mort au combat le 13 janvier 2027 sur G3X-219", CampaignRecruitment.FormatMemorial(state, state.soldiers[1], id => id));

            string summary = CampaignHistory.FormatSummary(state, Progression);
            StringAssert.Contains("2 missions, dont 1 réussie (50 %) — 3 ennemis éliminés — 1 mort", summary);
            StringAssert.Contains("Ren Nakamura (3 ennemis éliminés)", summary);

            // Un soldat renvoyé depuis reste dans l'histoire ; la sauvegarde garde tout.
            Assert.IsTrue(CampaignRecruitment.Dismiss(state, 1));
            var loaded = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.AreEqual(2, loaded.missionLog.Count);
            StringAssert.Contains("un ancien membre de l'équipe", CampaignHistory.FormatMission(loaded, loaded.missionLog[0], Progression));
        }
    }
}
