using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
    public sealed class MissionObjectivePlayModeTests : MissionPlayModeTestBase
    {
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
            Assert.IsTrue(captive.IsWantedAlive, "l'ennemi vise d'abord les autres (étape 76)");
            Assert.IsFalse(squad[0].IsWantedAlive);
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

        /// <summary>Étape 76 : deux grenades détruisent le générateur à distance ; les dégâts sont gardés dans la sauvegarde du combat.</summary>
        [UnityTest]
        public IEnumerator Sabotage_TwoGrenadesDestroyTheGenerator()
        {
            yield return StartMission(MissionType.Sabotage, 4245);
            RemoveEnemies(1);
            var sabotage = (SabotageObjective)builder.Objective;
            var explosives = Object.FindAnyObjectByType<GrenadeThrower>();
            Unit thrower = SquadUnits()[0];
            var beside = new GridPosition(sabotage.Cell.X + 1, sabotage.Cell.Z, sabotage.Cell.Level);
            explosives.Detonate(null, beside, 3, 1);
            Assert.AreEqual(6, sabotage.Toughness, "un planeur n'abîme pas le matériel de son camp");
            explosives.Detonate(thrower, new GridPosition(beside.X + 1, beside.Z, beside.Level), 3, 1);
            Assert.AreEqual(6, sabotage.Toughness, "trop loin");
            explosives.Detonate(thrower, beside, 3, 1);
            Assert.AreEqual(3, sabotage.Toughness);
            Assert.IsFalse(sabotage.IsDestroyed);
            Assert.IsTrue(sabotage.IsTimed, "l'ennemi peut encore l'évacuer");
            StringAssert.Contains("3 / 6", sabotage.Describe());
            var saved = new ObjectiveSnapshot();
            sabotage.Capture(saved);
            Assert.AreEqual(3, saved.blastDamage);

            explosives.Detonate(thrower, beside, 3, 1);
            Assert.IsTrue(sabotage.IsDestroyed);
            Assert.IsTrue(mission.IsObjectiveDone);
            Assert.IsFalse(sabotage.IsTimed);
            Assert.IsTrue(sabotage.ShouldLeave);
            Assert.IsTrue(grid.GetCell(sabotage.Cell).IsWalkable);
            yield return EndTurn();
            Assert.IsFalse(mission.IsObjectiveFailed);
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
                if (enemy.GetComponent<Unit>().IsInReserve)
                {
                    continue; // renforts par les anneaux (étape 43)
                }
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
        public IEnumerator LastEnemies_WhoLostTheSquad_SearchForItAgain()
        {
            yield return StartMission(MissionType.Elimination, 4252);
            Dictionary<int, List<Unit>> groups = GetGroups();
            List<Unit> last = groups[1];
            SetBehavior(last, EnemyGroupBehavior.Post);
            foreach (Unit enemy in groups.Where(pair => pair.Key != 1).SelectMany(pair => pair.Value))
            {
                enemy.MarkEliminated();
            }
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            awareness.AlertForTests(1); // en alerte, sans savoir où est l'escouade
            if (last.Count > EnemyGroupRules.HuntMaxEnemies)
            {
                Assert.Inconclusive("groupe trop grand pour cette carte");
            }
            Assert.IsTrue(awareness.TryGetPost(last[0], out _));
            Assert.AreEqual(EnemyCalls.None, awareness.ProcessCalls(), "un tour sans trace : ils attendent");
            Assert.AreEqual(EnemyCalls.Hunt, awareness.ProcessCalls(), "deux tours : ils cherchent");
            var known = new List<GridPosition>();
            awareness.GetKnownSoldierCells(last[0], known);
            Assert.AreEqual(4, known.Count);
            Assert.IsFalse(awareness.TryGetPost(last[0], out _), "ils quittent leur poste");
            Assert.AreEqual(EnemyCalls.None, awareness.ProcessCalls(), "ils savent où aller");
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
    }
}
