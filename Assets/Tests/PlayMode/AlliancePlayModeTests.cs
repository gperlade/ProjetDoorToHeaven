using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.AI;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Alliances (étape 83) en jeu : guerrier allié et gardes signalés, rayon des Asgard et sa sauvegarde, fenêtre de la base.</summary>
    public sealed class AlliancePlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Warrior_JoinsTheSquad_AndTheGuardsOfTheSiteAreReported()
        {
            yield return StartMission(MissionType.Sabotage, 4270, 3, plan =>
            {
                plan.allyName = "Kel'dan";
                plan.guardsReported = true;
            });
            Unit ally = builder.Ally;
            Assert.IsNotNull(ally);
            Assert.AreEqual("Kel'dan", ally.DisplayName);
            List<Unit> squad = SquadUnits();
            CollectionAssert.Contains(squad, ally);
            Assert.AreEqual(squad.Count, squad.Select(unit => unit.GridPosition).Distinct().Count(), "chacun sa case");
            Assert.IsTrue(extraction.IsInArrivalZone(ally));
            // Menace 3 : trois promotions de sa classe, et un zat'nik'tel pour seconde arme.
            Assert.AreEqual(9, ally.GetComponent<Health>().Max);
            Assert.AreEqual("Weapon_Zat", ally.GetComponent<UnitSidearm>().Stowed.name);
            selection.Select(ally);
            Assert.AreSame(ally, selection.SelectedUnit);

            var ghosts = Object.FindAnyObjectByType<EnemyGhostView>();
            int guards = Enemies().Count(enemy => enemy.GetComponent<EnemyGroupMember>().GroupId == 1);
            Assert.Greater(guards, 0);
            Assert.AreEqual(guards, ghosts.ReportedCount);
            Assert.AreEqual(0, ghosts.ScoutedCount);

            // Sans aide, ni guerrier ni silhouette.
            yield return StartMission(MissionType.Sabotage, 4270, 3);
            Assert.IsNull(builder.Ally);
            Assert.AreEqual(0, Object.FindAnyObjectByType<EnemyGhostView>().ReportedCount);
        }

        [UnityTest]
        public IEnumerator Beam_SavesADyingSoldier_OnlyOnce_AndIsRemembered()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 4270);
            state.soldiers.Add(new SoldierRecord { id = 3, name = "Essai Trois", classId = "Class_Jaffa" });
            state.missionSquad.Add(3);
            CampaignSession.PendingMissionPlan.emergencyBeam = true;
            yield return OpenMission();
            Assert.IsTrue(Object.FindAnyObjectByType<Deployment.DeploymentController>().StartMission());
            yield return null;
            RemoveEnemies(1);
            Time.timeScale = 20f;
            List<Unit> squad = SquadUnits();
            Unit first = squad[0], second = squad[1], last = squad[2];
            Enemies()[0].GetComponent<UnitStun>().TryStun();
            yield return Bleed(first);
            Assert.IsTrue(first.IsBeamedHome && first.IsEvacuated);
            Assert.IsFalse(first.IsEliminated);
            Assert.IsFalse(first.gameObject.activeSelf);
            Assert.AreEqual(0, mission.GetStatus().Evacuated, "personne n'est rentré par la porte");
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome);

            // La mission reprise s'en souvient : le second soldat ne sera pas sauvé.
            MissionSnapshot saved = Object.FindAnyObjectByType<MissionRecorder>().Record();
            MissionRecorder.SnapshotOverrideForTests = JsonUtility.FromJson<MissionSnapshot>(JsonUtility.ToJson(saved));
            Time.timeScale = 1f;
            yield return OpenMission();
            Assert.IsTrue(Object.FindAnyObjectByType<MissionRecorder>().HasResumed);
            MissionRecorder.SnapshotOverrideForTests = null;
            Assert.IsTrue(EmergencyBeam.IsSpent());
            Time.timeScale = 20f;
            second = Object.FindObjectsByType<Unit>(FindObjectsInactive.Include).Single(unit => unit.DisplayName == "Essai Deux");
            last = Object.FindObjectsByType<Unit>(FindObjectsInactive.Include).Single(unit => unit.DisplayName == "Essai Trois");
            Enemies()[0].GetComponent<UnitStun>().TryStun();
            yield return Bleed(second);
            Assert.IsTrue(second.IsEliminated);

            // Zone sécurisée : le rapport raconte le sauvetage, et le soldat est vivant à la base.
            Enemies()[0].GetComponent<Health>().TakeDamage(200, last);
            yield return WaitUntil(() => state.lastMission != null && state.lastMission.turns > 0, "pas de rapport");
            Assert.AreEqual("Essai Un", state.lastMission.beamedName);
            StringAssert.Contains("Les Asgard ont ramené Essai Un", state.lastMission.allianceNews);
            Assert.IsTrue(state.FindSoldier(1).IsAlive);
            Assert.AreEqual(SoldierStatus.Wounded, state.FindSoldier(1).status);
            Assert.IsFalse(state.FindSoldier(2).IsAlive);
        }

        /// <summary>À terre, puis dernier tour avant la mort.</summary>
        private IEnumerator Bleed(Unit unit)
        {
            Down(unit);
            var downed = unit.GetComponent<UnitDowned>();
            downed.RestoreState(true, true, 1, false);
            Assert.IsTrue(downed.IsBleeding);
            yield return EndTurn();
        }

        private IEnumerator OpenMission()
        {
            yield return SceneManager.LoadSceneAsync(MissionScene, LoadSceneMode.Single);
            yield return null;
            yield return null;
            builder = Object.FindAnyObjectByType<MissionMapBuilder>();
            mission = Object.FindAnyObjectByType<MissionController>();
            extraction = Object.FindAnyObjectByType<ExtractionController>();
            interact = Object.FindAnyObjectByType<InteractController>();
            selection = Object.FindAnyObjectByType<UnitSelectionController>();
            turns = Object.FindAnyObjectByType<TurnManager>();
            grid = Object.FindAnyObjectByType<Grid.GridManager>().Grid;
        }

        [UnityTest]
        public IEnumerator Base_ShowsTheThreeAllies()
        {
            CampaignSession.End();
            yield return LoadBase();
            var settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            CampaignState state = CampaignSession.Current;
            CampaignAlliances.AddPoints(state, AllyFaction.Tokra, 5, settings.StoryRules);
            StringAssert.Contains("ALLIANCE : TOK'RA", StoryText.FormatNewsTitle(state.storyNews.Last(), settings.StoryRules));
            yield return LoadBase();

            var window = Object.FindAnyObjectByType<AllianceHud>();
            Assert.IsFalse(window.IsOpen);
            Assert.AreEqual("ALLIANCES", window.OpenButton.GetComponentInChildren<Text>().text);
            window.OpenButton.onClick.Invoke();
            Assert.IsTrue(window.IsOpen);
            Assert.IsTrue(Object.FindAnyObjectByType<BaseClock>().IsPaused);
            string tokra = GameObject.Find("AllianceText_1").GetComponent<Text>().text;
            StringAssert.Contains("TOK'RA", tokra);
            StringAssert.Contains("Palier 1 sur 3 — 5 / 10 points", tokra);
            StringAssert.Contains("Pas encore de contact — 0 / 4 points", GameObject.Find("AllianceText_3").GetComponent<Text>().text);
            GameObject.Find("AllianceCloseButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(window.IsOpen);

            // Outil de test : un palier atteint ferme la fenêtre et montre l'annonce.
            window.Open();
            GameObject.Find("AllianceTestButton_3").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(window.IsOpen);
            Assert.IsTrue(Object.FindAnyObjectByType<FundingReportHud>().IsOpen);
            Assert.AreEqual(1, CampaignAlliances.GetLevel(state, AllyFaction.Asgard));
            ContinueNews();
        }
    }
}
