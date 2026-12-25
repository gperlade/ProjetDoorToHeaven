using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Core;
using DoorToHeaven.Combat;
using UnityEngine;
using DoorToHeaven.Vision;
using DoorToHeaven.Units;
using DoorToHeaven.Maps;
using DoorToHeaven.Grid;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Patrouilles (étape 41), sur l'objet "EnemyForces". Au début de la phase ennemie, chaque groupe « Patrouille » au repos avance
    /// d'une action le long de sa boucle ; le chef (premier membre en jeu) choisit la case, les autres le suivent.
    /// Un membre qui se déplace dans un cône de vigilance déclenche le tir de réaction, comme tout garde.
    /// Dès qu'un membre voit un soldat, le groupe passe en alerte et joue ses points restants avec les autres.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyAwareness))]
    public sealed class EnemyPatrolController : MonoBehaviour
    {
        private const string LogPrefix = "[EnemyPatrolController] ";
        private const int PatrolActionCost = 1;
        // Un déplacement caché n'est pas montré : il passe vite, sans faire attendre le joueur.
        private const float HiddenSpeedFactor = 6f;
        private const int SearchActions = 4;

        private sealed class Patrol
        {
            public readonly List<GridPosition> Route = new List<GridPosition>();
            public int Next;
        }

        private readonly Dictionary<int, Patrol> patrols = new Dictionary<int, Patrol>();
        private readonly GridPathfinder pathfinder = new GridPathfinder();
        private readonly ReachableArea area = new ReachableArea();
        private readonly List<GridPosition> path = new List<GridPosition>();
        private readonly List<int> groupIds = new List<int>();
        private readonly List<Unit> members = new List<Unit>();
        private readonly List<UnitMovement> moving = new List<UnitMovement>();

        private EnemyAwareness awareness;
        private TurnManager turnManager;
        private CameraController cameraController;
        private GridPosition arrival;
        private int seed = 1;

        /// <summary>Graine de la mission et centre de la zone d'arrivée (les patrouilles ne s'en approchent pas). Réglé par la carte au lancement.</summary>
        public void SetMap(int mapSeed, GridPosition arrivalCell)
        {
            seed = mapSeed;
            arrival = arrivalCell;
        }

        /// <summary>Boucles déjà tracées et prochain point de chaque patrouille, pour la sauvegarde en mission (étape 55).</summary>
        internal void Capture(List<PatrolSnapshot> results)
        {
            foreach (KeyValuePair<int, Patrol> pair in patrols)
            {
                var saved = new PatrolSnapshot { group = pair.Key, next = pair.Value.Next };
                foreach (GridPosition cell in pair.Value.Route)
                {
                    saved.route.Add(new SavedCell(cell));
                }
                results.Add(saved);
            }
            results.Sort((a, b) => a.group.CompareTo(b.group));
        }

        internal void RestoreState(List<PatrolSnapshot> saved)
        {
            patrols.Clear();
            foreach (PatrolSnapshot entry in saved)
            {
                var patrol = new Patrol { Next = entry.next };
                foreach (SavedCell cell in entry.route)
                {
                    patrol.Route.Add(cell.ToPosition());
                }
                patrols[entry.group] = patrol;
            }
        }

        private void Awake()
        {
            awareness = GetComponent<EnemyAwareness>();
            turnManager = FindAnyObjectByType<TurnManager>();
            cameraController = FindAnyObjectByType<CameraController>();
        }

        private bool IsEnemyPhase => turnManager != null && turnManager.Phase == TurnPhase.Enemy;

        /// <summary>
        /// Attend la fin d'un déplacement d'ennemi. Tant que le joueur ne le voit pas, il va plus vite (réglé à chaque image :
        /// il reprend une allure normale dès qu'il apparaît).
        /// </summary>
        public static IEnumerator WaitForArrival(UnitMovement movement)
        {
            while (movement != null && movement.IsMoving)
            {
                movement.SpeedFactor = UnitVisibility.IsVisibleToPlayer(movement) ? 1f : HiddenSpeedFactor;
                yield return null;
            }
            if (movement != null)
            {
                movement.SpeedFactor = 1f;
            }
        }

        /// <summary>Fait avancer toutes les patrouilles au repos. À utiliser avec « yield return » au début de la phase ennemie.</summary>
        public IEnumerator PlayPatrols()
        {
            TacticalGrid grid = awareness.Grid;
            if (grid == null)
            {
                yield break;
            }
            awareness.GetRestingGroups(EnemyGroupBehavior.Patrol, groupIds);
            for (int i = 0; i < groupIds.Count && IsEnemyPhase; i++)
            {
                yield return PlayPatrol(grid, groupIds[i]);
            }
        }

        private IEnumerator PlayPatrol(TacticalGrid grid, int groupId)
        {
            awareness.GetGroupMembers(groupId, members);
            members.RemoveAll(member => !CanWalk(member));
            if (members.Count == 0)
            {
                yield break;
            }

            // Hors de vue et sans soldat en vigilance : tout le groupe part ensemble. Sinon l'un après l'autre, pour que chaque
            // pas puisse déclencher un tir de réaction.
            bool together = !IsAnyVisible() && !IsAnyoneOnOverwatch();
            moving.Clear();
            GridPosition leaderCell = members[0].GridPosition;
            for (int i = 0; i < members.Count; i++)
            {
                Unit member = members[i];
                if (!IsEnemyPhase || awareness.IsEnemyAlerted(member))
                {
                    break; // repéré en route : le reste du groupe jouera son tour normalement
                }
                if (!CanWalk(member) || !member.TryGetComponent(out UnitMovement movement) || !TryChoosePath(grid, groupId, member, movement, i == 0, leaderCell))
                {
                    continue;
                }
                if (!movement.StartMove(path))
                {
                    continue;
                }
                member.GetComponent<UnitActionPoints>().TrySpend(PatrolActionCost);
                if (i == 0)
                {
                    leaderCell = path[path.Count - 1];
                }
                if (together)
                {
                    moving.Add(movement);
                    continue;
                }
                if (cameraController != null && UnitVisibility.IsVisibleToPlayer(member))
                {
                    cameraController.FocusOn(grid.GridToWorld(path[path.Count - 1]));
                }
                yield return WaitForArrival(movement);
                awareness.CheckForVisibleSoldiers();
            }
            for (int i = 0; i < moving.Count; i++)
            {
                yield return WaitForArrival(moving[i]);
            }
            awareness.CheckForVisibleSoldiers();
        }

        private static bool CanWalk(Unit member)
        {
            return TargetFinder.IsInPlay(member) && !UnitStun.IsStunned(member) && UnitSuppression.GetPenalty(member) <= 0
                && member.TryGetComponent(out UnitActionPoints points) && points.Current >= PatrolActionCost;
        }

        /// <summary>Remplit path : le chef va vers le prochain point de la boucle, les autres vers lui.</summary>
        private bool TryChoosePath(TacticalGrid grid, int groupId, Unit member, UnitMovement movement, bool isLeader, GridPosition leaderCell)
        {
            pathfinder.ComputeReachableArea(grid, member.GridPosition, movement.MovementRange, SearchActions, area);
            if (!isLeader)
            {
                GridPosition cell = PatrolPlanner.ChooseFollowerCell(area, leaderCell, movement.MovementRange);
                return cell != member.GridPosition && area.TryGetPath(cell, path);
            }

            if (!patrols.TryGetValue(groupId, out Patrol patrol))
            {
                patrol = new Patrol();
                patrol.Route.AddRange(PatrolPlanner.CreateRoute(area, arrival, new MapRandom(unchecked(seed * 59 + groupId))));
                patrols.Add(groupId, patrol);
                if (patrol.Route.Count == 0)
                {
                    Debug.Log(LogPrefix + $"Groupe {groupId} : aucun trajet de patrouille possible, il reste sur place.", this);
                }
            }
            for (int attempt = 0; attempt < patrol.Route.Count; attempt++)
            {
                GridPosition waypoint = patrol.Route[patrol.Next];
                if (waypoint != member.GridPosition && PatrolPlanner.TryGetStep(area, waypoint, movement.MovementRange, path))
                {
                    return true;
                }
                patrol.Next = (patrol.Next + 1) % patrol.Route.Count; // atteint, ou occupé : point suivant
            }
            return false;
        }

        private bool IsAnyVisible()
        {
            for (int i = 0; i < members.Count; i++)
            {
                if (UnitVisibility.IsVisibleToPlayer(members[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsAnyoneOnOverwatch()
        {
            IReadOnlyList<Unit> soldiers = awareness.Soldiers;
            for (int i = 0; i < soldiers.Count; i++)
            {
                if (soldiers[i] != null && soldiers[i].TryGetComponent(out UnitOverwatch overwatch) && overwatch.IsActive)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
