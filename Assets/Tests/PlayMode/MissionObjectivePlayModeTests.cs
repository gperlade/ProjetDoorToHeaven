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
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Missions à objectif en mode Play (étape 40d) : l'artefact est pris, porté, perdu puis rapporté ; le prisonnier est libéré et ramené ;
    /// le générateur explose ou disparaît à la fin du délai ; l'escouade rentre par la porte rouverte au DHD.
    /// Les soldats sont posés directement à côté des objets : les déplacements ont leurs propres tests.
    /// </summary>
    public sealed class MissionObjectivePlayModeTests
    {
        private const string MissionScene = "CombatTest";

        private MissionMapBuilder builder;
        private MissionController mission;
        private ExtractionController extraction;
        private InteractController interact;
        private UnitSelectionController selection;
        private TurnManager turns;
        private TacticalGrid grid;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            MissionMapBuilder.PlanOverrideForTests = null;
            CampaignSession.End();
        }

        [UnityTest]
        public IEnumerator Recovery_TheArtifactIsCarried_Dropped_AndBroughtBackThroughTheGate()
        {
            yield return StartMission(MissionType.Recovery, 4243);
            var artifact = (ArtifactObjective)builder.Objective;
            Assert.IsNotNull(artifact);
            Assert.IsFalse(grid.GetCell(artifact.Cell).IsWalkable, "le socle est un obstacle");
            Assert.AreEqual(CoverLevel.Partial, grid.GetCell(artifact.Cell).ObstacleCover);
            List<Unit> squad = SquadUnits();
            Assert.AreEqual(4, squad.Count);

            // Loin de tout : aucune action. À côté : l'artefact est pris pour 1 point d'action.
            selection.Select(squad[0]);
            Assert.IsNull(interact.Available, "rien à faire dans la zone d'arrivée, porte fermée");
            PlaceNextTo(squad[0], artifact.Cell);
            Assert.AreEqual("PRENDRE L'ARTEFACT", interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.AreSame(squad[0], artifact.Carrier);
            Assert.AreEqual(1, squad[0].GetComponent<UnitActionPoints>().Current);

            // Le porteur tombe : l'artefact reste sur sa case, un camarade le reprend.
            GridPosition fallCell = squad[0].GridPosition;
            Health health = squad[0].GetComponent<Health>();
            health.TakeDamage(health.Max);
            Assert.IsTrue(squad[0].IsDowned);
            Assert.IsNull(artifact.Carrier);
            Assert.AreEqual(fallCell, artifact.Cell);
            PlaceNextTo(squad[1], fallCell);
            selection.Select(squad[1]);
            Assert.IsTrue(interact.TryInteract());
            Assert.AreSame(squad[1], artifact.Carrier);

            // DHD, puis retour : le porteur d'abord, puis les deux autres ; le soldat à terre loin de la porte est perdu.
            yield return OpenGate(squad[2]);
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome);
            yield return LeaveThroughGate(squad[1]);
            Assert.IsTrue(squad[1].IsEvacuated);
            Assert.IsFalse(squad[1].gameObject.activeSelf);
            Assert.IsTrue(mission.IsObjectiveDone);
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome, "il reste des soldats sur la carte");
            yield return LeaveThroughGate(squad[2]);
            yield return LeaveThroughGate(squad[3]);
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
            Assert.AreEqual(MissionEndReason.ObjectiveDone, mission.EndReason);
            Assert.AreEqual(TurnPhase.MissionOver, turns.Phase);
            Assert.IsTrue(squad[0].IsEliminated, "soldat à terre laissé derrière");
        }

        [UnityTest]
        public IEnumerator Rescue_TheCaptiveIsOutOfPlay_ThenFreed_AndJoinsTheBase()
        {
            CampaignState state = BeginCampaign(MissionType.Rescue, 4244);
            yield return StartMission(MissionType.Rescue, 4244);
            var rescue = (CaptiveObjective)builder.Objective;
            Unit captive = rescue.Captive;
            Assert.IsTrue(captive.IsCaptive);
            Assert.AreEqual(rescue.Cell, captive.GridPosition);
            Assert.IsFalse(TargetFinder.IsInPlay(captive), "prisonnier ni visé ni blessé");
            Assert.AreEqual(3, selection.Units.Count, "2 soldats et le prisonnier");
            Assert.That(rescue.TurnsLeft, Is.InRange(MissionTypeRules.MinTurns, MissionTypeRules.MaxTurns));
            selection.Select(captive);
            Assert.AreNotSame(captive, selection.SelectedUnit);

            List<Unit> squad = SquadUnits();
            Assert.AreEqual(2, squad.Count);
            PlaceNextTo(squad[0], rescue.Cell);
            selection.Select(squad[0]);
            Assert.AreEqual("LIBÉRER LE PRISONNIER", interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(TargetFinder.IsInPlay(captive));
            Assert.AreEqual(0, rescue.TurnsLeft, "plus de limite une fois libéré");
            selection.Select(captive);
            Assert.AreSame(captive, selection.SelectedUnit);
            Assert.AreEqual("Arme de poing", captive.GetComponent<Combatant>().Weapon.DisplayName);

            yield return OpenGate(squad[1]);
            yield return LeaveThroughGate(captive);
            yield return LeaveThroughGate(squad[0]);
            yield return LeaveThroughGate(squad[1]);
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);

            // Bilan : personne n'est mort, le prisonnier rejoint la base.
            Time.timeScale = 20f;
            yield return WaitUntil(() => !CampaignSession.IsMissionInProgress, "le bilan n'est pas arrivé");
            Assert.AreEqual(3, state.LivingSoldierCount);
            Assert.AreEqual(rescue.Identity.Name, state.soldiers[2].name);
            Assert.AreEqual(rescue.Identity.ClassId, state.soldiers[2].classId);
            Assert.AreEqual(MissionType.Rescue, state.lastMission.missionType);
            Assert.AreEqual(1, MissionAssignment.GetVisits(state, "G2R-604"));
        }

        [UnityTest]
        public IEnumerator Sabotage_TheChargeExplodesAtTheEndOfTheNextTurn()
        {
            yield return StartMission(MissionType.Sabotage, 4245);
            RemoveEnemies(1); // un seul ennemi, loin : la mission ne se termine pas toute seule
            var sabotage = (SabotageObjective)builder.Objective;
            Assert.AreEqual(CoverLevel.Full, grid.GetCell(sabotage.Cell).ObstacleCover);
            List<Unit> squad = SquadUnits();
            PlaceNextTo(squad[0], sabotage.Cell);
            selection.Select(squad[0]);
            Assert.AreEqual("POSER LA CHARGE", interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(sabotage.IsChargePlaced);

            Time.timeScale = 20f;
            yield return EndTurn();
            Assert.IsFalse(sabotage.IsDestroyed, "un tour pour s'éloigner");
            Assert.IsTrue(squad[0].PlaceAt(FreeArrivalCell()), "retour dans la zone d'arrivée");
            yield return EndTurn();
            Assert.IsTrue(sabotage.IsDestroyed);
            Assert.IsTrue(mission.IsObjectiveDone);
            Assert.IsTrue(grid.GetCell(sabotage.Cell).IsWalkable, "la case du générateur est libérée");
            Assert.AreEqual(squad[0].GetComponent<Health>().Max, squad[0].GetComponent<Health>().Current, "à l'abri dans la zone d'arrivée");
        }

        [UnityTest]
        public IEnumerator Sabotage_AfterTheLastTurn_TheGeneratorIsGone_AndTheSquadCanOnlyWithdraw()
        {
            yield return StartMission(MissionType.Sabotage, 4246);
            RemoveEnemies(1);
            var sabotage = (SabotageObjective)builder.Objective;
            Time.timeScale = 20f;
            int limit = sabotage.TurnLimit;
            while (turns.TurnNumber < limit)
            {
                yield return EndTurn();
            }
            Assert.AreEqual(1, sabotage.TurnsLeft);
            Assert.IsFalse(mission.IsObjectiveFailed);
            yield return EndTurn();
            Assert.IsTrue(mission.IsObjectiveFailed);
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome, "il reste à rentrer");
            Time.timeScale = 1f;

            List<Unit> squad = SquadUnits();
            yield return OpenGate(squad[0]);
            foreach (Unit soldier in squad)
            {
                yield return LeaveThroughGate(soldier);
            }
            Assert.AreEqual(MissionOutcome.Defeat, mission.Outcome);
            Assert.AreEqual(MissionEndReason.ObjectiveFailed, mission.EndReason);
        }

        /// <summary>Étape 40e : au niveau de menace le plus haut, chaque type d'ennemi est créé et joue son tour sans erreur.</summary>
        [UnityTest]
        public IEnumerator HighestThreat_StrongEnemiesAreCreated_AndPlayTheirTurn()
        {
            yield return StartMission(MissionType.Elimination, 4248, EnemyForceRules.MaxLevel);
            var keys = new HashSet<string>();
            int count = 0;
            foreach (UnitEnemyType enemy in Object.FindObjectsByType<UnitEnemyType>())
            {
                Assert.AreEqual(enemy.Data.MaxHealth, enemy.GetComponent<Health>().Max, enemy.name);
                keys.Add(enemy.Data.Key);
                count++;
            }
            Assert.AreEqual(builder.Layout.EnemyStarts.Count, count);
            Assert.Greater(count, 8);
            Assert.IsTrue(keys.Contains("kull") || keys.Contains("goauld") || keys.Contains("elite"), string.Join(", ", keys));

            // Un soldat au milieu du site : les ennemis le voient et se battent.
            RectInt site = builder.Layout.SiteArea;
            Unit soldier = SquadUnits()[0];
            for (int z = site.yMin; z < site.yMax && soldier.GridPosition.Z < site.yMin; z++)
            {
                for (int x = site.xMin; x < site.xMax && soldier.GridPosition.Z < site.yMin; x++)
                {
                    soldier.PlaceAt(new GridPosition(x, z));
                }
            }
            Time.timeScale = 20f;
            yield return EndTurn();
            yield return EndTurn();
        }

        // ------------------------------------------------------------------
        // Comportements des groupes (étape 41)
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator Patrols_WalkWhileNothingIsSeen_AndTheOthersWait()
        {
            yield return StartMission(MissionType.Elimination, 4250);
            Dictionary<int, List<Unit>> groups = GetGroups();
            SetBehavior(groups[1], EnemyGroupBehavior.Post);
            SetBehavior(groups[2], EnemyGroupBehavior.Patrol);
            SetBehavior(groups[3], EnemyGroupBehavior.Assault);
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            Time.timeScale = 20f;
            int moves = 0;
            for (int turn = 0; turn < 4 && !awareness.IsAlerted; turn++)
            {
                List<GridPosition> before = groups[2].ConvertAll(unit => unit.GridPosition);
                List<GridPosition> waiting = groups[1].ConvertAll(unit => unit.GridPosition);
                waiting.AddRange(groups[3].ConvertAll(unit => unit.GridPosition));
                yield return EndTurn();
                if (awareness.IsAlerted)
                {
                    break; // la patrouille a croisé l'escouade
                }
                for (int i = 0; i < groups[2].Count; i++)
                {
                    moves += groups[2][i].GridPosition != before[i] ? 1 : 0;
                    Assert.LessOrEqual(Mathf.Abs(groups[2][i].GridPosition.X - before[i].X) + Mathf.Abs(groups[2][i].GridPosition.Z - before[i].Z), 7);
                    Assert.AreEqual(1f, groups[2][i].GetComponent<UnitMovement>().SpeedFactor, "vitesse normale rétablie");
                }
                List<GridPosition> after = groups[1].ConvertAll(unit => unit.GridPosition);
                after.AddRange(groups[3].ConvertAll(unit => unit.GridPosition));
                CollectionAssert.AreEqual(waiting, after, "les autres groupes attendent");
            }
            Assert.Greater(moves, 1);
        }

        [UnityTest]
        public IEnumerator Sentinels_WarnEveryGroup_AtTheEndOfThePlayerTurn()
        {
            yield return StartMission(MissionType.Elimination, 4251);
            Dictionary<int, List<Unit>> groups = GetGroups();
            foreach (List<Unit> group in groups.Values)
            {
                SetBehavior(group, EnemyGroupBehavior.Assault);
            }
            SetBehavior(groups[2], EnemyGroupBehavior.Sentinel);
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            bool announced = false;
            Object.FindAnyObjectByType<EnemyTurnController>().RadioAlertAnnounced += () => announced = true;
            awareness.AlertForTests(2);
            yield return null;
            Assert.IsTrue(awareness.IsEnemyAlerted(groups[2][0]));
            Assert.IsFalse(awareness.IsEnemyAlerted(groups[1][0]), "pas avant la fin du tour");
            Time.timeScale = 20f;
            yield return EndTurn();
            Assert.IsTrue(announced);
            foreach (List<Unit> group in groups.Values)
            {
                Assert.IsTrue(awareness.IsEnemyAlerted(group[0]));
            }
        }

        [UnityTest]
        public IEnumerator StunnedSentinels_StaySilent_AndReinforcementsJoinTheFight()
        {
            yield return StartMission(MissionType.Elimination, 4252);
            Dictionary<int, List<Unit>> groups = GetGroups();
            SetBehavior(groups[1], EnemyGroupBehavior.Assault);
            SetBehavior(groups[2], EnemyGroupBehavior.Sentinel);
            SetBehavior(groups[3], EnemyGroupBehavior.Reinforcement);
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            foreach (Unit sentinel in groups[2])
            {
                sentinel.MarkEliminated();
            }
            Assert.AreEqual(EnemyCalls.None, awareness.ProcessCalls(), "aucun groupe en alerte");
            awareness.AlertForTests(2);
            Assert.AreEqual(EnemyCalls.Reinforcements, awareness.ProcessCalls(), "plus de sentinelle pour appeler, mais les renforts viennent");
            Assert.IsFalse(awareness.IsEnemyAlerted(groups[1][0]));
            Assert.IsTrue(awareness.IsEnemyAlerted(groups[3][0]));

            // Derniers ennemis : quand plus aucun ennemi en alerte n'est en jeu, ils cherchent l'escouade.
            foreach (Unit enemy in groups[3])
            {
                enemy.MarkEliminated();
            }
            Assert.AreEqual(EnemyCalls.Hunt, awareness.ProcessCalls());
            Assert.IsTrue(awareness.IsEnemyAlerted(groups[1][0]));
            var known = new List<GridPosition>();
            awareness.GetKnownSoldierCells(groups[1][0], known);
            Assert.AreEqual(4, known.Count);
        }

        [UnityTest]
        public IEnumerator AGroupAtItsPost_StaysNearIt_UntilItLosesAMember()
        {
            yield return StartMission(MissionType.Elimination, 4253);
            Dictionary<int, List<Unit>> groups = GetGroups();
            foreach (List<Unit> group in groups.Values)
            {
                SetBehavior(group, EnemyGroupBehavior.Post);
            }
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            awareness.AlertForTests(1);
            yield return null;
            Unit guard = groups[1][0];
            Assert.IsTrue(awareness.TryGetPost(guard, out GridPosition home));
            Assert.AreEqual(guard.GetComponent<EnemyGroupMember>().Home, home);
            Time.timeScale = 20f;
            yield return EndTurn();
            yield return EndTurn();
            foreach (Unit member in groups[1])
            {
                if (awareness.TryGetPost(member, out home))
                {
                    Assert.LessOrEqual(PatrolPlanner.FlatDistance(member.GridPosition, home), EnemyGroupRules.PostRadius);
                }
            }
            groups[1][1].MarkEliminated();
            Assert.IsFalse(awareness.TryGetPost(guard, out _), "un membre perdu : il attaque");
        }

        private static Dictionary<int, List<Unit>> GetGroups()
        {
            var groups = new Dictionary<int, List<Unit>>();
            foreach (Unit enemy in Object.FindAnyObjectByType<EnemyAwareness>().Enemies)
            {
                int id = enemy.GetComponent<EnemyGroupMember>().GroupId;
                if (!groups.TryGetValue(id, out List<Unit> members))
                {
                    groups[id] = members = new List<Unit>();
                }
                members.Add(enemy);
            }
            Assert.AreEqual(3, groups.Count);
            return groups;
        }

        private static void SetBehavior(List<Unit> group, EnemyGroupBehavior behavior)
        {
            foreach (Unit member in group)
            {
                EnemyGroupMember info = member.GetComponent<EnemyGroupMember>();
                info.Configure(info.GroupId, behavior, info.Home);
            }
        }

        // ------------------------------------------------------------------
        // Outils
        // ------------------------------------------------------------------

        private static CampaignState BeginCampaign(MissionType type, int seed)
        {
            // Partie d'essai (numéro de campagne 0) : jamais écrite sur le disque.
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1 };
            state.soldiers.Add(new SoldierRecord { id = 1, name = "Essai Un", classId = "Class_Soldat" });
            state.soldiers.Add(new SoldierRecord { id = 2, name = "Essai Deux", classId = "Class_Archeologue" });
            state.nextSoldierId = 3;
            CampaignSession.Begin(state);
            CampaignSession.BeginMission(new[] { 1, 2 }, "G2R-604", MissionScene, MissionPlanner.CreatePlan(null, false, seed, type));
            return state;
        }

        private IEnumerator StartMission(MissionType type, int seed, int threatLevel = 1)
        {
            MissionPlan plan = MissionPlanner.CreatePlan(null, false, seed, type);
            plan.timeOfDay = TimeOfDay.Day;
            plan.threatLevel = threatLevel;
            MissionMapBuilder.PlanOverrideForTests = plan;
            AsyncOperation loading = SceneManager.LoadSceneAsync(MissionScene, LoadSceneMode.Single);
            while (!loading.isDone)
            {
                yield return null;
            }
            yield return null;
            yield return null;
            builder = Object.FindAnyObjectByType<MissionMapBuilder>();
            mission = Object.FindAnyObjectByType<MissionController>();
            extraction = Object.FindAnyObjectByType<ExtractionController>();
            interact = Object.FindAnyObjectByType<InteractController>();
            selection = Object.FindAnyObjectByType<UnitSelectionController>();
            turns = Object.FindAnyObjectByType<TurnManager>();
            grid = Object.FindAnyObjectByType<GridManager>().Grid;
            Assert.AreEqual(type, mission.Type);
            Assert.IsTrue(Object.FindAnyObjectByType<DeploymentController>().StartMission());
            yield return null;
        }

        private List<Unit> SquadUnits()
        {
            var squad = new List<Unit>();
            foreach (Unit unit in selection.Units)
            {
                if (!unit.IsCaptive)
                {
                    squad.Add(unit);
                }
            }
            return squad;
        }

        /// <summary>Laisse seulement les derniers ennemis de la carte (les autres sont retirés sans fin de mission).</summary>
        private static void RemoveEnemies(int kept)
        {
            var enemies = new List<Unit>();
            foreach (Unit unit in Object.FindObjectsByType<Unit>())
            {
                if (unit.Team == UnitTeam.Enemy)
                {
                    enemies.Add(unit);
                }
            }
            for (int i = kept; i < enemies.Count; i++)
            {
                enemies[i].MarkEliminated();
            }
        }

        private void PlaceNextTo(Unit unit, GridPosition target)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    var cell = new GridPosition(target.X + dx, target.Z + dz);
                    if (grid.TryGetCell(cell, out GridCell gridCell) && gridCell.IsWalkable && !gridCell.IsOccupied
                        && InteractionRules.CanReach(grid, cell, target))
                    {
                        Assert.IsTrue(unit.PlaceAt(cell));
                        return;
                    }
                }
            }
            Assert.Fail($"aucune case libre à côté de {target}");
        }

        private GridPosition FreeArrivalCell()
        {
            foreach (Vector2Int cell in builder.Layout.DeploymentCells)
            {
                var position = new GridPosition(cell.x, cell.y);
                if (!grid.IsOccupied(position))
                {
                    return position;
                }
            }
            Assert.Fail("zone d'arrivée pleine");
            return default;
        }

        private IEnumerator OpenGate(Unit dialer)
        {
            PlaceNextTo(dialer, new GridPosition(builder.Layout.DialDeviceCell.x, builder.Layout.DialDeviceCell.y));
            dialer.GetComponent<UnitActionPoints>().Refill();
            selection.Select(dialer);
            Assert.AreEqual("COMPOSER LA PORTE", interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(extraction.IsGateOpen);
            Assert.IsTrue(Object.FindAnyObjectByType<StargateView>().IsOpen);
            yield return null;
        }

        private IEnumerator LeaveThroughGate(Unit unit)
        {
            if (!extraction.IsInArrivalZone(unit))
            {
                Assert.IsTrue(unit.PlaceAt(FreeArrivalCell()));
            }
            unit.GetComponent<UnitActionPoints>().Refill();
            selection.Select(unit);
            Assert.AreSame(unit, selection.SelectedUnit);
            Assert.AreEqual("PASSER LA PORTE", interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(unit.IsEvacuated);
            yield return null;
        }

        /// <summary>Fin du tour du joueur, phase ennemie, puis tour suivant.</summary>
        private IEnumerator EndTurn()
        {
            int next = turns.TurnNumber + 1;
            yield return WaitUntil(() => turns.CanEndTurn, "fin de tour impossible");
            Assert.IsTrue(turns.EndTurn());
            yield return WaitUntil(() => turns.TurnNumber == next && turns.IsPlayerTurn, $"le tour {next} n'a pas commencé");
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, string message)
        {
            float limit = Time.realtimeSinceStartup + 20f;
            while (!condition())
            {
                Assert.Less(Time.realtimeSinceStartup, limit, message);
                yield return null;
            }
        }
    }
}
