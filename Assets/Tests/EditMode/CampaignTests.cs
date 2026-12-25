using System;
using System.Collections.Generic;
using System.IO;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;

namespace DoorToHeaven.Tests
{
    /// <summary>Tests du socle de la campagne : nouvelle partie, équipe, bilan de mission, textes, sauvegarde, session.</summary>
    public sealed class CampaignTests
    {
        private static CampaignState NewCampaign()
        {
            var soldiers = new List<(string, string)>
            {
                ("Alpha", "Class_Soldat"), ("Bravo", "Class_Scientifique"), ("Charlie", "Class_Jaffa"),
                ("Delta", "Class_Archeologue"), ("Echo", "Class_Soldat"), ("Foxtrot", "Class_Scientifique")
            };
            return CampaignRules.CreateNew(1000000, 2027, 1, 1, soldiers);
        }

        [TearDown]
        public void EndSession()
        {
            CampaignSession.End();
        }

        [Test]
        public void NewCampaign_HasStartingSoldiersBudgetAndDate()
        {
            CampaignState state = NewCampaign();

            Assert.AreEqual(6, state.soldiers.Count);
            Assert.AreEqual(6, state.LivingSoldierCount);
            Assert.AreEqual("Class_Soldat", state.soldiers[4].classId, "Echo : second Soldat (Assaut éclair).");
            Assert.AreEqual("Class_Scientifique", state.soldiers[5].classId);
            Assert.AreEqual(1000000, state.budget);
            Assert.AreEqual(new DateTime(2027, 1, 1), state.CurrentDate);
            CollectionAssert.AllItemsAreUnique(new[] { state.soldiers[0].id, state.soldiers[1].id, state.soldiers[2].id,
                state.soldiers[3].id, state.soldiers[4].id, state.soldiers[5].id });
        }

        [Test]
        public void MissionSquad_FirstLivingSoldiers()
        {
            CampaignState state = NewCampaign();
            state.soldiers[1].status = SoldierStatus.Dead;

            List<int> squad = CampaignRules.ChooseMissionSquad(state, 4);

            CollectionAssert.AreEqual(new[] { state.soldiers[0].id, state.soldiers[2].id, state.soldiers[3].id, state.soldiers[4].id }, squad,
                "Bravo est mort : Echo prend sa place.");
            Assert.AreEqual(2, CampaignRules.ChooseMissionSquad(state, 2).Count);
        }

        [Test]
        public void MissionResult_DeathIsPermanentAndDaysPass()
        {
            CampaignState state = NewCampaign();
            var report = new MissionReport { victory = true, turns = 6 };
            report.sentSoldierIds.AddRange(CampaignRules.ChooseMissionSquad(state, 4));
            report.deadSoldierIds.Add(state.soldiers[0].id);

            CampaignRules.ApplyMissionResult(state, report, 1);

            Assert.AreEqual(SoldierStatus.Dead, state.soldiers[0].status, "Alpha est mort définitivement.");
            Assert.AreEqual(1, state.soldiers[1].missions, "Les survivants comptent une mission de plus.");
            Assert.AreEqual(0, state.soldiers[4].missions, "Echo n'est pas parti.");
            Assert.AreEqual(5, state.LivingSoldierCount);
            Assert.AreEqual(new DateTime(2027, 1, 2), state.CurrentDate);
            Assert.AreEqual(1, state.missionsWon);
            Assert.AreSame(report, state.lastMission);
            Assert.AreEqual("VICTOIRE en 6 tours. Mort au combat : Alpha.", CampaignRules.FormatMissionReport(state, report));
        }

