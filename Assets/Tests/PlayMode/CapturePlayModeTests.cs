using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Capturer un ennemi assommé (étape 80), en mode Play : bouton, coût, fin de mission, bilan, sauvegarde en mission.</summary>
    public sealed class CapturePlayModeTests : MissionPlayModeTestBase
    {
        /// <summary>Place le soldat à côté de cet ennemi, vu et assommé.</summary>
        private void StunNextTo(Unit soldier, Unit enemy)
        {
            PlaceNextTo(soldier, enemy.GridPosition);
            soldier.GetComponent<UnitActionPoints>().Refill();
            selection.Select(soldier);
            Object.FindAnyObjectByType<Vision.SquadVision>().Refresh();
        }

        [UnityTest]
        public IEnumerator StunnedEnemy_IsCaptured_AndQuestionedAtTheBase()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 5120);
            yield return StartMission(MissionType.Elimination, 5120);
            RemoveEnemies(1);
            Unit enemy = LastEnemy(), soldier = SquadUnits()[0];
            SetType(enemy, "officier");
            StunNextTo(soldier, enemy);
            yield return null;
            Assert.AreNotEqual(CaptureInteraction.ActionLabel, interact.Available?.Label, "il n'est pas assommé");

            Assert.IsTrue(enemy.GetComponent<UnitStun>().TryStun());
            yield return null;
            Assert.AreEqual(CaptureInteraction.ActionLabel, interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.AreEqual(1, soldier.GetComponent<UnitActionPoints>().Current);
            Assert.IsTrue(enemy.IsDetained);
            Assert.IsTrue(enemy.IsEliminated);
            Assert.IsFalse(enemy.GetComponent<Health>().IsDead, "vivant");
            Assert.AreSame(soldier, enemy.Captor);
            Assert.IsNull(interact.Available);
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome, "c'était le dernier ennemi");
            Assert.IsTrue(mission.IsZoneSecured);

            yield return WaitUntil(() => state.missionReportPending, "le bilan n'est pas arrivé");
            MissionReport report = state.lastMission;
            Assert.AreEqual(1, report.capturedEnemies.Count);
            Assert.AreEqual("officier", report.capturedEnemies[0].typeKey);
            Assert.AreEqual(1, report.FindResult(1).kills, "la capture compte pour le soldat");
            Assert.IsNotEmpty(report.prisonerNews);
            yield return WaitUntil(() => !enemy.gameObject.activeSelf, "on ne l'a pas emmené");
        }

        [UnityTest]
        public IEnumerator Capture_NeedsAVisibleNeighbour_AndSurvivesASave()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 4242);
            yield return StartMission(MissionType.Elimination, 4242);
            List<Unit> enemies = Enemies();
            Unit prisoner = enemies[0], free = enemies[1], soldier = SquadUnits()[0];
            Assert.IsTrue(prisoner.GetComponent<UnitStun>().TryStun());
            selection.Select(soldier);
            yield return null;
            Assert.AreNotEqual(CaptureInteraction.ActionLabel, interact.Available?.Label, "trop loin");
            StunNextTo(soldier, prisoner);
            yield return null;
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(prisoner.IsDetained);
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome);
            string prisonerName = prisoner.name, freeName = free.name, soldierName = soldier.name;
            yield return WaitUntil(() => turns.CanEndTurn, "réaction sans fin");

            CampaignSaveSystem saves = CampaignSaveSystem.CreateDefault();
            SaveHeader header = CampaignSession.QuickSave(saves);
            Assert.IsNotNull(header);
            Assert.IsTrue(CampaignSession.Load(saves, header.id));
            yield return SceneManager.LoadSceneAsync(MissionScene, LoadSceneMode.Single);
            yield return null;
            yield return null;
            var units = new Dictionary<string, Unit>();
            foreach (Unit unit in Object.FindObjectsByType<Unit>(FindObjectsInactive.Include))
            {
                units[unit.name] = unit;
            }
            Assert.IsTrue(units[prisonerName].IsDetained);
            Assert.IsTrue(units[prisonerName].IsEliminated);
            Assert.AreSame(units[soldierName], units[prisonerName].Captor);
            Assert.IsFalse(units[freeName].IsDetained);
            Assert.IsFalse(units[freeName].IsEliminated);
        }
    }
}
