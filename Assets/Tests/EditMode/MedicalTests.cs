using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Tests du retour de mission (étape 33) : blessures (2 jours par PV manquant), lits d'infirmerie (2 par infirmerie active),
    /// soins 2 fois plus lents sans lit, bilan appliqué à la campagne (blessures après les jours de mission, ennemis éliminés,
    /// confiance avant / après, rapport à lire), texte du rapport de mission et des soins.
    /// Base de départ : une infirmerie de 2 lits à l'étage 1 ; énergie 11 / 12.
    /// </summary>
    public sealed class MedicalTests
    {
        private readonly List<Object> created = new List<Object>();
        private Dictionary<RoomType, RoomData> catalog;
        private MedicalRules rules;

        [SetUp]
        public void CreateCatalog()
        {
            catalog = new Dictionary<RoomType, RoomData>
            {
                [RoomType.Barracks] = Room(RoomType.Barracks, 8, -2),
                [RoomType.Armory] = Room(RoomType.Armory, 0, -2),
                [RoomType.Infirmary] = Room(RoomType.Infirmary, 2, -2),
                [RoomType.Generator] = Room(RoomType.Generator, 0, 14),
                [RoomType.GateRoom] = Room(RoomType.GateRoom, 0, -4),
                [RoomType.CommandCenter] = Room(RoomType.CommandCenter, 0, -1),
                [RoomType.Supercomputer] = Room(RoomType.Supercomputer, 0, -2)
            };
            rules = new MedicalRules(48, 2, type => catalog[type]);
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (Object asset in created)
            {
                Object.DestroyImmediate(asset);
            }
            created.Clear();
        }

        private RoomData Room(RoomType type, int capacity, int energy)
        {
            var data = ScriptableObject.CreateInstance<RoomData>();
            data.Configure(type, type.ToString(), "Rôle.", capacity, "lits", energy, Color.gray, null);
            created.Add(data);
            return data;
        }

        private static CampaignState NewState(params string[] names)
        {
            var soldiers = new List<(string, string)>();
            foreach (string name in names)
            {
                soldiers.Add((name, "Soldier"));
            }
            return CampaignRules.CreateNew(1000000, 2027, 1, 1, soldiers);
        }

        // ------------------------------------------------------------------
        // Blessures et lits
        // ------------------------------------------------------------------

        [Test]
        public void ApplyWound_TwoDaysPerMissingHealth()
        {
            CampaignState state = NewState("Alpha", "Bravo");
            SoldierRecord alpha = state.soldiers[0];

            CampaignMedical.ApplyWound(alpha, 3, rules);
            Assert.AreEqual(SoldierStatus.Wounded, alpha.status);
            Assert.IsFalse(alpha.IsAvailable, "Un blessé ne part pas en mission.");
            Assert.AreEqual(144, CampaignMedical.GetRemainingHours(alpha, true, rules), "3 PV × 2 jours dans un lit.");
            Assert.AreEqual(288, CampaignMedical.GetRemainingHours(alpha, false, rules), "2 fois plus long sans lit.");

            CampaignMedical.ApplyWound(state.soldiers[1], 0, rules);
            Assert.AreEqual(SoldierStatus.Active, state.soldiers[1].status, "Aucun PV manquant : indemne.");
        }

        [Test]
        public void Beds_TwoPerActiveInfirmary()
        {
            CampaignState state = NewState();
            Assert.AreEqual(2, CampaignMedical.GetBeds(state, rules), "Infirmerie de départ.");
            Assert.AreEqual(0, CampaignMedical.GetBeds(state, MedicalRules.Default), "Sans fiches de salles : aucun lit.");

            // Panne de courant : l'infirmerie est la première salle coupée.
            catalog[RoomType.Generator] = Room(RoomType.Generator, 0, 8);
            Assert.AreEqual(0, CampaignMedical.GetBeds(state, rules), "Infirmerie désactivée : plus de lits.");

            catalog[RoomType.Generator] = Room(RoomType.Generator, 0, 14);
            state.facility.rooms.RemoveAll(room => room.type == RoomType.Infirmary);
            Assert.AreEqual(0, CampaignMedical.GetBeds(state, rules), "Pas d'infirmerie.");
        }

        [Test]
        public void Progress_BedsGoToFirstWounded_OthersHealTwiceSlower()
        {
            CampaignState state = NewState("Alpha", "Bravo", "Charlie");
            foreach (SoldierRecord soldier in state.soldiers)
            {
                CampaignMedical.ApplyWound(soldier, 1, rules); // 2 jours dans un lit, 4 sans
            }
            Assert.IsTrue(CampaignMedical.HasBed(state, state.soldiers[1], 2));
            Assert.IsFalse(CampaignMedical.HasBed(state, state.soldiers[2], 2), "Seulement 2 lits.");

            var healed = new List<SoldierRecord>();
            CampaignMedical.Progress(state, 47, rules, healed);
            Assert.AreEqual(0, healed.Count);
            CampaignMedical.Progress(state, 1, rules, healed);
            CollectionAssert.AreEqual(new[] { state.soldiers[0], state.soldiers[1] }, healed, "Les 2 premiers guérissent en 2 jours.");
            Assert.AreEqual(SoldierStatus.Active, state.soldiers[0].status);
            Assert.AreEqual(SoldierStatus.Wounded, state.soldiers[2].status);

            // Charlie a fait la moitié de ses soins sans lit ; un lit se libère : 1 jour de plus.
            Assert.AreEqual(24, CampaignMedical.GetRemainingHours(state.soldiers[2], true, rules));
            healed.Clear();
            CampaignMedical.Progress(state, 24, rules, healed);
            CollectionAssert.AreEqual(new[] { state.soldiers[2] }, healed);
        }

        [Test]
        public void Progress_WithoutInfirmary_HealsTwiceSlower()
        {
            CampaignState state = NewState("Alpha");
            state.facility.rooms.RemoveAll(room => room.type == RoomType.Infirmary);
            CampaignMedical.ApplyWound(state.soldiers[0], 1, rules);

            CampaignRules.AdvanceHours(state, 95, null, null, null, rules);
            Assert.AreEqual(SoldierStatus.Wounded, state.soldiers[0].status, "4 jours sans infirmerie.");
            var healed = new List<SoldierRecord>();
            CampaignRules.AdvanceHours(state, 1, null, null, null, rules, healed);
            Assert.AreEqual(SoldierStatus.Active, state.soldiers[0].status);
            Assert.AreEqual(1, healed.Count);
        }

        // ------------------------------------------------------------------
        // Bilan de mission
        // ------------------------------------------------------------------

        /// <summary>Alpha indemne (2 ennemis), Bravo tombé à terre puis revenu à 2 PV de moins (1 ennemi), Charlie mort (1 ennemi).</summary>
        private CampaignState PlayMission(out MissionReport report, FundingRules funding)
        {
            CampaignState state = NewState("Alpha", "Bravo", "Charlie", "Delta");
            CampaignFunding.EnsureFunding(state, funding);
            SoldierRecord delta = state.soldiers[3];
            CampaignMedical.ApplyWound(delta, 1, rules); // resté à la base : 2 jours de soins dans un lit

            report = new MissionReport { victory = true, turns = 6, destination = "G3X-219" };
            report.sentSoldierIds.AddRange(new[] { 1, 2, 3 });
            report.deadSoldierIds.Add(3);
            report.soldierResults.Add(new SoldierMissionResult { soldierId = 1, maxHealth = 6, missingHealth = 0, kills = 2 });
            report.soldierResults.Add(new SoldierMissionResult { soldierId = 2, maxHealth = 6, missingHealth = 2, kills = 1, downed = true });
            report.soldierResults.Add(new SoldierMissionResult { soldierId = 3, kills = 1 });
            CampaignRules.ApplyMissionResult(state, report, 1, funding, rules);
            return state;
        }

        [Test]
        public void ApplyMissionResult_WoundsAfterTheMissionDays_KillsAndConfidence()
        {
            var funding = new FundingRules(600000, 60, 5, -10, -3, 5000, 2, type => catalog[type]);
            CampaignState state = PlayMission(out MissionReport report, funding);

            Assert.AreEqual(SoldierStatus.Active, state.soldiers[0].status, "Alpha indemne.");
            Assert.AreEqual(2, state.soldiers[0].kills);
            Assert.AreEqual(SoldierStatus.Wounded, state.soldiers[1].status, "Bravo blessé.");
            Assert.AreEqual(96, CampaignMedical.GetRemainingHours(state.soldiers[1], true, rules),
                "Les soins commencent au retour : les jours de mission ne comptent pas.");
            Assert.AreEqual(SoldierStatus.Dead, state.soldiers[2].status);
            Assert.AreEqual(24, CampaignMedical.GetRemainingHours(state.soldiers[3], true, rules), "Delta a été soigné pendant la mission.");

            Assert.AreEqual(60, report.confidenceBefore);
            Assert.AreEqual(62, report.confidenceAfter, "+5 victoire, −3 mort.");
            Assert.IsTrue(state.missionReportPending, "Rapport à lire à l'arrivée.");
            Assert.IsTrue(BaseClock.IsBlocked(state), "Le temps attend la lecture du rapport.");
            state.missionReportPending = false;
            Assert.IsFalse(BaseClock.IsBlocked(state));
        }

        [Test]
        public void MissionReportText_OneLinePerSoldier()
        {
            var funding = new FundingRules(600000, 60, 5, -10, -3, 5000, 2, type => catalog[type]);
            CampaignState state = PlayMission(out MissionReport report, funding);

            Assert.AreEqual("RAPPORT DE MISSION — G3X-219", MissionReportText.FormatTitle(report));
            Assert.AreEqual("RAPPORT DE MISSION", MissionReportText.FormatTitle(new MissionReport()));
            Assert.AreEqual("VICTOIRE en 6 tours.\n\n"
                + "• Alpha — indemne — 2 ennemis éliminés\n"
                + "• Bravo — tombé à terre, blessé : 2 PV à soigner (4 j) — 1 ennemi éliminé\n"
                + "• Charlie — mort au combat — 1 ennemi éliminé\n\n"
                + "Confiance du gouvernement : 60 % → 62 % (+2)",
                MissionReportText.FormatBody(state, report, rules));
            Assert.AreEqual(string.Empty, MissionReportText.FormatBody(state, new MissionReport(), rules));
        }

        [Test]
        public void MissionReportText_KillsAndConfidence()
        {
            Assert.AreEqual("aucun ennemi éliminé", MissionReportText.FormatKills(0));
            Assert.AreEqual("1 ennemi éliminé", MissionReportText.FormatKills(1));
            Assert.AreEqual("4 ennemis éliminés", MissionReportText.FormatKills(4));
            Assert.AreEqual("Confiance du gouvernement : 60 % → 60 % (inchangée)",
                MissionReportText.FormatConfidence(new MissionReport { confidenceBefore = 60, confidenceAfter = 60 }));
            Assert.AreEqual("Confiance du gouvernement : 60 % → 47 % (-13)",
                MissionReportText.FormatConfidence(new MissionReport { confidenceBefore = 60, confidenceAfter = 47 }));
        }

        // ------------------------------------------------------------------
        // Textes des soins
        // ------------------------------------------------------------------

        [Test]
        public void HealingTexts()
        {
            CampaignState state = NewState("Alpha", "Bravo", "Charlie");
            Assert.AreEqual("5 h", CampaignMedical.FormatDuration(5));
            Assert.AreEqual("4 j", CampaignMedical.FormatDuration(96));
            Assert.AreEqual("4 j 6 h", CampaignMedical.FormatDuration(102));
            Assert.AreEqual(string.Empty, CampaignMedical.FormatHealingLines(state, rules), "Aucun blessé.");

            foreach (SoldierRecord soldier in state.soldiers)
            {
                CampaignMedical.ApplyWound(soldier, 1, rules);
            }
            SoldierRecord charlie = state.soldiers[2];
            Assert.AreEqual("blessé — 2 j", CampaignMedical.FormatWound(state.soldiers[0], true, rules));
            Assert.AreEqual("blessé — 4 j (sans lit : soins 2 fois plus lents)", CampaignMedical.FormatWound(charlie, false, rules));
            Assert.AreEqual("Soins : Alpha — 2 j\nSoins : Bravo — 2 j\nSoins : Charlie — 4 j (sans lit)",
                CampaignMedical.FormatHealingLines(state, rules));
            Assert.AreEqual("Charlie — Soldier — 0 mission — blessé — 4 j",
                CampaignRecruitment.FormatSoldier(charlie, classId => classId, "blessé — 4 j"));
        }
    }
}
