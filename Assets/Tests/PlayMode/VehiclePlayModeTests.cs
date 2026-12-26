using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>M.A.L.P. armé (étape 106) en jeu : ses règles de combat, sa réparation, sa sauvegarde, sa perte, et son bouton à la base.</summary>
    public sealed class VehiclePlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Malp_ShootsAndShelters_IsRepaired_AndIsNotASoldier()
        {
            yield return StartMission(MissionType.Elimination, 4270, 2, plan => plan.vehicle = true);
            Unit malp = builder.Vehicle;
            Assert.IsNotNull(malp);
            Assert.IsTrue(malp.IsVehicle);
            List<Unit> squad = SquadUnits();
            CollectionAssert.Contains(squad, malp);
            Assert.AreEqual(squad.Count, squad.Select(unit => unit.GridPosition).Distinct().Count(), "chacun sa case");
            Assert.IsTrue(extraction.IsInArrivalZone(malp));
            Assert.AreEqual(squad.Count - 1, mission.GetStatus().SoldiersInField);
            Assert.IsFalse(malp.TryGetComponent(out UnitGrenades grenades) && grenades.HasGrenade);

            // Un ennemi en face, à découvert ; le véhicule tire comme un soldat.
            RemoveEnemies(1);
            Unit enemy = LastEnemy();
            enemy.GetComponent<EnemyAwareness>();
            List<GridPosition> lane = FindOpenLane(8);
            Unit soldier = squad.First(unit => !unit.IsVehicle && UnitClass.CanHack(unit));
            Assert.IsTrue(enemy.PlaceAt(lane[7]));
            Assert.IsTrue(malp.PlaceAt(lane[1]));
            Assert.IsTrue(soldier.PlaceAt(lane[0]));
            var prediction = new ShotPrediction();
            prediction.Compute(grid, enemy, enemy.GetComponent<Combatant>(), soldier);
            Assert.AreEqual(CoverLevel.Partial, prediction.TargetCover, "le soldat est à l'abri derrière lui");
            prediction.Compute(grid, enemy, enemy.GetComponent<Combatant>(), malp);
            Assert.AreEqual(CoverLevel.None, prediction.TargetCover);
            Assert.IsFalse(prediction.IsTargetFlanked);

            selection.Select(malp);
            Assert.AreSame(malp, selection.SelectedUnit);
            Assert.IsFalse(Object.FindAnyObjectByType<HunkerController>().CanHunker);
            Assert.IsFalse(Object.FindAnyObjectByType<MeleeController>().HasTargetInReach);
            Assert.IsTrue(malp.GetComponent<UnitActionPoints>().CanSpend(1));

            // Le zat ne l'assomme pas ; la chute d'un camarade ne le secoue pas.
            Assert.IsFalse(malp.GetComponent<UnitStun>().TryStun());
            Assert.AreEqual(0, malp.GetComponent<UnitMorale>().GetChance(soldier));

            // Réparation par le Scientifique, deux fois au plus.
            var health = malp.GetComponent<Health>();
            health.TakeDamage(7);
            Assert.AreEqual(1, health.Current);
            selection.Select(soldier);
            Assert.AreEqual("RÉPARER LE M.A.L.P.", interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.AreEqual(4, health.Current);
            Assert.IsTrue(interact.TryInteract());
            Assert.AreEqual(7, health.Current);
            soldier.GetComponent<UnitActionPoints>().Refill();
            Assert.IsNull(interact.Available, "deux réparations par mission");
            selection.Select(malp);
            Assert.IsNull(interact.Available, "il ne se répare pas lui-même");

            // Détruit d'un coup : jamais à terre.
            health.TakeDamage(20, enemy);
            Assert.IsTrue(malp.IsEliminated);
            Assert.IsFalse(malp.IsDowned);
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome);
            yield return null;
            Assert.AreEqual(CoverLevel.None, CoverEvaluator.GetCover(grid, soldier.GridPosition, enemy.GridPosition), "plus d'abri");

            // Sans lui, rien ne change.
            yield return StartMission(MissionType.Elimination, 4270, 2);
            Assert.IsNull(builder.Vehicle);
        }

        [UnityTest]
        public IEnumerator Malp_IsRememberedBySaves_AndLostWithTheSquad()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 4270);
            CampaignVehicles.Build(state);
            CampaignSession.PendingMissionPlan.vehicle = true;
            yield return OpenMission();
            Assert.IsTrue(Object.FindAnyObjectByType<Deployment.DeploymentController>().StartMission());
            yield return null;
            RemoveEnemies(1);
            Unit malp = builder.Vehicle;
            malp.GetComponent<Health>().TakeDamage(6);
            Assert.AreEqual(3, malp.GetComponent<UnitVehicle>().Repair());
            MissionSnapshot saved = Object.FindAnyObjectByType<MissionRecorder>().Record();
            MissionRecorder.SnapshotOverrideForTests = JsonUtility.FromJson<MissionSnapshot>(JsonUtility.ToJson(saved));
            yield return OpenMission();
            Assert.IsTrue(Object.FindAnyObjectByType<MissionRecorder>().HasResumed);
            MissionRecorder.SnapshotOverrideForTests = null;
            malp = builder.Vehicle;
            Assert.AreEqual(5, malp.GetComponent<Health>().Current);
            Assert.AreEqual(1, malp.GetComponent<UnitVehicle>().Repairs);
            Assert.IsNotNull(malp.GetComponent<MalpView>());

            // Toute l'équipe tombe : la machine seule ne tient pas le terrain, elle est perdue.
            Time.timeScale = 20f;
            foreach (Unit unit in SquadUnits().Where(unit => !unit.IsVehicle).ToList())
            {
                Down(unit);
            }
            yield return WaitUntil(() => state.lastMission != null && state.lastMission.turns > 0, "pas de rapport");
            Assert.IsFalse(state.lastMission.victory);
            Assert.IsTrue(state.lastMission.vehicleLost);
            Assert.IsFalse(state.vehicle.built);
            StringAssert.Contains("perdu", state.lastMission.vehicleNews);
        }

        private IEnumerator OpenMission()
        {
            yield return SceneManager.LoadSceneAsync(MissionScene, LoadSceneMode.Single);
            yield return null;
            yield return null;
            builder = Object.FindAnyObjectByType<MissionMapBuilder>();
            mission = Object.FindAnyObjectByType<MissionController>();
            selection = Object.FindAnyObjectByType<UnitSelectionController>();
        }

        [UnityTest]
        public IEnumerator Button_AppearsOnceBuilt_AndTogglesIt()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 5201);
            state.missionSquad.Clear();
            yield return LoadBase();
            var preparation = Object.FindAnyObjectByType<SquadPreparationHud>();
            preparation.Open();
            yield return null;
            Assert.IsNull(GameObject.Find("VehicleButton"), "pas encore construit");
            CampaignVehicles.Build(state);
            preparation.Open();
            yield return null;
            Button button = GameObject.Find("VehicleButton").GetComponent<Button>();
            Assert.AreEqual("M.A.L.P. : EMMENÉ", button.GetComponentInChildren<Text>().text);
            button.onClick.Invoke();
            Assert.AreEqual("M.A.L.P. : À LA BASE", button.GetComponentInChildren<Text>().text);
            Assert.IsTrue(state.vehicle.stays);
            CampaignSession.End();
        }
    }
}
