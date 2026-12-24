using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Tests de la progression des soldats (étape 34) : expérience et grades, promotions au retour de mission,
    /// choix des compétences (réservées pour l'instant), améliorations par classe, grades humains et jaffa, textes,
    /// grade appliqué en mission (points de vie, précision, nom, fiche F1), insigne.
    /// </summary>
    public sealed class ProgressionTests
    {
        private static readonly PromotionStep[] SoldierSteps =
            CampaignProgression.CreatePlaceholderPromotions("soldat", new[] { 0, 1, 0, 1, 0 }, new[] { 4, 4, 4, 4, 4 });
        private static readonly PromotionStep[] JaffaSteps =
            CampaignProgression.CreatePlaceholderPromotions("jaffa", new[] { 1, 0, 1, 0, 1 }, new[] { 2, 2, 2, 2, 2 });

        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void Cleanup()
        {
            foreach (Object item in created)
            {
                Object.DestroyImmediate(item);
            }
            created.Clear();
        }

        private static ProgressionRules Rules()
        {
            return ProgressionRules.CreateDefault(
                classId => classId == "Class_Jaffa" ? SoldierOrigin.Jaffa : SoldierOrigin.Earth,
                classId => classId == "Class_Jaffa" ? JaffaSteps : SoldierSteps);
        }

        private static CampaignState NewState()
        {
            return CampaignRules.CreateNew(1000000, 2027, 1, 1, new List<(string, string)>
            {
                ("Ren Nakamura", "Class_Soldat"), ("Dal'run", "Class_Jaffa"), ("Lena Weber", "Class_Soldat")
            });
        }

        // ------------------------------------------------------------------
        // Expérience et grades
        // ------------------------------------------------------------------

        [Test]
        public void Xp_PerKillAndPerMission_RanksByThreshold()
        {
            ProgressionRules rules = Rules();
            Assert.AreEqual(25, CampaignProgression.GetMissionXp(2, true, rules), "2 ennemis (2 × 5, étape 38) + mission (10) + victoire (5).");
            Assert.AreEqual(10, CampaignProgression.GetMissionXp(0, false, rules), "Survivant d'une défaite.");

            Assert.AreEqual(0, CampaignProgression.GetRankForXp(19, rules));
            Assert.AreEqual(1, CampaignProgression.GetRankForXp(20, rules));
            Assert.AreEqual(3, CampaignProgression.GetRankForXp(150, rules));
            Assert.AreEqual(5, CampaignProgression.GetRankForXp(300, rules));
            Assert.AreEqual(5, CampaignProgression.GetRankForXp(5000, rules), "6 grades au plus.");
            Assert.AreEqual("comp_active_soldat_1", CampaignProgression.GetPlaceholderSkillId(true, "soldat", 1));
            Assert.AreEqual("comp_passive_jaffa_5", JaffaSteps[4].passiveChoice);
        }

        [Test]
        public void GrantExperience_AddsXp_PromotesAndIgnoresTheDead()
        {
            ProgressionRules rules = Rules();
            CampaignState state = NewState();
            SoldierRecord soldier = state.soldiers[0];

            Assert.AreEqual(0, CampaignProgression.GrantExperience(soldier, 10, rules), "10 XP : pas encore 1re classe (20).");
            Assert.AreEqual(10, soldier.xp);
            Assert.AreEqual(1, CampaignProgression.GrantExperience(soldier, 10, rules), "20 XP : promotion.");
            Assert.AreEqual(1, soldier.rank);
            Assert.AreEqual(1, CampaignProgression.GetPendingChoices(soldier), "La compétence reste à choisir.");
            Assert.AreEqual(2, CampaignProgression.GrantExperience(soldier, 100, rules), "120 XP : deux grades d'un coup.");
            Assert.AreEqual(3, soldier.rank);

            Assert.AreEqual(0, CampaignProgression.GrantExperience(soldier, 0, rules));
            Assert.AreEqual(0, CampaignProgression.GrantExperience(soldier, -50, rules), "Jamais de perte d'XP.");
            Assert.AreEqual(120, soldier.xp);

            SoldierRecord dead = state.soldiers[1];
            dead.status = SoldierStatus.Dead;
            Assert.AreEqual(0, CampaignProgression.GrantExperience(dead, 50, rules));
            Assert.AreEqual(0, dead.xp, "Un mort ne gagne rien.");
        }

        [Test]
        public void MissionResult_GivesXpToSurvivors_AndPromotes()
        {
            ProgressionRules rules = Rules();
            CampaignState state = NewState();
            state.soldiers[2].xp = 55; // à 5 points de Caporal

            var report = new MissionReport { victory = true, turns = 5 };
            report.sentSoldierIds.AddRange(new[] { 1, 2, 3 });
            report.deadSoldierIds.Add(2);
            report.soldierResults.Add(new SoldierMissionResult { soldierId = 1, maxHealth = 6, missingHealth = 2, kills = 2 });
            report.soldierResults.Add(new SoldierMissionResult { soldierId = 2, kills = 1 });
            report.soldierResults.Add(new SoldierMissionResult { soldierId = 3, maxHealth = 6, kills = 0 });
            CampaignRules.ApplyMissionResult(state, report, 1, null, null, rules);

            SoldierRecord ren = state.soldiers[0];
            Assert.AreEqual(25, ren.xp);
            Assert.AreEqual(1, ren.rank, "Blessé, il est quand même promu (il en profitera une fois guéri).");
            Assert.AreEqual(SoldierStatus.Wounded, ren.status);
            Assert.AreEqual(0, state.soldiers[1].xp, "Un mort ne gagne rien.");
            Assert.AreEqual(2, state.soldiers[2].rank, "Lena passe Caporal.");

            SoldierMissionResult renResult = report.FindResult(1);
            Assert.AreEqual(25, renResult.xpGained);
            Assert.AreEqual(0, renResult.rankBefore);
            Assert.AreEqual(1, renResult.rankAfter);
        }

        [Test]
        public void Rank_NeverGoesDown_AndCanJumpTwoGrades()
        {
            ProgressionRules rules = Rules();
            var soldier = new SoldierRecord { name = "Ren", classId = "Class_Soldat", rank = 4, xp = 10 };
            var result = new SoldierMissionResult { kills = 6 };
            CampaignProgression.AwardMission(soldier, result, true, rules);
            Assert.AreEqual(4, soldier.rank, "Grade gardé même si les seuils ont changé.");

            var rookie = new SoldierRecord { name = "Lena", classId = "Class_Soldat" };
            CampaignProgression.AwardMission(rookie, new SoldierMissionResult { kills = 10 }, true, rules); // 65 XP
            Assert.AreEqual(2, rookie.rank);
            Assert.AreEqual(2, CampaignProgression.GetPendingChoices(rookie), "Deux compétences à choisir.");
        }

        // ------------------------------------------------------------------
        // Compétences et améliorations
        // ------------------------------------------------------------------

        [Test]
        public void Skills_ChosenInOrder_OnePerPromotion()
        {
            ProgressionRules rules = Rules();
            var soldier = new SoldierRecord { name = "Ren", classId = "Class_Soldat", rank = 2 };

            Assert.IsTrue(CampaignProgression.TryGetNextChoice(soldier, rules, out PromotionStep first));
            Assert.AreEqual("comp_active_soldat_1", first.activeChoice);
            Assert.IsTrue(CampaignProgression.TryChooseSkill(soldier, false, rules));
            Assert.IsTrue(CampaignProgression.TryChooseSkill(soldier, true, rules));
            CollectionAssert.AreEqual(new[] { "comp_passive_soldat_1", "comp_active_soldat_2" }, soldier.skills);
            Assert.AreEqual(0, CampaignProgression.GetPendingChoices(soldier));
            Assert.IsFalse(CampaignProgression.TryChooseSkill(soldier, true, rules), "Rien à choisir.");
            Assert.AreEqual("Compétences : comp_passive_soldat_1, comp_active_soldat_2", CampaignProgression.FormatSkills(soldier));

            var old = new SoldierRecord { name = "Old", classId = "Class_Soldat", rank = 1, skills = null };
            Assert.AreEqual(1, CampaignProgression.GetPendingChoices(old), "Ancienne sauvegarde sans liste.");
            Assert.IsTrue(CampaignProgression.TryChooseSkill(old, true, rules));
        }

        [Test]
        public void Improvements_DependOnClassAndRank()
        {
            ProgressionRules rules = Rules();
            var soldier = new SoldierRecord { name = "Ren", classId = "Class_Soldat", rank = 3 };
            var jaffa = new SoldierRecord { name = "Dal'run", classId = "Class_Jaffa", rank = 3 };

            Assert.AreEqual(1, CampaignProgression.GetHealthBonus(soldier, rules), "Soldat : +1 PV au 3e grade.");
            Assert.AreEqual(12, CampaignProgression.GetAimBonus(soldier, rules), "+4 % par promotion.");
            Assert.AreEqual(2, CampaignProgression.GetHealthBonus(jaffa, rules), "Jaffa : +1 PV aux 2e et 4e grades.");
            Assert.AreEqual(6, CampaignProgression.GetAimBonus(jaffa, rules));
            Assert.AreEqual(0, CampaignProgression.GetAimBonus(new SoldierRecord { classId = "Class_Soldat" }, rules), "Premier grade : rien.");
            Assert.AreEqual("+1 PV, +4 % de précision", CampaignProgression.FormatImprovements(SoldierSteps[1]));
            Assert.AreEqual("+4 % de précision", CampaignProgression.FormatImprovements(SoldierSteps[0]));
        }

        // ------------------------------------------------------------------
        // Grades et textes
        // ------------------------------------------------------------------

        [Test]
        public void RankTitles_EarthAndJaffa()
        {
            ProgressionRules rules = Rules();
            var soldier = new SoldierRecord { name = "Ren Nakamura", classId = "Class_Soldat", rank = 3, xp = 130 };
            var jaffa = new SoldierRecord { name = "Dal'run", classId = "Class_Jaffa", rank = 5, xp = 320 };

            Assert.AreEqual("Sgt Ren Nakamura", CampaignProgression.FormatRankedName(soldier, rules));
            Assert.AreEqual("Prima Dal'run", CampaignProgression.FormatRankedName(jaffa, rules), "Dernier grade jaffa : Prima.");
            Assert.AreEqual("Ren Nakamura", CampaignProgression.FormatRankedName(soldier, null), "Sans règles : le nom seul.");
            Assert.AreEqual("Garde du temple", CampaignProgression.GetRankTitle(jaffa, 2, rules).name);
            Assert.AreEqual("Recrue", CampaignProgression.GetRankTitle(soldier, 0, rules).name);
            Assert.AreEqual("Capitaine", CampaignProgression.GetRankTitle(soldier, 9, rules).name, "Grade hors liste : le dernier.");

            Assert.AreEqual("Sergent — XP 130 / 200", CampaignProgression.FormatProgress(soldier, rules));
            Assert.AreEqual("Prima — XP 320 (grade maximal)", CampaignProgression.FormatProgress(jaffa, rules));
            Assert.AreEqual("Sgt Ren Nakamura (Japon) — Soldat — 0 mission",
                CampaignRecruitment.FormatSoldier(new SoldierRecord { name = "Ren Nakamura", nationality = "Japon", classId = "Soldat" },
                    classId => classId, null, "Sgt"));

            soldier.skills.Add("comp_active_soldat_1");
            soldier.skills.Add("comp_active_soldat_2");
            string choice = CampaignProgression.FormatPromotionChoice(soldier, rules);
            StringAssert.StartsWith("Sgt Ren Nakamura — promotion au grade de Sergent.", choice);
            StringAssert.Contains("Améliorations : +4 % de précision.", choice);
        }

        [Test]
        public void MissionReport_ShowsXpAndPromotion()
        {
            ProgressionRules rules = Rules();
            CampaignState state = NewState();
            var report = new MissionReport { victory = true, turns = 4, confidenceBefore = 60, confidenceAfter = 65 };
            report.sentSoldierIds.Add(1);
            report.soldierResults.Add(new SoldierMissionResult { soldierId = 1, maxHealth = 6, kills = 1 });
            CampaignRules.ApplyMissionResult(state, report, 0, null, null, rules);

            Assert.AreEqual("1CL Ren Nakamura — indemne — 1 ennemi éliminé — +20 XP — PROMU : Soldat de 1re classe",
                MissionReportText.FormatSoldier(state, report, 1, null, 0, rules));
            Assert.AreEqual("Ren Nakamura — indemne — 1 ennemi éliminé — +20 XP",
                MissionReportText.FormatSoldier(state, report, 1, null, 0), "Sans règles de progression : ni grade ni promotion.");
        }

        // ------------------------------------------------------------------
        // En mission
        // ------------------------------------------------------------------

        [Test]
        public void RankBonus_AppliedToHealthAimAndName()
        {
            var weapon = ScriptableObject.CreateInstance<WeaponData>();
            weapon.Configure("Fusil", 3, 5, 12f);
            var classData = ScriptableObject.CreateInstance<SoldierClassData>();
            classData.Configure("Soldat", 6, weapon);
            var soldierObject = new GameObject("Soldier");
            created.Add(weapon);
            created.Add(classData);
            created.Add(soldierObject);

            Unit unit = soldierObject.AddComponent<Unit>();
            unit.SetDisplayName("Ren Nakamura");
            Health health = soldierObject.AddComponent<Health>();
            Combatant combatant = soldierObject.AddComponent<Combatant>();
            combatant.Configure(weapon, 70);
            UnitClass unitClass = soldierObject.AddComponent<UnitClass>();
            unitClass.Configure(classData);
            Assert.AreEqual(6, health.Max);

            unitClass.SetRankBonus(1, 12);
            Assert.AreEqual(7, health.Max, "+1 PV du grade.");
            Assert.AreEqual(82, combatant.Aim, "Précision de base 70 + 12.");
            Assert.AreEqual(70, combatant.BaseAim);
            unitClass.SetRankBonus(0, 40);
            Assert.AreEqual(100, combatant.Aim, "Jamais plus de 100.");
            unitClass.SetRankBonus(1, 12);

            Assert.AreEqual("Ren Nakamura", UnitRank.GetRankedName(unit), "Hors campagne : pas de grade.");
            soldierObject.AddComponent<UnitRank>().Configure(3, false, "Sergent", "Sgt");
            Assert.AreEqual("Sgt Ren Nakamura", UnitRank.GetRankedName(unit));

            var sheet = new UnitDetailsSheet();
            sheet.Read(unit, 1, 15, 20f);
            Assert.AreEqual("Sgt Ren Nakamura", sheet.UnitName);
            Assert.AreEqual(70, sheet.BaseAim);
            Assert.AreEqual(82, sheet.FinalAim, "Le bonus du grade apparaît dans la fiche F1.");
            StringAssert.Contains("+12 (Sergent)", UnitDetailsFormatter.FormatAimBonuses(sheet));
        }

        [Test]
        public void Insignia_ChevronsThenStar()
        {
            Assert.AreEqual(0, RankInsignia.GetChevronCount(0), "Premier grade : pas d'insigne.");
            Assert.AreEqual(1, RankInsignia.GetChevronCount(1));
            Assert.AreEqual(4, RankInsignia.GetChevronCount(4));
            Assert.AreEqual(0, RankInsignia.GetChevronCount(RankInsignia.StarRank), "Dernier grade : une étoile.");
        }
    }
}
