using System.IO;
using DoorToHeaven.Campaign;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Tableau d'honneur (étape 160) : une ligne par campagne terminée, gardée sur le disque.</summary>
    public sealed class HallOfFameTests
    {
        private string folder;

        [SetUp]
        public void UseTemporaryFolder()
        {
            folder = Path.Combine(Application.temporaryCachePath, "HallOfFameTests");
            CampaignSaveSystem.DefaultFolderForTests = folder;
        }

        [TearDown]
        public void DeleteTemporaryFolder()
        {
            CampaignSaveSystem.DefaultFolderForTests = null;
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }

        private static CampaignState CreateState(int campaignId, bool won, int day)
        {
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1, day = day, campaignId = campaignId, missionsWon = 3, missionsLost = 1 };
            state.campaignWon = won;
            state.campaignLost = !won;
            state.lossReason = CampaignLossReason.BaseLost;
            state.difficulty = CampaignDifficulty.Commander;
            CampaignRules.AddSoldier(state, "Alpha", "Class_Soldat").kills = 4;
            CampaignRules.AddSoldier(state, "Bravo", "Class_Soldat").kills = 9;
            state.soldiers[1].status = SoldierStatus.Dead;
            return state;
        }

        [Test]
        public void Record_KeepsTheCampaign_WithItsThreeTexts()
        {
            Assert.IsEmpty(HallOfFame.Load().entries);
            StringAssert.StartsWith("Aucune campagne terminée", HallOfFame.Load().FormatSummary());
            Assert.IsTrue(HallOfFame.Record(CreateState(2, true, 40), null, null));

            HallOfFame hall = HallOfFame.Load();
            Assert.AreEqual(1, hall.entries.Count);
            HallEntry entry = hall.entries[0];
            Assert.AreEqual("Bravo, 9 ennemis éliminés (au mémorial)", entry.hero);
            Assert.AreEqual(1, entry.dead);
            StringAssert.Contains("Durée : 40 jours", entry.campaignText);
            StringAssert.Contains("Meilleur tireur", entry.honoursText);
            StringAssert.Contains("Bravo", entry.memorialText);
            string line = HallOfFame.FormatEntry(entry);
            StringAssert.Contains("GAGNÉE", line);
            StringAssert.Contains("10 février 2027, après 40 jours — Commandant\n", line);
            StringAssert.Contains("4 missions, dont 3 réussies — 1 mort — Bravo", line);
        }

        [Test]
        public void Record_IgnoresWhatIsNotAFinishedCampaign()
        {
            CampaignState running = CreateState(2, true, 40);
            running.campaignWon = false;
            Assert.IsFalse(HallOfFame.Record(running, null, null), "campagne en cours");
            Assert.IsFalse(HallOfFame.Record(CreateState(0, true, 40), null, null), "partie d'essai jamais enregistrée");
            CampaignState simulation = CreateState(2, true, 40);
            simulation.simulation = true;
            Assert.IsFalse(HallOfFame.Record(simulation, null, null));
            Assert.IsFalse(File.Exists(HallOfFame.DefaultPath));
        }

        [Test]
        public void TheSameCampaign_HasOnlyOneLine()
        {
            CampaignState lost = CreateState(2, false, 40);
            lost.campaignKey = "abc";
            Assert.IsTrue(HallOfFame.Record(lost, null, null));
            Assert.IsFalse(HallOfFame.Record(lost, null, null), "la même fin, rouverte");
            CampaignState other = CreateState(2, true, 90);
            other.campaignKey = "def";
            Assert.IsTrue(HallOfFame.Record(other, null, null), "le même numéro, mais une autre campagne");
            CampaignState retried = CreateState(2, true, 55);
            retried.campaignKey = "abc";
            Assert.IsTrue(HallOfFame.Record(retried, null, null), "une ancienne sauvegarde a mieux fini");

            HallOfFame hall = HallOfFame.Load();
            Assert.AreEqual(2, hall.entries.Count);
            Assert.AreEqual("abc", hall.entries[0].key, "la plus récente d'abord");
            Assert.IsTrue(hall.entries[0].won);
            Assert.AreEqual("2 campagnes terminées, 2 gagnées. Victoire la plus rapide : 55 jours (Commandant).", hall.FormatSummary());
        }

        [Test]
        public void ADefeat_SaysWhy_AndTheListIsLimited()
        {
            StringAssert.Contains("PERDUE", HallOfFame.FormatEntry(HallOfFame.Create(CreateState(1, false, 3), null, null)));
            StringAssert.Contains("la base perdue", HallOfFame.FormatEntry(HallOfFame.Create(CreateState(1, false, 3), null, null)));
            var hall = new HallOfFame();
            for (int i = 0; i < HallOfFame.MaxEntries + 5; i++)
            {
                hall.Add(new HallEntry { key = i.ToString() });
            }
            Assert.AreEqual(HallOfFame.MaxEntries, hall.entries.Count);
            Assert.AreEqual("54", hall.entries[0].key);
            StringAssert.Contains("aucune gagnée", hall.FormatSummary());
        }

        [Test]
        public void ADamagedFile_IsPutAside()
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(HallOfFame.DefaultPath, "{ abîmé");
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Tableau d'honneur illisible"));
            Assert.IsTrue(HallOfFame.Record(CreateState(1, true, 5), null, null));
            Assert.AreEqual(1, HallOfFame.Load().entries.Count);
            Assert.AreEqual("{ abîmé", File.ReadAllText(HallOfFame.DefaultPath + ".bak"));
        }
    }
}
