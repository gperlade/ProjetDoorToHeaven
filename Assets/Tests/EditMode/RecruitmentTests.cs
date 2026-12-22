using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Tests du personnel (étape 30) : candidats du mois, recrutement (prix, lits, délai d'arrivée),
    /// recrues pendant une mission, renommer, renvoyer, mémorial, noms et nationalités au hasard, anciennes sauvegardes, textes.
    /// Réglages de test : recrue à 25 000 $, arrivée en 3 jours, 4 candidats ; 6 soldats de départ.
    /// </summary>
    public sealed class RecruitmentTests
    {
        private static readonly string[] RecruitableClasses = { "Class_Soldat", "Class_Archeologue", "Class_Scientifique" };

        private static RecruitmentRules Rules(int arrivalHours = 72) => new RecruitmentRules(25000, arrivalHours, 4, RecruitableClasses,
            classId => classId == "Class_Jaffa" ? SoldierOrigin.Jaffa : SoldierOrigin.Earth);

        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void Cleanup()
        {
            foreach (Object asset in created)
            {
                Object.DestroyImmediate(asset);
            }
            created.Clear();
        }

        private SoldierClassData ClassAsset(string assetName, SoldierOrigin origin)
        {
            var data = ScriptableObject.CreateInstance<SoldierClassData>();
            data.name = assetName;
            data.SetOrigin(origin);
            created.Add(data);
            return data;
        }

        private static string ClassName(string classId) => classId.Replace("Class_", string.Empty);

        private static CampaignState NewState(long budget = 1000000)
        {
            var soldiers = new List<(string, string)>
            {
                ("Alpha", "Class_Soldat"), ("Bravo", "Class_Scientifique"), ("Charlie", "Class_Jaffa"),
                ("Delta", "Class_Archeologue"), ("Echo", "Class_Soldat"), ("Foxtrot", "Class_Scientifique")
            };
            CampaignState state = CampaignRules.CreateNew(budget, 2027, 1, 1, soldiers);
            CampaignRecruitment.EnsureCandidates(state, Rules(), new Random(7));
            return state;
        }

        [Test]
        public void NewCampaign_HasCandidatesOfRecruitableClassesWithNewNames()
        {
            CampaignState state = NewState();

            Assert.AreEqual(4, state.candidates.Count);
            var names = new HashSet<string>();
            foreach (RecruitCandidate candidate in state.candidates)
            {
                CollectionAssert.Contains(RecruitableClasses, candidate.classId, "Jamais de Jaffa parmi les candidats.");
                Assert.IsTrue(names.Add(candidate.name), "Deux candidats n'ont pas le même nom.");
                StringAssert.Contains(" ", candidate.name, "Prénom et nom.");
                Assert.LessOrEqual(candidate.name.Length, CampaignRecruitment.MaxNameLength);
            }
            Assert.AreEqual(CampaignFunding.GetMonthIndex(state.CurrentDate), state.candidatesMonthIndex);
        }

        [Test]
        public void Candidates_AreRenewedOnlyWhenTheMonthChanges()
        {
            CampaignState state = NewState();
            string first = state.candidates[0].name;

            CampaignRules.AdvanceHours(state, 30 * 24, null);
            Assert.IsFalse(CampaignRecruitment.EnsureCandidates(state, Rules(), new Random(1)), "31 janvier : même liste.");
            Assert.AreEqual(first, state.candidates[0].name);

            state.candidates.RemoveAt(0);
            CampaignRules.AdvanceHours(state, 24, null);
            Assert.IsTrue(CampaignRecruitment.EnsureCandidates(state, Rules(), new Random(1)), "1er février : nouvelle liste.");
            Assert.AreEqual(4, state.candidates.Count, "La liste est complète à nouveau.");
        }

        [Test]
        public void Recruit_CostsTheBudgetAndArrivesAfterTheDelay()
        {
            CampaignState state = NewState();
            RecruitCandidate candidate = state.candidates[1];

            Assert.AreEqual(RecruitCheck.Ok, CampaignRecruitment.TryRecruit(state, 1, Rules(), 8));
            Assert.AreEqual(975000, state.budget);
            Assert.AreEqual(3, state.candidates.Count, "Le candidat quitte la liste.");
            Assert.AreEqual(1, state.incomingRecruits.Count);
            Assert.AreEqual(6, state.LivingSoldierCount, "Pas encore arrivé.");
            Assert.AreEqual(7, CampaignRecruitment.GetOccupiedBeds(state), "Son lit est réservé.");

            var arrived = new List<SoldierRecord>();
            CampaignRules.AdvanceHours(state, 71, null, null, arrived);
            Assert.AreEqual(0, arrived.Count);
            CampaignRules.AdvanceHours(state, 1, null, null, arrived);
            Assert.AreEqual(1, arrived.Count, "Arrivé après 3 jours.");
            Assert.AreEqual(candidate.name, arrived[0].name);
            Assert.AreEqual(candidate.classId, arrived[0].classId);
            Assert.IsFalse(string.IsNullOrEmpty(candidate.nationality), "Le candidat a une nationalité.");
            Assert.AreEqual(candidate.nationality, arrived[0].nationality, "La recrue garde sa nationalité.");
            Assert.AreEqual(7, state.LivingSoldierCount);
            Assert.AreEqual(0, state.incomingRecruits.Count);
            Assert.AreEqual(7, CampaignRecruitment.GetOccupiedBeds(state));

            // Sans délai : soldat tout de suite.
            Assert.AreEqual(RecruitCheck.Ok, CampaignRecruitment.TryRecruit(state, 0, Rules(0), 8));
            Assert.AreEqual(8, state.LivingSoldierCount);
        }

        [Test]
        public void Recruit_RefusedWithoutFreeBedBudgetOrCandidate()
        {
            CampaignState state = NewState(40000);

            Assert.AreEqual(RecruitCheck.NoFreeBed, CampaignRecruitment.CheckRecruit(state, 0, Rules(), 6), "6 soldats, 6 lits.");
            Assert.AreEqual(RecruitCheck.NoCandidate, CampaignRecruitment.CheckRecruit(state, 9, Rules(), 8));
            Assert.AreEqual(RecruitCheck.Ok, CampaignRecruitment.TryRecruit(state, 0, Rules(), 8));
            Assert.AreEqual(RecruitCheck.NotEnoughBudget, CampaignRecruitment.TryRecruit(state, 0, Rules(), 8), "Il reste 15 000 $.");
            Assert.AreEqual(15000, state.budget, "Un recrutement refusé ne coûte rien.");
            Assert.AreEqual(3, state.candidates.Count);

            state.budget = 1000000;
            Assert.AreEqual(RecruitCheck.Ok, CampaignRecruitment.TryRecruit(state, 0, Rules(), 8));
            Assert.AreEqual(RecruitCheck.NoFreeBed, CampaignRecruitment.CheckRecruit(state, 0, Rules(), 8), "Deux recrues en route occupent les 2 lits libres.");
        }

        [Test]
        public void Recruits_TravelDuringAMission_AndArePaidOnlyOnceArrived()
        {
            CampaignState state = NewState();
            var funding = new FundingRules(600000, 60, 5, -10, -3, 5000, 2, type => null);
            CampaignFunding.EnsureFunding(state, funding);
            CampaignRules.AdvanceHours(state, 29 * 24, null, funding);
            Assert.AreEqual(RecruitCheck.Ok, CampaignRecruitment.TryRecruit(state, 0, Rules(), 8));

            // 30 janvier : la recrue arrive le 2 février, après le bilan de janvier.
            CampaignRules.AdvanceHours(state, 2 * 24, null, funding);
            Assert.AreEqual(1, state.pendingReports.Count);
            Assert.AreEqual(6, state.pendingReports[0].soldiers, "La recrue en route n'est pas payée.");

            var report = new MissionReport { victory = true, turns = 5 };
            report.sentSoldierIds.Add(state.soldiers[0].id);
            CampaignRules.ApplyMissionResult(state, report, 1, funding);
            Assert.AreEqual(7, state.LivingSoldierCount, "Arrivée pendant la mission.");
        }

        [Test]
        public void Rename_CleansTheNameAndRefusesEmptyNames()
        {
            CampaignState state = NewState();
            int id = state.soldiers[0].id;

            Assert.IsTrue(CampaignRecruitment.TryRename(state, id, "  Marie   Curie  "));
            Assert.AreEqual("Marie Curie", state.soldiers[0].name);
            Assert.IsFalse(CampaignRecruitment.TryRename(state, id, "   "));
            Assert.AreEqual("Marie Curie", state.soldiers[0].name);
            Assert.IsTrue(CampaignRecruitment.TryRename(state, id, "Un nom beaucoup trop long pour la liste"));
            Assert.AreEqual(CampaignRecruitment.MaxNameLength, state.soldiers[0].name.Length);

            state.soldiers[1].status = SoldierStatus.Dead;
            Assert.IsFalse(CampaignRecruitment.TryRename(state, state.soldiers[1].id, "Nouveau"), "Un mort garde son nom.");
        }

        [Test]
        public void Dismiss_RemovesALivingSoldierButKeepsTheDead()
        {
            CampaignState state = NewState();
            int bravo = state.soldiers[1].id;
            state.soldiers[2].status = SoldierStatus.Dead;

            Assert.IsTrue(CampaignRecruitment.Dismiss(state, bravo));
            Assert.IsNull(state.FindSoldier(bravo));
            Assert.AreEqual(4, state.LivingSoldierCount, "6 − 1 mort − 1 renvoyé.");
            Assert.IsFalse(CampaignRecruitment.Dismiss(state, state.soldiers[1].id), "Le mort reste au mémorial.");
            Assert.IsFalse(CampaignRecruitment.Dismiss(state, 999));
        }

        [Test]
        public void Memorial_RecordsTheDayOfDeath()
        {
            CampaignState state = NewState();
            CampaignRules.AdvanceHours(state, 24, null); // 2 janvier
            var report = new MissionReport { victory = false, turns = 3 };
            report.sentSoldierIds.Add(state.soldiers[1].id);
            report.deadSoldierIds.Add(state.soldiers[1].id);
            state.soldiers[1].missions = 2;
            state.soldiers[1].nationality = "Allemagne";
            CampaignRules.ApplyMissionResult(state, report, 1);

            Assert.AreEqual("Bravo (Allemagne) — Scientifique — 2 missions — mort au combat le 2 janvier 2027",
                CampaignRecruitment.FormatMemorial(state, state.soldiers[1], ClassName));
            state.soldiers[1].deathDay = 0;
            Assert.AreEqual("Bravo (Allemagne) — Scientifique — 2 missions — mort au combat",
                CampaignRecruitment.FormatMemorial(state, state.soldiers[1], ClassName), "Mort d'avant l'étape 30 : date inconnue.");
        }

        [Test]
        public void OldSave_WithoutPersonnelListsGetsCandidates()
        {
            var soldiers = new List<(string, string)> { ("Alpha", "Class_Soldat"), ("Charlie", "Class_Jaffa") };
            CampaignState state = CampaignRules.CreateNew(500000, 2027, 3, 1, soldiers);
            state.candidates = null;
            state.incomingRecruits = null;
            state.candidatesMonthIndex = 0;

            Assert.IsTrue(CampaignRecruitment.EnsureCandidates(state, Rules(), new Random(3)));
            Assert.AreEqual(4, state.candidates.Count);
            Assert.IsNotNull(state.incomingRecruits);
            Assert.AreEqual(2, CampaignRecruitment.GetOccupiedBeds(state));
            Assert.AreEqual("Alpha", state.soldiers[0].name, "Les anciens soldats gardent leur nom.");
            Assert.IsFalse(string.IsNullOrEmpty(state.soldiers[0].nationality), "Mais reçoivent une nationalité.");
            Assert.IsTrue(string.IsNullOrEmpty(state.soldiers[0].formerGod), "Un Terrien n'a pas de dieu.");
            Assert.IsTrue(string.IsNullOrEmpty(state.soldiers[1].nationality), "Un Jaffa n'a pas de nationalité terrienne…");
            Assert.IsFalse(string.IsNullOrEmpty(state.soldiers[1].formerGod), "… mais le dieu qu'il servait.");
        }

        [Test]
        public void NewCampaign_StartingSoldiersGetRandomNamesAndNationalities()
        {
            SoldierClassData soldier = ClassAsset("Class_Soldat", SoldierOrigin.Earth);
            SoldierClassData jaffa = ClassAsset("Class_Jaffa", SoldierOrigin.Jaffa);
            var settings = ScriptableObject.CreateInstance<CampaignSettings>();
            created.Add(settings);
            settings.Configure(1000000, 2027, 1, 1, new[]
            {
                new CampaignSettings.StartingSoldier("Alpha", soldier), new CampaignSettings.StartingSoldier("Bravo", soldier),
                new CampaignSettings.StartingSoldier("Charlie", jaffa), new CampaignSettings.StartingSoldier("Delta", soldier)
            }, new[] { soldier, jaffa }, 4);

            CampaignState state = CampaignRules.CreateNew(settings, new Random(11));

            Assert.AreEqual(4, state.soldiers.Count);
            var names = new HashSet<string>();
            for (int i = 0; i < state.soldiers.Count; i++)
            {
                SoldierRecord record = state.soldiers[i];
                Assert.IsTrue(names.Add(record.name), "Noms tous différents.");
                if (i == 2)
                {
                    Assert.AreEqual("Class_Jaffa", record.classId, "La classe des réglages est gardée.");
                    Assert.IsTrue(string.IsNullOrEmpty(record.nationality), "Pas de nationalité terrienne.");
                    Assert.IsFalse(string.IsNullOrEmpty(record.formerGod), "Le dieu servi avant de rejoindre la Terre.");
                    StringAssert.Contains("(ancien serviteur de " + record.formerGod + ")",
                        CampaignRecruitment.FormatSoldier(record, ClassName));
                    StringAssert.Contains("'", record.name, "Nom jaffa : « Kel'dan ».");
                    StringAssert.DoesNotContain(" ", record.name);
                }
                else
                {
                    Assert.AreEqual("Class_Soldat", record.classId);
                    Assert.IsFalse(string.IsNullOrEmpty(record.nationality));
                    Assert.IsTrue(string.IsNullOrEmpty(record.formerGod));
                    StringAssert.Contains(" ", record.name, "Prénom et nom.");
                }
            }
            CollectionAssert.DoesNotContain(names, "Alpha", "Les noms des réglages ne servent plus.");
        }

        [Test]
        public void Names_FitTheLimitAndStayUnique()
        {
            Assert.LessOrEqual(SoldierNames.LongestEarthName(), CampaignRecruitment.MaxNameLength);
            var random = new Random(4);
            var taken = new HashSet<string>();
            var countries = new HashSet<string>();
            for (int i = 0; i < 300; i++)
            {
                SoldierIdentity identity = SoldierNames.Generate(random, taken);
                Assert.IsTrue(taken.Add(identity.Name), "Jamais un nom déjà pris : " + identity.Name);
                countries.Add(identity.Nationality);
            }
            Assert.AreEqual(SoldierNames.CountryCount, countries.Count, "Toutes les nationalités sortent.");
            Assert.AreEqual("Lucas Moreau (France)", CampaignRecruitment.FormatName("Lucas Moreau", "France"));
            Assert.AreEqual("Kor'val (ancien serviteur de Sobek)", CampaignRecruitment.FormatName("Kor'val", string.Empty, "Sobek"));

            var gods = new HashSet<string>();
            for (int i = 0; i < 100; i++)
            {
                SoldierIdentity jaffa = SoldierNames.Generate(random, taken, SoldierOrigin.Jaffa);
                Assert.AreEqual(string.Empty, jaffa.Nationality);
                gods.Add(jaffa.FormerGod);
            }
            Assert.AreEqual(SoldierNames.GodCount, gods.Count, "Tous les dieux sortent.");
        }

        [Test]
        public void Texts_SoldiersCandidatesBedsAndInfo()
        {
            CampaignState state = NewState();
            state.soldiers[0].nationality = "Japon";
            Assert.AreEqual("Alpha (Japon) — Soldat — 0 mission", CampaignRecruitment.FormatSoldier(state.soldiers[0], ClassName));
            state.soldiers[0].missions = 3;
            state.soldiers[0].nationality = string.Empty;
            Assert.AreEqual("Alpha — Soldat — 3 missions", CampaignRecruitment.FormatSoldier(state.soldiers[0], ClassName), "Nationalité inconnue.");
            Assert.AreEqual("Lits : 6 / 8", CampaignRecruitment.FormatBeds(state, 8));

            var candidate = new RecruitCandidate { name = "Lucas Moreau", classId = "Class_Archeologue", nationality = "France" };
            Assert.AreEqual("Lucas Moreau (France) — Archeologue", CampaignRecruitment.FormatCandidate(candidate, ClassName));
            state.candidates.Insert(0, candidate);
            CampaignRecruitment.TryRecruit(state, 0, Rules(), 8);
            Assert.AreEqual("Lits : 7 / 8 (dont 1 recrue en route)", CampaignRecruitment.FormatBeds(state, 8));
            Assert.AreEqual("Lucas Moreau (France) — Archeologue — arrive dans 3 j", CampaignRecruitment.FormatIncoming(state.incomingRecruits[0], ClassName));
            Assert.AreEqual("Recrue : Lucas Moreau — 3 j", ProjectsHud.FormatIncomingRecruits(state.incomingRecruits));
            Assert.AreEqual(string.Empty, ProjectsHud.FormatIncomingRecruits(null));

            Assert.AreEqual("Prix d'une recrue : 25 000 $ — arrivée à la base en 3 j\nNouveaux candidats le 1 février 2027",
                CampaignRecruitment.FormatRecruitmentInfo(state, Rules()));
            Assert.AreEqual("Plus de lit libre : construisez une caserne.", CampaignRecruitment.FormatCheck(RecruitCheck.NoFreeBed));
            Assert.AreEqual("Budget insuffisant.", CampaignRecruitment.FormatCheck(RecruitCheck.NotEnoughBudget));
        }
    }
}
