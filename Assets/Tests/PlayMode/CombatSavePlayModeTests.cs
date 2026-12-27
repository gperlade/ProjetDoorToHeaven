using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Deployment;
using DoorToHeaven.Grid;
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
    /// <summary>Sauvegarde en plein combat (étape 55) : sauvegarder, recharger, et retrouver la même mission au même tour.</summary>
    public sealed class CombatSavePlayModeTests : MissionPlayModeTestBase
    {
        private const int Seed = 4242;

        /// <summary>Lance la scène de mission de la campagne en cours ; deploy : termine le déploiement.</summary>
        private IEnumerator OpenCampaignMission(bool deploy)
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
            grid = Object.FindAnyObjectByType<GridManager>().Grid;
            if (deploy)
            {
                Assert.IsTrue(Object.FindAnyObjectByType<DeploymentController>().StartMission());
                yield return null;
            }
        }

        private static MissionRecorder Recorder => Object.FindAnyObjectByType<MissionRecorder>();

                private bool HasWall(GridPosition front, GridPosition back) => grid.TryGetEdgeBetween(front, back, out CellEdge edge) && edge.Kind == EdgeKind.Wall;

        private static Unit Find(string unitName)
        {
            foreach (Unit unit in Object.FindObjectsByType<Unit>(FindObjectsInactive.Include))
            {
                if (unit.name == unitName)
                {
                    return unit;
                }
            }
            Assert.Fail("personnage introuvable : " + unitName);
            return null;
        }

        [UnityTest]
        public IEnumerator Combat_SavedAndReloaded_ResumesTheSameTurn()
        {
            CampaignState state = BeginCampaign(MissionType.Recovery, Seed);
            state.soldiers.Add(new SoldierRecord { id = 3, name = "Essai Trois", classId = "Class_Jaffa" });
            state.missionSquad.Add(3);
            yield return OpenCampaignMission(true);
            CampaignSaveSystem saves = CampaignSaveSystem.CreateDefault();

            // Un combat entamé : tour 2, un groupe alerté, un ennemi blessé et un autre éliminé, un soldat à terre porté par un autre.
            yield return EndTurn();
            List<Unit> squad = SquadUnits();
            List<Unit> enemies = Enemies();
            Unit leader = squad[0], carrier = squad[1], wounded = squad[2];
            Unit hurt = enemies[0], dead = enemies[1];
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            awareness.AlertForTests(awareness.GetGroupId(hurt), true);
            yield return WaitUntil(() => turns.CanEndTurn, "réaction à l'alerte sans fin");

            hurt.GetComponent<Health>().TakeDamage(1, leader);
            dead.GetComponent<Health>().TakeDamage(50, leader);
            PlaceNextTo(wounded, carrier.GridPosition);
            wounded.GetComponent<Health>().TakeDamage(50, hurt);
            Assert.IsTrue(wounded.IsDowned);
            Assert.IsTrue(carrier.PickUp(wounded));
            carrier.GetComponent<UnitActionPoints>().TrySpend(1);
            leader.GetComponent<UnitAmmo>().TrySpend();
            GridPosition leaderCell = leader.GridPosition, carrierCell = carrier.GridPosition, hurtCell = hurt.GridPosition;
            leader.GetComponent<UnitOverwatch>().Activate(Vector3.right);
            int hurtHealth = hurt.GetComponent<Health>().Current, leaderAmmo = leader.GetComponent<UnitAmmo>().Current;
            int bleeding = wounded.GetComponent<UnitDowned>().TurnsLeft;

            // Le décor : une porte ouverte (s'il y en a une) et un élément destructible en moins.
            GridDoor[] doors = Object.FindObjectsByType<GridDoor>();
            if (doors.Length > 0)
            {
                doors[0].Open();
            }
            Vector3Int openDoor = doors.Length > 0 ? MissionSnapshot.GetKey(doors[0].transform.position) : default;
            DestructibleCover[] covers = Object.FindObjectsByType<DestructibleCover>();
            DestructibleCover wall = System.Array.Find(covers, cover => cover.Strength == DestructibleCover.WallStrength); // un mur ouvert (étape 121)
            GridPosition wallFront = default, wallBack = default;
            if (wall != null)
            {
                Vector3 middle = wall.transform.position + Vector3.up * 0.1f;
                wallFront = grid.WorldToGrid(middle + wall.transform.forward * 0.5f);
                wallBack = grid.WorldToGrid(middle - wall.transform.forward * 0.5f);
                wall.DestroyCover();
                Object.FindAnyObjectByType<GridManager>().RescanCell(wallFront);
                Assert.IsFalse(HasWall(wallFront, wallBack));
            }
            covers = System.Array.FindAll(covers, cover => !cover.IsBuildingPart);
            Assert.IsNotEmpty(covers);
            bool hadWall = wall != null;
            Vector3 destroyed = covers[0].transform.position;
            GridPosition destroyedCell = grid.WorldToGrid(destroyed);
            covers[0].DestroyCover();
            Object.FindAnyObjectByType<GridManager>().RescanCell(destroyedCell);
            bool walkable = grid.GetCell(destroyedCell).IsWalkable;
            var decoy = ScriptableObject.CreateInstance<GrenadeData>(); // étape 90
            decoy.ConfigureDevice("Leurre", FieldDeviceKind.Decoy, 0, 12f, 4, 2);
            FieldDevices.Active.Deploy(leader, leaderCell, decoy);
            FieldDevices.Active.HitDecoy(FieldDevices.Active.Devices[0]);
            Object.Destroy(decoy);
            selection.Select(carrier);
            yield return null;

            Assert.IsTrue(CampaignSession.CanSaveNow);
            SaveHeader header = CampaignSession.QuickSave(saves);
            Assert.IsNotNull(header);
            Assert.AreEqual("En mission : G2R-604 (tour 2)", header.location);
            string written = JsonUtility.ToJson(state.missionSnapshot);

            // La suite est perdue : une action de plus, puis le chargement.
            hurt.GetComponent<Health>().TakeDamage(50, leader);
            Assert.IsTrue(CampaignSession.Load(saves, header.id));
            Assert.IsTrue(CampaignSession.CanRestartMission);
            yield return OpenCampaignMission(false);

            Assert.IsTrue(Recorder.HasResumed);
            Assert.AreEqual(2, turns.TurnNumber);
            Assert.IsTrue(turns.IsPlayerTurn, "Pas de déploiement : le combat reprend à ce tour.");
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome);
            leader = Find(leader != null ? leader.name : "Soldier_1");
            Assert.AreEqual(leaderCell, leader.GridPosition);
            Assert.AreEqual(leaderAmmo, leader.GetComponent<UnitAmmo>().Current);
            Assert.IsTrue(leader.GetComponent<UnitOverwatch>().IsActive);
            Assert.AreEqual("Soldier_2", selection.SelectedUnit.name);
            Assert.AreEqual(1, FieldDevices.Active.Devices.Count, "le leurre est toujours là");
            Assert.AreEqual(3, FieldDevices.Active.Devices[0].Power);
            Assert.AreEqual(2, FieldDeviceRules.GetTurnsLeft(FieldDevices.Active.Devices[0], turns.TurnNumber));
            Assert.AreEqual(1, Object.FindAnyObjectByType<FieldDeviceView>().ShownCount);
            carrier = Find("Soldier_2");
            wounded = Find("Soldier_3");
            Assert.AreEqual(carrierCell, carrier.GridPosition);
            Assert.AreEqual(1, carrier.GetComponent<UnitActionPoints>().Current);
            Assert.AreSame(wounded, carrier.Carried);
            Assert.IsTrue(wounded.IsDowned);
            Assert.AreEqual(bleeding, wounded.GetComponent<UnitDowned>().TurnsLeft);
            Assert.IsTrue(wounded.GetComponent<UnitDowned>().WasDowned);

            awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            hurt = null;
            foreach (Unit enemy in awareness.Enemies)
            {
                if (enemy.IsPlacedOnGrid && enemy.GridPosition == hurtCell)
                {
                    hurt = enemy;
                }
            }
            Assert.IsNotNull(hurt, "L'ennemi blessé a gardé sa case.");
            Assert.AreEqual(hurtHealth, hurt.GetComponent<Health>().Current);
            Assert.IsTrue(awareness.IsEnemyAlerted(hurt));
            Assert.AreEqual(enemies.Count - 1, Enemies().Count, "L'ennemi éliminé l'est toujours.");
            if (doors.Length > 0)
            {
                Assert.IsTrue(System.Array.Exists(Object.FindObjectsByType<GridDoor>(),
                    door => door.IsOpen && MissionSnapshot.GetKey(door.transform.position) == openDoor));
            }
            Assert.IsFalse(System.Array.Exists(Object.FindObjectsByType<DestructibleCover>(),
                cover => MissionSnapshot.GetKey(cover.transform.position) == MissionSnapshot.GetKey(destroyed)));
            Assert.AreEqual(walkable, grid.GetCell(destroyedCell).IsWalkable);
            Assert.IsFalse(hadWall && HasWall(wallFront, wallBack), "la brèche est toujours là");

            // Relu dans la scène, l'état est le même au caractère près (la direction de vigilance est arrondie au passage).
            Assert.IsTrue(CampaignSession.CanSaveNow);
            Assert.AreEqual(written, JsonUtility.ToJson(Recorder.Record()));

            // Le combat continue, et le début du tour suivant est sauvegardé tout seul.
            leader.GetComponent<UnitOverwatch>().End();
            yield return EndTurn();
            yield return null;
            yield return null;
            SaveHeader turnSave = saves.GetMostRecent(CampaignSession.Current.campaignId, SaveKind.Turn);
            Assert.IsNotNull(turnSave);
            StringAssert.Contains("(tour 3)", turnSave.location);
            Assert.IsTrue(CampaignSession.TryRestartMission(out _));
            Assert.IsFalse(MissionSnapshot.HasCombat(CampaignSession.Current.missionSnapshot), "RECOMMENCER LA MISSION repart du départ.");
        }

        /// <summary>Nish'ta (étape 119) : le soldat contrôlé l'est toujours après un chargement, et un soldat déjà libéré reste immunisé.</summary>
        [UnityTest]
        public IEnumerator AControlledSoldier_IsStillControlled_AfterALoad()
        {
            CampaignState state = BeginCampaign(MissionType.Recovery, Seed);
            state.soldiers.Add(new SoldierRecord { id = 3, name = "Essai Trois", classId = "Class_Soldat" });
            state.missionSquad.Add(3);
            yield return OpenCampaignMission(true);
            CampaignSaveSystem saves = CampaignSaveSystem.CreateDefault();
            List<Unit> squad = SquadUnits();
            string priestName = Enemies()[0].name, takenName = squad[1].name, freedName = squad[2].name;
            UnitNishta.Take(squad[2], Enemies()[0], 2).Release();
            UnitNishta.Take(squad[1], Enemies()[0], 2);
            yield return null;
            SaveHeader header = CampaignSession.QuickSave(saves);
            Assert.IsNotNull(header);
            Assert.IsTrue(CampaignSession.Load(saves, header.id));
            yield return OpenCampaignMission(false);
            yield return null;

            Unit taken = Find(takenName);
            Assert.IsTrue(taken.IsControlled);
            Assert.AreEqual(2, taken.GetComponent<UnitNishta>().TurnsLeft);
            Assert.AreSame(Find(priestName), taken.GetComponent<UnitNishta>().Priest);
            Assert.AreEqual(1, Object.FindAnyObjectByType<NishtaView>().ShownCount);
            Assert.IsFalse(Find(freedName).IsControlled);
            Assert.IsTrue(UnitNishta.IsImmune(Find(freedName)));
            Assert.AreEqual(1, Find(freedName).GetComponent<UnitActionPoints>().Current);
            Find(priestName).GetComponent<Health>().TakeDamage(50, Find(freedName));
            Assert.IsFalse(taken.IsControlled, "la mort du prêtre le libère toujours");
        }

        /// <summary>Tireur d'élite (étape 137) : le soldat qu'il vise l'est toujours après un chargement.</summary>
        [UnityTest]
        public IEnumerator ASoldierAimedAt_IsStillAimedAt_AfterALoad()
        {
            BeginCampaign(MissionType.Recovery, Seed);
            yield return OpenCampaignMission(true);
            CampaignSaveSystem saves = CampaignSaveSystem.CreateDefault();
            string shooterName = Enemies()[0].name, targetName = SquadUnits()[1].name;
            UnitPreparedShot.GetOrAdd(Enemies()[0]).Begin(SquadUnits()[1]);
            yield return null;
            SaveHeader header = CampaignSession.QuickSave(saves);
            Assert.IsNotNull(header);
            Assert.IsTrue(CampaignSession.Load(saves, header.id));
            yield return OpenCampaignMission(false);
            yield return null;
            Assert.AreSame(Find(targetName), Find(shooterName).GetComponent<UnitPreparedShot>().Target);
            Assert.AreEqual(1, UnitPreparedShot.Active.Count);
        }

        /// <summary>Escorte (étape 154) : l'émissaire garde sa place, son état et son nom ; une fois en sûreté, il l'est encore.</summary>
        [UnityTest]
        public IEnumerator TheEnvoy_IsStillThere_AfterALoad_AndStaysSafeOnceGone()
        {
            CampaignState state = BeginCampaign(MissionType.Escort, Seed);
            yield return OpenCampaignMission(true);
            CampaignSaveSystem saves = CampaignSaveSystem.CreateDefault();
            var escort = (EscortObjective)builder.Objective;
            RemoveEnemies(1);
            string envoyName = escort.Envoy.DisplayName;
            Assert.IsTrue(escort.Envoy.PlaceAt(new GridPosition(escort.Cell.X - 1, escort.Cell.Z)));
            escort.Envoy.GetComponent<Health>().TakeDamage(2, null);
            int health = escort.Envoy.GetComponent<Health>().Current, squad = SquadUnits().Count;
            yield return null;
            SaveHeader header = CampaignSession.QuickSave(saves);
            Assert.IsNotNull(header);
            Assert.IsTrue(CampaignSession.Load(saves, header.id));
            yield return OpenCampaignMission(false);
            yield return null;

            escort = (EscortObjective)builder.Objective;
            Assert.IsTrue(escort.Envoy.IsGuest);
            Assert.AreEqual(envoyName, escort.Envoy.DisplayName);
            Assert.AreEqual(health, escort.Envoy.GetComponent<Health>().Current);
            Assert.AreEqual(squad, SquadUnits().Count);
            Assert.IsTrue(escort.IsOnPad(escort.Envoy));
            Assert.IsFalse(escort.IsSafe);

            // Il part ; la partie rechargée ne le ramène pas.
            selection.Select(escort.Envoy);
            yield return null;
            Assert.IsTrue(interact.TryInteract());
            yield return WaitUntil(() => turns.CanEndTurn, "départ sans fin");
            Assert.IsTrue(escort.IsSafe);
            header = CampaignSession.QuickSave(saves);
            Assert.IsNotNull(header);
            Assert.IsTrue(CampaignSession.Load(saves, header.id));
            yield return OpenCampaignMission(false);
            yield return null;
            escort = (EscortObjective)builder.Objective;
            Assert.IsTrue(escort.IsSafe);
            Assert.IsTrue(mission.IsObjectiveDone);
            Assert.IsFalse(TargetFinder.IsInPlay(escort.Envoy));
        }

        [UnityTest]
        public IEnumerator Combat_CannotBeSavedDuringAnAction()
        {
            BeginCampaign(MissionType.Elimination, Seed);
            yield return OpenCampaignMission(false);
            Assert.IsTrue(CampaignSession.CanSaveNow, "Déploiement : la mission reprendra à son départ.");
            Assert.IsFalse(MissionSnapshot.HasCombat(Recorder.Record()));
            Assert.IsTrue(Object.FindAnyObjectByType<DeploymentController>().StartMission());
            yield return null;
            yield return WaitUntil(() => turns.CanEndTurn, "le tour 1 ne commence pas");
            Assert.IsTrue(CampaignSession.CanSaveNow);
            Assert.IsTrue(turns.EndTurn());
            Assert.IsFalse(CampaignSession.CanSaveNow, "Tour ennemi.");
            Assert.IsNull(CampaignSession.QuickSave(CampaignSaveSystem.CreateDefault()));
        }

        /// <summary>Ironman : la partie est écrite après chaque action, et la mission reprend là où elle a été quittée.</summary>
        [UnityTest]
        public IEnumerator Ironman_IsWrittenAfterEachAction()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, Seed);
            state.campaignId = 6;
            state.ironman = true;
            yield return OpenCampaignMission(true);
            CampaignSaveSystem saves = CampaignSaveSystem.CreateDefault();
            yield return WaitUntil(() => saves.GetMostRecent(6, SaveKind.Ironman) != null, "début du tour 1 pas sauvegardé");
            Assert.IsFalse(CampaignSession.CanSaveNow, "Ironman : pas de sauvegarde manuelle.");

            Unit soldier = SquadUnits()[0];
            Assert.IsTrue(soldier.GetComponent<UnitActionPoints>().TrySpend(1));
            yield return null;
            yield return null;
            yield return null;
            Assert.IsTrue(saves.TryLoad("ironman_c6", out CampaignState written, out _));
            Assert.AreEqual(1, written.missionSnapshot.turn);
            Assert.AreEqual(1, written.missionSnapshot.units.Find(unit => unit.name == soldier.name).actionPoints);
        }

        [UnityTest]
        public IEnumerator Combat_FromAnotherMap_RestartsTheMission()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, Seed);
            yield return OpenCampaignMission(true);
            yield return WaitUntil(() => CampaignSession.CanSaveNow, "le tour 1 ne commence pas");
            state.missionSnapshot = Recorder.Record();
            state.missionSnapshot.mapWidth++; // carte différente : comme si le jeu avait changé depuis la sauvegarde
            yield return OpenCampaignMission(false);
            yield return WaitUntil(() => Recorder != null && Recorder.CanRecord, "la mission ne redémarre pas");
            turns = Object.FindAnyObjectByType<TurnManager>();
            Assert.IsTrue(turns.IsDeployment);
            Assert.IsFalse(Recorder.HasResumed);
            Assert.IsFalse(MissionSnapshot.HasCombat(CampaignSession.Current.missionSnapshot));
        }
    }
}