        [Test]
        public void Texts_DateBudgetAndLists()
        {
            Assert.AreEqual("1 janvier 2027", CampaignRules.FormatDate(new DateTime(2027, 1, 1)));
            Assert.AreEqual("3 février 2027", CampaignRules.FormatDate(new DateTime(2027, 1, 1).AddDays(33)));
            Assert.AreEqual("1 000 000 $", CampaignRules.FormatBudget(1000000));
            Assert.AreEqual("1 200 000 $", CampaignRules.FormatBudget(1200000));
            Assert.AreEqual("950 $", CampaignRules.FormatBudget(950));
            Assert.AreEqual("-12 500 $", CampaignRules.FormatBudget(-12500));
            Assert.AreEqual("Aucune mission effectuée.", CampaignRules.FormatMissionReport(null, null));

            CampaignState state = NewCampaign();
            state.soldiers[1].status = SoldierStatus.Dead;
            var squad = new List<int> { state.soldiers[0].id };
            // La liste des soldats est maintenant dans la fenêtre PERSONNEL (RecruitmentTests).
            Assert.AreEqual("Équipe : Alpha", BaseScreenView.FormatSquad(state, squad));
            StringAssert.StartsWith("Aucun soldat disponible", BaseScreenView.FormatSquad(state, new List<int>()));
        }

        [Test]
        public void SaveSystem_RoundTripAndMostRecent()
        {
            string folder = Path.Combine(Path.GetTempPath(), "DoorToHeavenTests_" + Guid.NewGuid().ToString("N"));
            try
            {
                var saves = new CampaignSaveSystem(folder);
                Assert.IsNull(saves.GetMostRecent(), "Aucune sauvegarde.");

                CampaignState first = NewCampaign();
                first.campaignId = 1;
                CampaignState second = NewCampaign();
                second.campaignId = 2;
                second.budget = 1200000;
                second.soldiers[0].status = SoldierStatus.Dead;
                Assert.IsNotNull(saves.Save(first, SaveKind.Manual, "Première"));
                SaveHeader written = saves.Save(second, SaveKind.Manual, "Seconde");
                Assert.IsNotNull(written);
                Assert.IsNull(saves.Save(NewCampaign(), SaveKind.Manual, "Sans numéro"), "Une partie d'essai (sans numéro de campagne) n'est pas écrite.");

                Assert.IsTrue(saves.TryLoad(written.id, out CampaignState loaded, out SaveHeader header));
                Assert.AreEqual(1200000, loaded.budget);
                Assert.AreEqual(SoldierStatus.Dead, loaded.soldiers[0].status);
                Assert.AreEqual("Echo", loaded.soldiers[4].name);
                Assert.AreEqual("Seconde", header.name);
                Assert.IsFalse(saves.TryLoad("inexistante", out _, out _));
                Assert.AreEqual(written.id, saves.GetMostRecent().id, "La dernière écrite.");
                Assert.AreEqual("Campagne 2 · Vétéran · Base · 1 janvier 2027 — 0 h 00 · 1 200 000 $ · 5 soldats", SavePolicy.FormatSummary(saves.GetMostRecent()));
            }
            finally
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
        }

        [Test]
        public void Session_MissionFlow()
        {
            Assert.IsFalse(CampaignSession.HasCampaign, "Hors campagne au départ.");
            CampaignSession.BeginMission(new[] { 1 });
            Assert.IsFalse(CampaignSession.IsMissionInProgress, "Pas de mission sans campagne.");

            CampaignState state = NewCampaign();
            state.campaignId = 2;
            CampaignSession.Begin(state);
            CampaignSession.BeginMission(CampaignRules.ChooseMissionSquad(state, 4));
            Assert.IsTrue(CampaignSession.IsMissionInProgress);
            Assert.AreEqual(4, CampaignSession.PendingSquad.Count);

            var report = new MissionReport { victory = false };
            report.sentSoldierIds.AddRange(CampaignSession.PendingSquad);
            Assert.IsTrue(CampaignSession.CompleteMission(report, 1));
            Assert.IsFalse(CampaignSession.IsMissionInProgress);
            Assert.IsFalse(CampaignSession.CompleteMission(report, 1), "Un bilan n'est appliqué qu'une fois.");
            Assert.AreEqual(1, state.missionsLost);
            Assert.AreEqual(1, state.day);
            Assert.AreEqual(2, CampaignSession.Current.campaignId);
            Assert.AreEqual(0, CampaignSession.PendingSquad.Count, "Mission terminée : plus d'équipe en cours.");
        }
    }
}
