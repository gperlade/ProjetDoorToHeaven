using System;
using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Campaign.Testing;
using DoorToHeaven.Core;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Fenêtres de la base avec une campagne très chargée (étape 158) : aucun texte ne sort de sa fenêtre ni ne passe sous un bouton.
    /// </summary>
    public sealed class TextFitPlayModeTests : MissionPlayModeTestBase
    {
        /// <summary>Outils de la fenêtre ESSAIS qui remplissent la campagne (début de leur nom).</summary>
        private static readonly string[] Fillers =
        {
            "+500", "+30 naquadah", "+10 points", "Objets", "Armes, armures", "M.A.L.P.", "Sarcophage", "+1 spécialiste", "Avant-poste", "Toutes les recherches",
            "Blesser", "Épuiser", "Donner une séquelle", "Un grade", "Un grade", "Un grade", "Former", "Tous porteurs", "Un prisonnier", "Toutes les fiches",
            "Village à défendre", "Ha'tak", "Monde des", "Opération", "Commencer une piste", "Ouvrir le comptoir"
        };

        private readonly List<string> defects = new List<string>();

        private IEnumerator Check(string where)
        {
            yield return null; // la mise en page se fait en fin d'image
            Canvas.ForceUpdateCanvases();
            TextFitChecker.Collect(where, defects);
        }

        private static void Press(string button)
        {
            GameObject found = GameObject.Find(button);
            if (found != null)
            {
                found.GetComponent<Button>().onClick.Invoke();
            }
        }

        private static CampaignState FillCampaign(CampaignSettings settings)
        {
            CampaignState state = CampaignSession.Current;
            state.day = 40;
            foreach (string label in Fillers)
            {
                foreach (IReadOnlyList<TestTool> column in new IReadOnlyList<TestTool>[] { CampaignTestTools.Resources, CampaignTestTools.Soldiers, CampaignTestTools.Events })
                {
                    foreach (TestTool tool in column)
                    {
                        if (tool.Label.StartsWith(label, StringComparison.Ordinal))
                        {
                            tool.Run(state, settings);
                        }
                    }
                }
            }
            foreach (RoomType type in Enum.GetValues(typeof(RoomType)))
            {
                if (settings.FundingRules.RoomData(type) != null && !state.facility.rooms.Exists(room => room.type == type))
                {
                    state.facility.rooms.Add(new BaseRoomRecord(type, 2, 3, 1));
                }
            }
            CampaignExpedition.Progress(state, 1, settings.StoryRules); // la liste des expéditions s'ouvre
            state.lastFundedMonthIndex = CampaignFunding.GetMonthIndex(state.CurrentDate);
            CampaignGoals.Set(state, settings.StoryRules.Goals.Find(GoalType.Research), GoalReward.Specialist);
            state.pendingReports.Clear();
            state.storyNews.Clear();
            return state;
        }

        [UnityTest]
        public IEnumerator TheWindowsOfTheBase_HoldTheirTexts()
        {
            defects.Clear();
            GameOptionsStore.UseForTests(new GameOptions { showTips = false });
            CampaignSession.End();
            yield return LoadBase();
            var settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            CampaignState state = FillCampaign(settings);
            yield return LoadBase();
            yield return Check("BASE");

            var personnel = Object.FindAnyObjectByType<PersonnelHud>();
            personnel.Open();
            Assert.IsTrue(personnel.IsOpen, "personnel");
            yield return Check("PERSONNEL");
            Press("RecruitTab");
            yield return Check("RECRUTEMENT");
            Press("HistoryTab");
            yield return Check("HISTORIQUE");
            Press("SoldiersTab");
            var sheet = Object.FindAnyObjectByType<SoldierSheetHud>();
            for (int i = 0; i < 4; i++)
            {
                sheet.Open(state.soldiers[i].id);
                yield return Check("FICHE " + (i + 1));
            }
            // Parcours (étape 166) : une longue carrière, ouverte depuis la fiche.
            for (int i = 0; i < 40; i++)
            {
                state.soldiers[0].diary.events.Add(new SoldierEvent { type = SoldierEventType.Paired, day = i * 9, detail = "Emiliano « Boomerang » Hernández" });
            }
            // Gène des Anciens (étape 132) : la même fiche montre les pouvoirs ; le soldat a aussi de quoi être réentraîné.
            SoldierRecord carrier = state.soldiers[1];
            Assert.AreEqual(AncientGeneStatus.Carrier, carrier.gene);
            while (CampaignProgression.TryChooseSkill(carrier, true, settings.ProgressionRules))
            {
            }
            sheet.Open(carrier.id);
            yield return Check("FICHE RÉENTRAÎNEMENT");
            sheet.AncientToggle.onClick.Invoke();
            yield return Check("FICHE ANCIENS");
            sheet.Open(state.soldiers[0].id);
            sheet.StoryButton.onClick.Invoke();
            Assert.IsTrue(personnel.StoryWindow.IsOpen, "parcours");
            yield return Check("PARCOURS");
            personnel.StoryWindow.Close();
            sheet.Close();
            personnel.Close();

            var technology = Object.FindAnyObjectByType<TechnologyHud>();
            technology.Open();
            Assert.IsTrue(technology.IsOpen, "technology");
            yield return Check("RECHERCHE");
            Press("TechnologyTab1");
            yield return Check("ENTRAÎNEMENT");
            technology.Close();
            var workshop = Object.FindAnyObjectByType<WorkshopHud>();
            workshop.Open();
            Assert.IsTrue(workshop.IsOpen, "workshop");
            yield return Check("ATELIER");
            foreach (WorkshopRecipe recipe in settings.TechnologyRules.Recipes)
            {
                workshop.Select(recipe);
                yield return Check("ATELIER " + recipe.DisplayName);
            }
            workshop.Close();
            var trade = Object.FindAnyObjectByType<TradeHud>();
            trade.Open();
            Assert.IsTrue(trade.IsOpen, "trade");
            yield return Check("COMPTOIR");
            trade.Close();
            var expedition = Object.FindAnyObjectByType<ExpeditionHud>();
            expedition.Open();
            Assert.IsTrue(expedition.IsOpen, "expedition");
            yield return Check("EXPÉDITIONS");
            expedition.Close();
            foreach (ExpeditionType type in System.Enum.GetValues(typeof(ExpeditionType)))
            {
                state.expedition.active = new ExpeditionOffer { type = type, world = "G9N-638" };
                state.expedition.hoursLeft = 26; // l'équipe est partie : « retour dans 1 j 2 h » (étape 173)
                expedition.Open();
                yield return Check("EXPÉDITION EN COURS " + type);
                expedition.Close();
            }
            state.expedition.hoursLeft = 0;
            var alliances = Object.FindAnyObjectByType<AllianceHud>();
            alliances.Open();
            Assert.IsTrue(alliances.IsOpen, "alliances");
            yield return Check("ALLIANCES");
            Press("AlliancePageButton");
            yield return Check("MONDES ALLIÉS");
            alliances.Close();

            var journal = Object.FindAnyObjectByType<StoryHud>();
            journal.Open();
            Assert.IsTrue(journal.IsOpen, "journal");
            yield return Check("JOURNAL");
            Press("StoryTab_Enemies");
            yield return Check("ENNEMIS");
            journal.Close();
            var gate = Object.FindAnyObjectByType<GateScreenHud>();
            gate.Open();
            Assert.IsTrue(gate.IsOpen, "gate");
            yield return Check("PORTE");
            gate.Close();
            var preparation = Object.FindAnyObjectByType<SquadPreparationHud>();
            preparation.Open();
            Assert.IsTrue(preparation.IsOpen, "preparation");
            yield return Check("PRÉPARATION");
            Press("SquadSlot2");
            yield return Check("ÉQUIPEMENT");
            preparation.Close();
            CampaignSession.End();
            Assert.IsEmpty(defects, string.Join("\n", defects));
        }

        [UnityTest]
        public IEnumerator ThePrometheus_NewsHoldTheirTexts()
        {
            defects.Clear();
            GameOptionsStore.UseForTests(new GameOptions { showTips = false });
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            var hud = Object.FindAnyObjectByType<FundingReportHud>();
            state.storyChapter = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0].StoryRules.Chapters.Count - 1;
            foreach (StoryNews news in new[]
            {
                new StoryNews { type = StoryNewsType.Prometheus, chapter = CampaignPrometheus.Hull }, new StoryNews { type = StoryNewsType.Prometheus, chapter = CampaignPrometheus.Engines },
                new StoryNews { type = StoryNewsType.Prometheus, chapter = CampaignPrometheus.Weapons }, new StoryNews { type = StoryNewsType.PrometheusBattle, chapter = 6 },
                new StoryNews { type = StoryNewsType.Finale }
            })
            {
                state.storyNews.Clear();
                state.storyNews.Add(news);
                hud.Show();
                yield return Check("PROMÉTHÉE " + news.type + " " + news.chapter);
                ContinueNews();
                yield return null;
            }
            // Dernier chapitre (étape 165) : l'objectif du bandeau, puis la liste des alliés sous le texte du journal.
            yield return Check("BASE, DERNIER CHAPITRE");
            var journal = Object.FindAnyObjectByType<StoryHud>();
            journal.Open();
            yield return Check("JOURNAL, DERNIER CHAPITRE");
            journal.Close();
            CampaignSession.End();
            Assert.IsEmpty(defects, string.Join("\n", defects));
        }

        [UnityTest]
        public IEnumerator TheDecisions_HoldTheirTexts()
        {
            defects.Clear();
            GameOptionsStore.UseForTests(new GameOptions { showTips = false });
            CampaignSession.End();
            yield return LoadBase();
            var settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            CampaignState state = CampaignSession.Current;
            state.soldiers[0].name = "Maximilien Vandenberghe-Delacroix";
            var hud = Object.FindAnyObjectByType<FundingReportHud>();
            foreach (CampaignDecisionData decision in settings.Decisions)
            {
                state.storyNews.Clear();
                state.storyNews.Add(new StoryNews { type = StoryNewsType.Decision, detail = decision.name, soldierId = state.soldiers[0].id });
                hud.Show();
                yield return Check(decision.name);
            }
            CampaignSession.End();
            Assert.IsEmpty(defects, string.Join("\n", defects));
        }

        /// <summary>Étape 171 : chaque étape de chaque piste, dans la fenêtre des nouvelles puis dans celle de la porte.</summary>
        [UnityTest]
        public IEnumerator TheTrails_HoldTheirTexts()
        {
            defects.Clear();
            GameOptionsStore.UseForTests(new GameOptions { showTips = false });
            CampaignSession.End();
            yield return LoadBase();
            var settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            CampaignState state = CampaignSession.Current;
            var hud = Object.FindAnyObjectByType<FundingReportHud>();
            var gate = Object.FindAnyObjectByType<GateScreenHud>();
            foreach (TrailData trail in settings.Trails)
            {
                state.storyNews.Clear();
                CampaignTrails.Begin(state, trail, settings.DiscoveryRules, new System.Random(3));
                for (int i = 0; i < trail.Steps.Length; i++)
                {
                    state.storyNews.Clear();
                    state.trail.step = i;
                    state.trail.mission = trail.Steps[i].mission;
                    state.trail.extraThreat = trail.Steps[i].extraThreat;
                    state.trail.address.description = trail.Steps[i].place;
                    state.storyNews.Add(new StoryNews { type = StoryNewsType.TrailStep, detail = trail.name, chapter = i });
                    hud.Show();
                    yield return Check($"{trail.name}, étape {i + 1}");
                    ContinueNews();
                    yield return null;
                    gate.Open(state.trail.address.designation);
                    yield return Check($"PORTE, {trail.name}, étape {i + 1}");
                    gate.Close();
                }
            }
            CampaignSession.End();
            Assert.IsEmpty(defects, string.Join("\n", defects));
        }

        [UnityTest]
        public IEnumerator TheReports_HoldTheirTexts()
        {
            defects.Clear();
            GameOptionsStore.UseForTests(new GameOptions { showTips = false });
            CampaignSession.End();
            yield return LoadBase();
            var settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            CampaignState state = CampaignSession.Current;
            var month = new FundingReport
            {
                year = 2027, month = 5, victories = 3, defeats = 2, deaths = 1, confidence = 20, funding = 300000, guaranteedPercent = 40, operation = "Guerre des nerfs",
                operationLoss = 20, directiveBonus = 15, soldiers = 14, pay = 70000, negativeReports = 1, treaties = 4, treatyNaquadah = 6, treatyTrinium = 5,
                missedGoal = "envoyer une équipe sur 2 mondes nouveaux (1/2)", newGoal = "terminer 2 projets de recherche ou d'entraînement",
                newGoalReward = "un spécialiste civil, confiance +3"
            };
            foreach (RoomType type in Enum.GetValues(typeof(RoomType)))
            {
                if (settings.FundingRules.RoomData(type) != null)
                {
                    month.upkeep.Add(new UpkeepLine { roomType = type, count = 2, cost = 40000 });
                }
            }
            state.pendingReports.Add(month);
            Object.FindAnyObjectByType<FundingReportHud>().Show();
            yield return Check("BILAN MENSUEL");
            ContinueNews();

            var report = new MissionReport
            {
                victory = true, turns = 14, destination = "P3X-158", missionType = MissionType.Study, naquadah = 5, trinium = 7, cacheNaquadah = 3, cacheTrinium = 2,
                giftNaquadah = 12, giftTrinium = 12, slabsRead = 3, studyDays = 6, shipTaken = true, gliderWreck = true, sarcophagusFound = true,
                treatyNews = "Traité signé : les Mineurs de ce monde enverront 3 naquadah par mois.", allianceNews = "Tok'ra : +2 points. Jaffas libres : +1 point.",
                prisonerNews = "Prisonniers : Officier jaffa, Prêtre goa'uld (cellules du poste de sécurité)", operationStopped = "Guerre des nerfs",
                goalNews = "Objectif du mois : réussir 3 missions (2/3)"
            };
            foreach (SoldierRecord soldier in state.soldiers)
            {
                report.sentSoldierIds.Add(soldier.id);
                report.soldierResults.Add(new SoldierMissionResult { soldierId = soldier.id, kills = 2, missingHealth = 3, downed = true });
            }
            state.lastMission = report;
            state.missionReportPending = true;
            yield return LoadBase(false);
            Assert.IsTrue(GameObject.Find("MissionReportContinueButton") != null, "le rapport est ouvert");
            yield return Check("RAPPORT DE MISSION");
            CampaignSession.End();
            Assert.IsEmpty(defects, string.Join("\n", defects));
        }
    }
}
