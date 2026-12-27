using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Statistiques de combat (étape 156) : distinctions de fin de mission et carrière d'un soldat.</summary>
    public sealed class CombatHonoursTests
    {
        [Test]
        public void EachHonour_GoesToTheBest()
        {
            var squad = new List<(string name, CombatRecord record)>
            {
                ("Karlsson", new CombatRecord { shots = 8, hits = 4, damage = 17, cells = 20 }),
                ("Richter", new CombatRecord { shots = 6, hits = 5, damage = 12, shotsFaced = 1, cells = 20 }),
                ("Tor'vak", new CombatRecord { shots = 2, hits = 2, damage = 9, shotsFaced = 7, damageTaken = 4, cells = 43 }),
                ("Moreau", null)
            };
            List<CombatHonour> honours = CombatHonours.Choose(squad);
            Assert.AreEqual(4, honours.Count);
            Check(honours[0], "LE PLUS DE DÉGÂTS", "Karlsson", "17 points");
            Check(honours[1], "LE PLUS PRÉCIS", "Richter", "5 tirs sur 6"); // deux tirs réussis sur deux ne suffisent pas
            Check(honours[2], "LE PLUS VISÉ", "Tor'vak", "7 tirs essuyés");
            Check(honours[3], "LE PLUS MOBILE", "Tor'vak", "43 cases");
        }

        private static void Check(CombatHonour honour, string title, string name, string detail)
        {
            Assert.AreEqual(title, honour.Title);
            Assert.AreEqual(name, honour.Name);
            Assert.AreEqual(detail, honour.Detail);
        }

        [Test]
        public void NothingDone_NoHonour()
        {
            Assert.IsEmpty(CombatHonours.Choose(new List<(string name, CombatRecord record)> { ("A", new CombatRecord()), ("B", new CombatRecord { shots = 5 }) }));
            Assert.AreEqual("1 tir essuyé", CombatHonours.Choose(new List<(string name, CombatRecord record)> { ("A", new CombatRecord { shotsFaced = 1 }) })[0].Detail);
        }

        [Test]
        public void Career_AddsUp_AndIsSaved()
        {
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1 };
            SoldierRecord soldier = CampaignRules.AddSoldier(state, "Essai Un", "Class_Soldat");
            Assert.IsEmpty(CombatHonours.FormatCareer(soldier.combat));
            for (int mission = 0; mission < 2; mission++)
            {
                var report = new MissionReport { victory = true, destination = "G2R-604", turns = 5 };
                report.sentSoldierIds.Add(soldier.id);
                report.soldierResults.Add(new SoldierMissionResult { soldierId = soldier.id, combat = new CombatRecord { shots = 6, hits = 4, criticals = 1, damage = 11 } });
                CampaignRules.ApplyMissionResult(state, report, 1);
            }
            state = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            soldier = state.soldiers[0];
            Assert.AreEqual(12, soldier.combat.shots);
            Assert.AreEqual(67, soldier.combat.Accuracy);
            Assert.AreEqual("Précision : 67 % sur 12 tirs — 22 dégâts", CombatHonours.FormatCareer(soldier.combat));
            StringAssert.DoesNotContain("Le plus précis", CampaignEpilogue.FormatHonours(state, null), "trop peu de tirs");
            soldier.combat.shots = 20;
            soldier.combat.hits = 15;
            StringAssert.Contains("75 % sur 20 tirs", CampaignEpilogue.FormatHonours(state, null));

            // Une sauvegarde d'avant l'étape 156 n'a pas ces valeurs.
            var old = JsonUtility.FromJson<SoldierRecord>("{\"id\":4,\"name\":\"Ancien\",\"kills\":3}");
            Assert.IsNotNull(old.combat);
            Assert.IsTrue(old.combat.IsEmpty);
        }
    }
}
