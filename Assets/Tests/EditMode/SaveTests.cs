using System;
using System.Collections.Generic;
using System.IO;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Tests de la sauvegarde et du chargement (étape 36, modèle XCOM 2) : moments des sauvegardes automatiques, règles de
    /// l'Ironman, noms, fichiers (manuelle, automatique, rapide, Ironman), rotation des sauvegardes automatiques, suppression,
    /// conversion des anciens emplacements, session (point de sauvegarde, mission rechargée, mission recommencée), textes et réglages.
    /// Chaque test écrit dans un dossier temporaire, effacé à la fin.
    /// </summary>
    public sealed class SaveTests
    {
        private string folder;
        private CampaignSaveSystem saves;

        [SetUp]
        public void CreateFolder()
        {
            folder = Path.Combine(Path.GetTempPath(), "DoorToHeavenSaveTests_" + Guid.NewGuid().ToString("N"));
            saves = new CampaignSaveSystem(folder);
        }

        [TearDown]
        public void DeleteFolder()
        {
            CampaignSession.End();
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }

        private static CampaignState NewCampaign(int campaignId = 0)
        {
            var soldiers = new List<(string, string)> { ("Alpha", "Class_Soldat"), ("Bravo", "Class_Jaffa"), ("Charlie", "Class_Soldat") };
            CampaignState state = CampaignRules.CreateNew(1000000, 2027, 1, 4, soldiers);
            state.campaignId = campaignId;
            return state;
        }

        private int CountFiles()
        {
            return Directory.Exists(folder) ? Directory.GetFiles(folder, "*.json").Length : 0;
        }

        // ------------------------------------------------------------------
        // Règles
        // ------------------------------------------------------------------

        [Test]
        public void Policy_AutosaveOnlyAtKeyMomentsUnlessIronman()
        {
            Assert.IsTrue(SavePolicy.ShouldAutosave(SaveTrigger.CampaignStart, false));
            Assert.IsTrue(SavePolicy.ShouldAutosave(SaveTrigger.MissionStart, false));
            Assert.IsTrue(SavePolicy.ShouldAutosave(SaveTrigger.TurnStart, false));
            Assert.IsTrue(SavePolicy.ShouldAutosave(SaveTrigger.MissionEnd, false));
            Assert.IsTrue(SavePolicy.ShouldAutosave(SaveTrigger.MonthlyReport, false));
            Assert.IsFalse(SavePolicy.ShouldAutosave(SaveTrigger.Change, false), "Partie normale : pas d'écriture à chaque action.");
            Assert.IsFalse(SavePolicy.ShouldAutosave(SaveTrigger.Exit, false), "Partie normale : quitter n'écrit rien (comme XCOM 2).");
            foreach (SaveTrigger trigger in Enum.GetValues(typeof(SaveTrigger)))
            {
                Assert.IsTrue(SavePolicy.ShouldAutosave(trigger, true), "Ironman : écrit à chaque fois (" + trigger + ").");
            }
        }

        [Test]
        public void Policy_ManualSaveAndLoadRules()
        {
            CampaignState state = NewCampaign(1);
            Assert.IsTrue(SavePolicy.CanSaveManually(state));
            Assert.IsTrue(SavePolicy.CanLoadInGame(state));
            Assert.IsFalse(SavePolicy.CanSaveManually(null));

            state.missionInProgress = true;
            Assert.IsFalse(SavePolicy.CanSaveManually(state), "En mission, il faut que le combat puisse être enregistré.");
            Assert.IsTrue(SavePolicy.CanSaveManually(state, true), "Tour du joueur, aucune action en cours.");
            state.missionInProgress = false;
            state.campaignLost = true;
            Assert.IsFalse(SavePolicy.CanSaveManually(state), "Campagne perdue.");
            state.campaignLost = false;
            state.ironman = true;
            Assert.IsFalse(SavePolicy.CanSaveManually(state), "Ironman : pas de sauvegarde manuelle.");
            Assert.IsFalse(SavePolicy.CanLoadInGame(state), "Ironman : pas de chargement en cours de partie.");
        }

        [Test]
        public void Policy_NamesAndLocation()
        {
            Assert.AreEqual("Départ en mission — P3X-774", SavePolicy.FormatAutosaveName(SaveTrigger.MissionStart, " P3X-774 "));
            Assert.AreEqual("Bilan mensuel", SavePolicy.FormatAutosaveName(SaveTrigger.MonthlyReport, null));
            Assert.AreEqual("Début de campagne", SavePolicy.FormatAutosaveName(SaveTrigger.CampaignStart, string.Empty));

            CampaignState state = NewCampaign(1);
            Assert.AreEqual("Sauvegarde du 4 janvier 2027", SavePolicy.DefaultManualName(state));
            Assert.AreEqual("Sauvegarde du 4 janvier 2027", SavePolicy.CleanName("   ", state), "Nom vide : nom proposé.");
            Assert.AreEqual("Avant l'assaut", SavePolicy.CleanName("  Avant l'assaut\n", state));
            Assert.AreEqual(SavePolicy.MaxNameLength, SavePolicy.CleanName(new string('a', 80), state).Length);

            Assert.AreEqual("Base", SavePolicy.FormatLocation(state));
            state.missionInProgress = true;
            state.missionDestination = "P3X-774";
            Assert.AreEqual("En mission : P3X-774", SavePolicy.FormatLocation(state));
            Assert.AreEqual("Combat — P3X-774", SavePolicy.DefaultManualName(state));
            state.missionSnapshot = new MissionSnapshot { version = MissionSnapshot.CurrentVersion, turn = 5 };
            Assert.AreEqual("En mission : P3X-774 (tour 5)", SavePolicy.FormatLocation(state));
            state.missionSnapshot.version = MissionSnapshot.CurrentVersion + 1;
            Assert.AreEqual("En mission : P3X-774", SavePolicy.FormatLocation(state), "Combat écrit par une autre version du jeu : ignoré.");
            Assert.AreEqual("Combat — Tour 5", SavePolicy.FormatAutosaveName(SaveTrigger.TurnStart, "Tour 5"));
        }

        /// <summary>Scène de mission simulée : un combat au tour voulu.</summary>
        private sealed class FakeRecorder : IMissionRecorder
        {
            public bool CanRecord { get; set; } = true;
            public int Turn = 1;

            public MissionSnapshot Record() => new MissionSnapshot { version = MissionSnapshot.CurrentVersion, turn = Turn };
        }

        /// <summary>Étape 55 : le combat est rangé dans la sauvegarde ; une seule sauvegarde de tour par campagne.</summary>
        [Test]
        public void Combat_IsWrittenWithTheCampaign()
        {
            var recorder = new FakeRecorder { Turn = 4 };
            CampaignSession.Begin(NewCampaign(3));
            CampaignSession.BeginMission(new[] { 1 }, "P3X-774");
            Assert.IsFalse(CampaignSession.CanSaveNow, "Scène de mission pas encore ouverte.");
            CampaignSession.MissionRecorder = recorder;
            try
            {
                Assert.IsTrue(CampaignSession.CanSaveNow);
                Assert.IsTrue(CampaignSession.Checkpoint(SaveTrigger.TurnStart, saves, 3, "Tour 4"));
                recorder.Turn = 5;
                Assert.IsTrue(CampaignSession.Checkpoint(SaveTrigger.TurnStart, saves, 3, "Tour 5"));
                Assert.AreEqual(1, saves.ListSaves().Count, "La sauvegarde de tour est remplacée.");

                recorder.CanRecord = false;
                recorder.Turn = 9;
                Assert.IsFalse(CampaignSession.CanSaveNow, "Action en cours.");
                Assert.IsNull(CampaignSession.SaveManual(saves, "Trop tôt"));

                SaveHeader header = saves.GetMostRecent(3, SaveKind.Turn);
                Assert.AreEqual("En mission : P3X-774 (tour 5)", header.location);
                Assert.IsTrue(CampaignSession.Load(saves, header.id));
                Assert.AreEqual(5, CampaignSession.Current.missionSnapshot.turn);
                Assert.IsTrue(CampaignSession.TryRestartMission(out _));
                Assert.IsFalse(MissionSnapshot.HasCombat(CampaignSession.Current.missionSnapshot), "Recommencer : sans le combat.");
            }
            finally
            {
                CampaignSession.MissionRecorder = null;
                CampaignSession.End();
            }
        }

        /// <summary>Recharger ne change pas les dés : la même suite de tirages reprend.</summary>
        [Test]
        public void Combat_RandomResumesTheSameSequence()
        {
            var random = new Combat.CombatRandomSource(77);
            random.Range(0, 100);
            uint state = Combat.CombatRandomSource.GetState(random);
            var expected = new[] { random.Range(0, 100), random.Range(1, 7), random.Range(0, 100) };
            var reloaded = new Combat.CombatRandomSource(1);
            Combat.CombatRandomSource.SetState(reloaded, state);
            CollectionAssert.AreEqual(expected, new[] { reloaded.Range(0, 100), reloaded.Range(1, 7), reloaded.Range(0, 100) });
            Combat.CombatRandomSource.SetState(reloaded, 0u); // non enregistré : rien ne change
            Assert.AreNotEqual(0u, reloaded.State);
        }

        // ------------------------------------------------------------------
        // Fichiers
        // ------------------------------------------------------------------

        [Test]
        public void SaveSystem_QuickIronmanAndOverwriteKeepOneFile()
        {
            CampaignState state = NewCampaign(4);
            SaveHeader quick1 = saves.Save(state, SaveKind.Quick, "Sauvegarde rapide");
            SaveHeader quick2 = saves.Save(state, SaveKind.Quick, "Sauvegarde rapide");
            Assert.AreEqual(quick1.id, quick2.id, "Une seule sauvegarde rapide par campagne.");
            Assert.AreEqual(1, CountFiles());

            SaveHeader manual = saves.Save(state, SaveKind.Manual, "Avant");
            state.budget = 5;
            SaveHeader overwritten = saves.Save(state, SaveKind.Manual, "Après", manual.id);
            Assert.AreEqual(manual.id, overwritten.id, "Écraser garde le même fichier.");
            Assert.AreEqual(2, CountFiles());
            Assert.IsTrue(saves.TryLoad(manual.id, out CampaignState loaded, out SaveHeader header));
            Assert.AreEqual(5, loaded.budget);
            Assert.AreEqual("Après", header.name);
            Assert.IsNull(saves.Save(state, SaveKind.Manual, "X", "inexistante"), "On n'écrase pas une sauvegarde qui n'existe pas.");

            CampaignState ironman = NewCampaign(5);
            ironman.ironman = true;
            saves.Save(ironman, SaveKind.Ironman, "Ironman");
            saves.Save(ironman, SaveKind.Ironman, "Ironman");
            Assert.AreEqual(3, CountFiles(), "Ironman : un seul fichier.");
            Assert.AreEqual(6, saves.GetNextCampaignId(), "Campagne suivante : après la plus grande.");
            Assert.AreEqual(quick1.id, saves.GetMostRecent(4, SaveKind.Quick).id);
        }

        [Test]
        public void SaveSystem_ListIsNewestFirstAndAutosavesAreTrimmed()
        {
            CampaignState first = NewCampaign(1);
            CampaignState second = NewCampaign(2);
            SaveHeader manual = saves.Save(first, SaveKind.Manual, "Manuelle");
            for (int i = 0; i < 5; i++)
            {
                saves.Save(first, SaveKind.Auto, "Auto " + i);
            }
            saves.Save(second, SaveKind.Auto, "Autre campagne");
            saves.Save(second, SaveKind.Auto, "Autre campagne 2");

            List<SaveHeader> list = saves.ListSaves();
            Assert.AreEqual(8, list.Count);
            for (int i = 1; i < list.Count; i++)
            {
                Assert.GreaterOrEqual(list[i - 1].savedAtUtcTicks, list[i].savedAtUtcTicks, "La plus récente en premier.");
            }

            Assert.AreEqual(2, saves.TrimAutosaves(1, 3), "5 sauvegardes automatiques, 3 gardées.");
            list = saves.ListSaves();
            Assert.AreEqual(6, list.Count);
            Assert.IsTrue(list.Exists(h => h.name == "Auto 4") && list.Exists(h => h.name == "Auto 2"), "Les plus récentes sont gardées.");
            Assert.IsFalse(list.Exists(h => h.name == "Auto 0" || h.name == "Auto 1"), "Les plus anciennes sont effacées.");
            Assert.IsTrue(list.Exists(h => h.id == manual.id), "Une sauvegarde manuelle n'est jamais effacée par la rotation.");
            Assert.AreEqual(2, list.FindAll(h => h.campaignId == 2).Count, "Les autres campagnes ne sont pas touchées.");
        }

        [Test]
        public void SaveSystem_DeleteAndSafeIds()
        {
            SaveHeader header = saves.Save(NewCampaign(1), SaveKind.Manual, "À effacer");
            Assert.IsTrue(saves.Delete(header.id));
            Assert.IsFalse(saves.Delete(header.id), "Déjà effacée.");
            Assert.AreEqual(0, CountFiles());
            Assert.IsFalse(CampaignSaveSystem.IsValidId("../autre"), "Jamais de chemin dans un identifiant.");
            Assert.IsFalse(CampaignSaveSystem.IsValidId(string.Empty));
            Assert.IsTrue(CampaignSaveSystem.IsValidId("save_c1_638712345"));
        }

        [Test]
        public void SaveSystem_ConvertsOldSlotsOnce()
        {
            Directory.CreateDirectory(folder);
            CampaignState old = NewCampaign();
            old.budget = 777000;
            old.savedAtUtcTicks = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc).Ticks;
            string legacyPath = Path.Combine(folder, "campaign_slot2.json");
            File.WriteAllText(legacyPath, JsonUtility.ToJson(old, true));

            List<SaveHeader> list = saves.ListSaves();
            Assert.AreEqual(1, list.Count);
            Assert.AreEqual("legacy_slot2", list[0].id);
            Assert.AreEqual("Ancienne sauvegarde (emplacement 2)", list[0].name);
            Assert.AreEqual(1, list[0].campaignId, "L'ancienne partie reçoit un numéro de campagne.");
            Assert.AreEqual(old.savedAtUtcTicks, list[0].savedAtUtcTicks, "L'heure de l'ancienne sauvegarde est gardée.");
            Assert.IsFalse(File.Exists(legacyPath));
            Assert.IsTrue(File.Exists(legacyPath + ".bak"), "L'ancien fichier est gardé (renommé), jamais effacé.");
            Assert.IsTrue(saves.TryLoad("legacy_slot2", out CampaignState loaded, out _));
            Assert.AreEqual(777000, loaded.budget);
            Assert.AreEqual(1, saves.ListSaves().Count, "Convertie une seule fois.");
        }

        // ------------------------------------------------------------------
        // Session
        // ------------------------------------------------------------------

        [Test]
        public void Session_NormalModeWritesOnlyAtKeyMoments()
        {
            Assert.IsTrue(CampaignSession.StartNewCampaign(NewCampaign(), false, saves, 3));
            Assert.AreEqual(1, CampaignSession.Current.campaignId);
            Assert.AreEqual(1, CountFiles(), "Début de campagne.");
            Assert.AreEqual("Début de campagne", saves.GetMostRecent().name);
            Assert.IsFalse(CampaignSession.HasUnsavedChanges);

            Assert.IsTrue(CampaignSession.Checkpoint(SaveTrigger.Change, saves, 3));
            Assert.AreEqual(1, CountFiles(), "Une action ne crée pas de sauvegarde.");
            Assert.IsTrue(CampaignSession.HasUnsavedChanges);

            Assert.IsTrue(CampaignSession.Checkpoint(SaveTrigger.MonthlyReport, saves, 3));
            Assert.AreEqual(2, CountFiles());
            Assert.IsFalse(CampaignSession.HasUnsavedChanges);
            for (int i = 0; i < 4; i++)
            {
                CampaignSession.Checkpoint(SaveTrigger.MissionEnd, saves, 3, "Victoire");
            }
            Assert.AreEqual(3, CountFiles(), "Rotation : 3 sauvegardes automatiques gardées.");
            Assert.AreEqual("Retour de mission — Victoire", saves.GetMostRecent().name);
        }

        [Test]
        public void Session_TrialGameIsNeverWrittenUntilSavedManually()
        {
            CampaignSession.Begin(NewCampaign());
            Assert.IsFalse(CampaignSession.IsPersistent);
            Assert.IsTrue(CampaignSession.Checkpoint(SaveTrigger.MissionStart, saves, 3));
            Assert.AreEqual(0, CountFiles(), "Partie d'essai : pas de sauvegarde automatique.");

            SaveHeader header = CampaignSession.SaveManual(saves, "  Mon essai  ");
            Assert.IsNotNull(header);
            Assert.AreEqual("Mon essai", header.name);
            Assert.AreEqual(1, CampaignSession.Current.campaignId, "Sauvegarder donne un numéro de campagne.");
            Assert.IsTrue(CampaignSession.IsPersistent);
        }

        [Test]
        public void Session_IronmanKeepsASingleFileAndRefusesManualSaves()
        {
            Assert.IsTrue(CampaignSession.StartNewCampaign(NewCampaign(), true, saves, 3));
            Assert.IsTrue(CampaignSession.IsIronman);
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(CampaignSession.Checkpoint(SaveTrigger.Change, saves, 3));
            }
            CampaignSession.Checkpoint(SaveTrigger.Exit, saves, 3);
            Assert.AreEqual(1, CountFiles(), "Ironman : un seul fichier, réécrit.");
            Assert.AreEqual(SaveKind.Ironman, saves.GetMostRecent().kind);
            Assert.IsTrue(saves.GetMostRecent().ironman);
            Assert.IsFalse(CampaignSession.HasUnsavedChanges);
            Assert.IsNull(CampaignSession.SaveManual(saves, "Triche"));
            Assert.IsNull(CampaignSession.QuickSave(saves));
        }

        [Test]
        public void Session_MissionStartSaveReloadsTheMission()
        {
            CampaignState state = NewCampaign();
            Assert.IsTrue(CampaignSession.StartNewCampaign(state, false, saves, 3));
            CampaignSession.BeginMission(new[] { state.soldiers[0].id, state.soldiers[2].id }, "P3X-774", "ForestMission");
            Assert.IsTrue(CampaignSession.Checkpoint(SaveTrigger.MissionStart, saves, 3, "P3X-774"));
            SaveHeader header = saves.GetMostRecent();
            Assert.AreEqual("Départ en mission — P3X-774", header.name);
            Assert.AreEqual("En mission : P3X-774", header.location);

            CampaignSession.End();
            Assert.IsTrue(CampaignSession.Load(saves, header.id));
            Assert.IsTrue(CampaignSession.IsMissionInProgress);
            Assert.AreEqual(2, CampaignSession.PendingSquad.Count);
            Assert.AreEqual("P3X-774", CampaignSession.PendingDestination);
            Assert.AreEqual("ForestMission", CampaignSession.GetSceneToLoad("Base", "DefaultMission"));
            Assert.IsTrue(CampaignSession.CanRestartMission, "Une mission chargée peut être recommencée.");

            var report = new MissionReport { victory = true, turns = 3, destination = CampaignSession.PendingDestination };
            report.sentSoldierIds.AddRange(CampaignSession.PendingSquad);
            Assert.IsTrue(CampaignSession.CompleteMission(report, 1));
            Assert.AreEqual("Base", CampaignSession.GetSceneToLoad("Base", "DefaultMission"));
            Assert.IsFalse(CampaignSession.CanRestartMission);
        }

        [Test]
        public void Session_RestartMissionRestoresTheStartingState()
        {
            CampaignState state = NewCampaign(3);
            CampaignSession.Begin(state);
            Assert.IsFalse(CampaignSession.CanRestartMission, "Pas de mission en cours.");
            CampaignSession.BeginMission(new[] { state.soldiers[1].id }, "P2X-555", string.Empty);
            CampaignSession.Current.budget -= 50000; // ce qui s'est passé depuis le départ
            CampaignSession.Current.soldiers[1].status = SoldierStatus.Dead;

            Assert.IsTrue(CampaignSession.TryRestartMission(out string scene));
            Assert.AreEqual(string.Empty, scene, "Scène vide : celle des réglages.");
            Assert.AreEqual(1000000, CampaignSession.Current.budget);
            Assert.AreEqual(SoldierStatus.Active, CampaignSession.Current.soldiers[1].status);
            Assert.IsTrue(CampaignSession.IsMissionInProgress);
            Assert.AreEqual("DefaultMission", CampaignSession.GetSceneToLoad("Base", "DefaultMission"));

            CampaignSession.Current.ironman = true;
            Assert.IsFalse(CampaignSession.CanRestartMission, "Ironman : pas de seconde chance.");
        }

        // ------------------------------------------------------------------
        // Textes et réglages
        // ------------------------------------------------------------------

        [Test]
        public void Texts_SaveRowsStatusAndPauseInfo()
        {
            CampaignState state = NewCampaign(2);
            SaveHeader header = saves.Save(state, SaveKind.Quick, "Sauvegarde rapide");
            string row = SaveLoadPanel.FormatRow(header);
            StringAssert.Contains("Sauvegarde rapide", row);
            StringAssert.Contains("[Rapide]", row);
            StringAssert.Contains("Campagne 2 · Vétéran · Base · 4 janvier 2027 — 0 h 00 · 1 000 000 $ · 3 soldats", row);
            StringAssert.StartsWith("Enregistrée le ", SavePolicy.FormatSavedAt(header.savedAtUtcTicks));
            StringAssert.Contains("Soldats en vie : 3", SaveLoadPanel.FormatDetails(header));

            StringAssert.Contains("F5", BaseScreenView.FormatSaveStatus(state, false));
            StringAssert.Contains("progrès non sauvegardés", BaseScreenView.FormatSaveStatus(state, true));
            StringAssert.StartsWith("Partie d'essai", BaseScreenView.FormatSaveStatus(NewCampaign(), false));
            state.ironman = true;
            StringAssert.Contains("Ironman", BaseScreenView.FormatSaveStatus(state, true));
            StringAssert.Contains("après chaque action", PauseMenuHud.FormatInfo(state, false, false));
            state.ironman = false;
            StringAssert.Contains("attendre son tour", PauseMenuHud.FormatInfo(state, true, false));
            StringAssert.Contains("Le combat peut être sauvegardé", PauseMenuHud.FormatInfo(state, true, false, true));
            StringAssert.Contains("Des progrès ne sont pas sauvegardés", PauseMenuHud.FormatInfo(state, false, true));
        }

        [Test]
        public void Settings_KeepThreeAutosavesByDefault()
        {
            var settings = ScriptableObject.CreateInstance<CampaignSettings>();
            try
            {
                Assert.AreEqual(3, settings.MaxAutosaves);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(settings);
            }
            var projectSettings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            Assert.IsNotNull(projectSettings, "Réglages de campagne du projet.");
            Assert.AreEqual(3, projectSettings.MaxAutosaves);
        }
    }
}
