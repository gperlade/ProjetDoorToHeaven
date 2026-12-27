using System.Collections.Generic;
using DoorToHeaven.Campaign;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Décisions du commandant (étape 65) : arrivée, choix, risque, effets, textes, et contenu des fichiers du projet.</summary>
    public sealed class DecisionTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void Cleanup()
        {
            created.ForEach(Object.DestroyImmediate);
            created.Clear();
        }

        private CampaignDecisionData Decision(string id, int minDay, params DecisionOption[] options)
        {
            var decision = ScriptableObject.CreateInstance<CampaignDecisionData>();
            decision.name = id;
            decision.Configure("Titre " + id, "Texte " + id, minDay, options);
            created.Add(decision);
            return decision;
        }

        private static DecisionOption Free(string label) => new DecisionOption { label = label, successText = "Fin." };

        private static StoryRules Story(params CampaignDecisionData[] decisions)
        {
            return new StoryRules(null, 8, 12, 20, 1, decisions: new DecisionRules { Decisions = decisions });
        }

        private static CampaignState NewState()
        {
            CampaignState state = CampaignRules.CreateNew(100000, 2027, 1, 1, new List<(string, string)> { ("Alpha", "Class_Soldat"), ("Bravo", "Class_Jaffa") });
            state.storyInitialized = true;
            state.confidence = 50;
            return state;
        }

        [Test]
        public void TheyArriveOneByOne_NeverTwice_UntilAllAreSeen()
        {
            CampaignState state = NewState();
            StoryRules story = Story(Decision("A", 0, Free("OUI"), Free("NON")), Decision("B", 0, Free("OUI"), Free("NON")), Decision("Tard", 500, Free("OUI"), Free("NON")));
            var random = new Random(5);
            var order = new List<string>();
            int firstDay = -1;
            for (int hour = 0; hour < 24 * 80; hour++)
            {
                CampaignRules.AdvanceHours(state, 1, null, story: story);
                CampaignDecisionData pending = CampaignDecisions.GetPending(state, story);
                if (pending != null)
                {
                    firstDay = firstDay < 0 ? state.day : firstDay;
                    order.Add(pending.name);
                    Assert.IsTrue(CampaignDecisions.Choose(state, 1, story, random));
                }
                state.storyNews.Clear();
            }
            Assert.That(firstDay, Is.InRange(8, 13));
            Assert.That(order.Count, Is.InRange(4, 6));
            for (int i = 1; i < order.Count; i++)
            {
                Assert.AreNotEqual(order[i - 1], order[i], "jamais deux fois de suite");
            }
            CollectionAssert.DoesNotContain(order, "Tard");
        }

        [Test]
        public void TheChoice_IsPaid_AndChangesTheCampaign()
        {
            CampaignState state = NewState();
            state.naquadah = 3;
            state.invasionPoints = 24 * 8 * 3;
            var option = new DecisionOption { label = "PAYER", costBudget = 40000, costNaquadah = 2, successText = "Bien.",
                success = new DecisionEffects { confidence = 6, trinium = 4, invasion = -1, wounded = 1 } };
            var expensive = new DecisionOption { label = "TROP CHER", costBudget = 900000 };
            StoryRules story = Story(Decision("A", 0, option, expensive, Free("NON")));
            state.storyNews.Add(new StoryNews { type = StoryNewsType.Decision, detail = "A" });
            string body = StoryText.FormatNewsBody(state.storyNews[0], state, story);
            Assert.AreEqual("TITRE A", StoryText.FormatNewsTitle(state.storyNews[0], story));
            StringAssert.Contains("PAYER</color></b> — coût : 40 000 $, 2 naquadah. Confiance +6, trinium +4, préparatifs de l'invasion −1 cran, 1 blessé.", body);
            StringAssert.Contains("(moyens insuffisants)", body);
            StringAssert.Contains("NON</color></b> — Rien ne change.", body);
            Assert.IsFalse(CampaignDecisions.Choose(state, 1, story));
            Assert.IsFalse(CampaignDecisions.Choose(state, 7, story));
            Assert.IsTrue(CampaignDecisions.Choose(state, 0, story, new Random(1)));
            Assert.AreEqual(60000, state.budget);
            Assert.AreEqual(1, state.naquadah);
            Assert.AreEqual(4, state.trinium);
            Assert.AreEqual(56, state.confidence);
            Assert.AreEqual(24 * 8 * 2, state.invasionPoints);
            Assert.AreEqual(1, state.soldiers.FindAll(soldier => soldier.status == SoldierStatus.Wounded).Count);
            Assert.IsNull(CampaignDecisions.GetPending(state, story), "on ne choisit qu'une fois");
            Assert.AreEqual("TITRE A", StoryText.FormatNewsTitle(state.storyNews[0], story));
            string result = StoryText.FormatNewsBody(state.storyNews[0], state, story);
            StringAssert.StartsWith("Bien.\n\nConfiance +6", result);
            StringAssert.Contains("blessure à soigner", result);
        }

        [Test]
        public void ARequestForWeapons_WaitsForTheArmory_AndTakesThemFromIt()
        {
            var zat = AssetDatabase.LoadAssetAtPath<DoorToHeaven.Combat.WeaponData>("Assets/Data/Weapons/Weapon_Zat.asset");
            var give = new DecisionOption { label = "DONNER", costWeapon = zat, costWeaponCount = 2, successText = "Merci.",
                success = new DecisionEffects { budget = 45000, labDays = 3 } };
            StoryRules story = Story(Decision("A", 0, give, Free("NON")));
            CampaignState state = NewState();
            state.soldiers[0].sidearmId = "Weapon_Zat"; // celui d'un soldat ne compte pas
            CampaignArmory.AddStock(state, "Weapon_Zat", 1);
            state.decisions.hoursLeft = 1;
            CampaignDecisions.Progress(state, 1, story, new Random(1));
            Assert.IsFalse(state.storyNews.Exists(news => news.type == StoryNewsType.Decision), "un seul zat en réserve : personne ne demande rien");

            CampaignArmory.AddStock(state, "Weapon_Zat", 2);
            state.decisions.hoursLeft = 1;
            CampaignDecisions.Progress(state, 1, story, new Random(1));
            Assert.IsNotNull(CampaignDecisions.GetPending(state, story));
            StringAssert.Contains("coût : Zat'nik'tel × 2. Budget +45 000 $, travail de laboratoire +3 j.", StoryText.FormatNewsBody(state.storyNews[0], state, story));
            Assert.IsTrue(CampaignDecisions.Choose(state, 0, story, new Random(1)));
            Assert.AreEqual(1, CampaignArmory.GetStock(state, "Weapon_Zat"));
            Assert.AreEqual(145000, state.budget);
            Assert.AreEqual(3 * 24 * CampaignResearch.PointsPerHour, state.studyPoints);
        }

        [Test]
        public void ARisk_IsShown_AndCanGoWrong()
        {
            var option = new DecisionOption { label = "TENTER", riskPercent = 40, success = new DecisionEffects { budget = 1000 }, failure = new DecisionEffects { confidence = -5 }, failureText = "Raté." };
            StringAssert.Contains("60 % : budget +1 000 $ ; 40 % : confiance −5.", CampaignDecisions.FormatOption(NewState(), option));
            StoryRules story = Story(Decision("A", 0, option));
            var random = new Random(12);
            int failures = 0;
            for (int i = 0; i < 200; i++)
            {
                CampaignState state = NewState();
                state.storyNews.Add(new StoryNews { type = StoryNewsType.Decision, detail = "A" });
                CampaignDecisions.Choose(state, 0, story, random);
                failures += state.confidence == 45 ? 1 : 0;
                Assert.AreEqual(state.confidence == 45 ? 100000 : 101000, state.budget);
            }
            Assert.That(failures, Is.InRange(60, 100));
        }

        [Test]
        public void ARemovedFile_NeverBlocksTheGame()
        {
            CampaignState state = NewState();
            StoryRules story = Story(Decision("A", 0, Free("OUI")));
            state.storyNews.Add(new StoryNews { type = StoryNewsType.Decision, detail = "Effacée" });
            Assert.IsNull(CampaignDecisions.GetPending(state, story));
            Assert.AreEqual("DÉCISION", StoryText.FormatNewsTitle(state.storyNews[0], story));
            Assert.IsNotEmpty(StoryText.FormatNewsBody(state.storyNews[0], state, story));
            CampaignRules.AdvanceHours(state, 24 * 40, null, story: new StoryRules(null, 8, 12, 20, 1));
            Assert.AreEqual(0, state.decisions.hoursLeft, "sans règle, rien n'arrive");
        }

        // ------------------------------------------------------------------
        // Décisions personnelles (étape 161)
        // ------------------------------------------------------------------

        private static DecisionSubject[] Subjects => (DecisionSubject[])System.Enum.GetValues(typeof(DecisionSubject));

        [Test]
        public void ASubject_IsTheRightSoldier()
        {
            CampaignState state = NewState();
            SoldierRecord alpha = state.soldiers[0];
            SoldierRecord bravo = state.soldiers[1];
            bravo.formerGod = "Montu";
            SoldierRecord third = CampaignRules.AddSoldier(state, "Charlie", "Class_Soldat");
            var random = new Random(3);
            foreach (DecisionSubject subject in Subjects)
            {
                Assert.IsNull(DecisionSubjects.Find(state, subject, random), "aucune mission : " + subject);
            }

            alpha.missions = 6;
            third.missions = 9;
            bravo.missions = 2;
            alpha.fatigueHours = 24 * 6;
            third.fatigueHours = 24 * 3;
            bravo.fatigueHours = 24 * 9;
            Assert.AreSame(third, DecisionSubjects.Find(state, DecisionSubject.Veteran, random));
            Assert.AreSame(alpha, DecisionSubjects.Find(state, DecisionSubject.Tired, random), "un Terrien, et le plus fatigué");
            Assert.AreSame(bravo, DecisionSubjects.Find(state, DecisionSubject.Jaffa, random));
            third.hardened = true;
            Assert.AreSame(alpha, DecisionSubjects.Find(state, DecisionSubject.Haunted, random), "pas quelqu'un d'endurci");
            alpha.status = SoldierStatus.Wounded;
            Assert.IsNull(DecisionSubjects.Find(state, DecisionSubject.Haunted, random), "il faut être disponible");
        }

        [Test]
        public void APersonalDecision_WaitsForASoldier_ThenNamesThem()
        {
            CampaignState state = NewState();
            CampaignDecisionData personal = Decision("P", 0,
                new DecisionOption { label = "OUI", success = new DecisionEffects { soldierRestDays = -2 }, successText = "{soldat} sourit." }, Free("NON"));
            personal.Configure("Titre", "Parlons de {soldat}.", 0, personal.Options);
            personal.ConfigureSubject(DecisionSubject.Fighter);
            StoryRules story = Story(personal);
            CampaignRules.AdvanceHours(state, 24 * 30, null, story: story);
            Assert.IsNull(CampaignDecisions.GetPending(state, story), "personne n'a encore combattu");

            state.soldiers[1].missions = 1;
            for (int day = 0; day < 40 && CampaignDecisions.GetPending(state, story) == null; day++)
            {
                CampaignRules.AdvanceHours(state, 24, null, story: story);
            }
            Assert.AreSame(personal, CampaignDecisions.GetPending(state, story));
            Assert.AreEqual(state.soldiers[1].id, state.storyNews[0].soldierId);
            string body = StoryText.FormatNewsBody(state.storyNews[0], state, story);
            StringAssert.StartsWith("Parlons de Bravo.", body);
            StringAssert.Contains("Bravo : 2 jours de repos rattrapés", body);
            Assert.IsTrue(CampaignDecisions.Choose(state, 0, story, new Random(1)));
            StringAssert.StartsWith("Bravo sourit.", StoryText.FormatNewsBody(state.storyNews[0], state, story));
        }

        [Test]
        public void TheEffectsOnASoldier_TouchOnlyThem()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            StoryRules story = settings.StoryRules;
            CampaignState state = NewState();
            SoldierRecord alpha = state.soldiers[0];
            SoldierRecord bravo = state.soldiers[1];
            alpha.fatigueHours = bravo.fatigueHours = 24 * 10;
            var random = new Random(1);
            string text = CampaignDecisions.Apply(state, new DecisionEffects { soldierRestDays = -4, soldierHardened = true, soldierExperience = 5 }, story, story.Decisions, random, alpha);
            Assert.AreEqual(24 * 6, alpha.fatigueHours);
            Assert.AreEqual(24 * 10, bravo.fatigueHours);
            Assert.IsTrue(alpha.hardened);
            Assert.IsFalse(bravo.hardened);
            Assert.AreEqual(5, alpha.xp);
            StringAssert.Contains("4 jours de repos rattrapés", text);
            StringAssert.Contains("endurci", text);
            StringAssert.Contains("+5 XP", text);

            text = CampaignDecisions.Apply(state, new DecisionEffects { restDays = -20 }, story, story.Decisions, random);
            Assert.AreEqual(0, alpha.fatigueHours + bravo.fatigueHours, "jamais en dessous de zéro");
            Assert.AreEqual("20 jours de repos rattrapés pour chaque soldat disponible", text);
            for (int i = 0; i < 2; i++)
            {
                CampaignDecisions.Apply(state, new DecisionEffects { soldierRestDays = 20 }, story, story.Decisions, random, alpha);
            }
            Assert.AreEqual(settings.MedicalRules.Fatigue.MaxHours, alpha.fatigueHours, "jamais au-delà du maximum");
            CampaignDecisions.Apply(state, new DecisionEffects { soldierWounded = true }, story, story.Decisions, random, bravo);
            Assert.AreEqual(SoldierStatus.Wounded, bravo.status);
            Assert.AreEqual(SoldierStatus.Active, alpha.status);
        }

        [Test]
        public void EveryDecisionOfTheProject_IsComplete_AndLeavesAFreeChoice()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            Assert.GreaterOrEqual(settings.Decisions.Length, 31);
            var poor = new CampaignState();
            foreach (CampaignDecisionData decision in settings.Decisions)
            {
                Assert.IsNotNull(decision);
                Assert.IsNotEmpty(decision.Title);
                Assert.That(decision.Text.Length, Is.InRange(80, 420), decision.name);
                Assert.AreEqual(2, decision.Options.Length, decision.name);
                Assert.IsTrue(System.Array.Exists(decision.Options, option => CampaignDecisions.CanAfford(poor, option)), decision.name);
                bool personal = decision.Subject != DecisionSubject.None; // étape 161
                Assert.AreEqual(personal, decision.Text.Contains(DecisionSubjects.Placeholder), decision.name);
                foreach (DecisionOption option in decision.Options)
                {
                    Assert.AreEqual(option.costWeapon != null, option.costWeaponCount > 0, decision.name); // étape 170
                    foreach (DecisionEffects effects in new[] { option.success, option.failure })
                    {
                        Assert.IsTrue(personal || (effects.soldierRestDays == 0 && effects.soldierExperience == 0 && !effects.soldierHardened && !effects.soldierWounded), decision.name);
                    }
                    Assert.IsTrue(personal || !(option.successText + option.failureText).Contains("{"), decision.name);
                    Assert.That(option.label.Length, Is.InRange(3, 22), decision.name);
                    Assert.IsNotEmpty(option.successText, decision.name);
                    Assert.AreEqual(option.riskPercent > 0, option.failureText.Length > 0, decision.name);
                    Assert.IsTrue(option.success.weaponCount == 0 || option.success.weapon != null, decision.name);
                    Assert.IsTrue(option.success.volunteerClassId.Length == 0 || settings.FindClass(option.success.volunteerClassId) != null, decision.name);
                }
            }
        }
    }
}
