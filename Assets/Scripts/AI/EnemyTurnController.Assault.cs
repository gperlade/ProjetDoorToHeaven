using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Suite d'EnemyTurnController : l'assaut d'un objectif défendu par l'escouade (étape 49). Certains ennemis courent vers le
    /// générateur et le frappent au contact, sans s'occuper des soldats. Si le chemin est fermé ou s'ils sont sous suppression,
    /// ils se battent comme les autres pendant ce tour.
    /// </summary>
    public sealed partial class EnemyTurnController
    {
        /// <summary>Longueur maximale du chemin cherché vers l'objectif, en cases (toute la carte).</summary>
        private const int AssaultSearchSteps = 400;

        private DefenseObjective assaultObjective;
        private readonly HashSet<Unit> assaulters = new HashSet<Unit>();
        private readonly ReachableArea assaultArea = new ReachableArea();
        private readonly List<GridPosition> assaultPath = new List<GridPosition>();

        /// <summary>Prévient qu'un ennemi va frapper l'objectif défendu (attaquant, dégâts), juste avant le coup.</summary>
        public event System.Action<Unit, int> ObjectiveStrikeAnnounced;

        /// <summary>Objectif à détruire et ennemis qui s'en chargent, donnés au lancement par MissionMapBuilder.</summary>
        public void SetAssault(DefenseObjective objective, IEnumerable<Unit> units)
        {
            assaultObjective = objective;
            assaulters.Clear();
            if (units != null)
            {
                assaulters.UnionWith(units);
            }
        }

        /// <summary>Vrai si cet ennemi court vers l'objectif au lieu de se battre.</summary>
        public bool IsAssaulting(Unit enemy)
        {
            return assaultObjective != null && !assaultObjective.IsOver && assaulters.Contains(enemy);
        }

        /// <summary>
        /// Tour d'un ennemi à l'assaut : il avance vers l'objectif et le frappe tant qu'il a des points. S'il lui en reste à la fin
        /// (chemin fermé, suppression), l'appelant lui fait jouer un tour normal.
        /// </summary>
        private IEnumerator PlayAssault(TacticalGrid grid, Unit enemy, UnitActionPoints points, UnitMovement movement)
        {
            bool cameraOnEnemy = false;
            for (int step = 0; step < 4 && points.Current > 0; step++)
            {
                if (!IsEnemyPhase || !TargetFinder.IsInPlay(enemy) || !IsAssaulting(enemy))
                {
                    yield break;
                }
                bool atContact = InteractionRules.CanReach(grid, enemy.GridPosition, assaultObjective.Cell);
                GridPosition destination = default;
                if (!atContact && (movement == null || UnitSuppression.GetPenalty(enemy) > 0
                    || !TryChooseAssaultDestination(grid, enemy, movement, points.Current, out destination)))
                {
                    yield break; // il ne peut pas approcher : il se bat
                }

                if (atContact && vision != null)
                {
                    vision.Reveal(enemy);
                }
                if (!cameraOnEnemy && UnitVisibility.IsVisibleToPlayer(enemy))
                {
                    cameraOnEnemy = true;
                    cameraController?.FocusOn(enemy.transform.position);
                    yield return new WaitForSeconds(behavior.DelayAfterFocus);
                    if (!IsEnemyPhase)
                    {
                        yield break;
                    }
                }

                if (atContact)
                {
                    yield return StrikeObjective(enemy, points);
                    if (!lastStrikeSucceeded)
                    {
                        yield break;
                    }
                    continue;
                }

                Debug.Log(LogPrefix + $"{enemy.DisplayName} court vers le générateur, en {destination}.", enemy);
                yield return MoveEnemy(enemy, movement, points, destination);
                if (!lastMoveSucceeded)
                {
                    yield break;
                }
                if (UnitVisibility.IsVisibleToPlayer(enemy))
                {
                    yield return new WaitForSeconds(behavior.DelayAfterMove);
                }
            }
        }

        /// <summary>Un coup sur l'objectif (1 point) : les soldats en vigilance réagissent d'abord, puis l'annonce, puis les dégâts.</summary>
        private IEnumerator StrikeObjective(Unit enemy, UnitActionPoints points)
        {
            lastStrikeSucceeded = false;
            if (reactionFire != null)
            {
                yield return reactionFire.ReactBeforeShot(enemy);
                if (!IsEnemyPhase || !TargetFinder.IsInPlay(enemy))
                {
                    yield break;
                }
            }
            int damage = Mathf.Max(1, MeleeRules.RollDamage(MeleeRules.GetAttack(enemy), random));
            ObjectiveStrikeAnnounced?.Invoke(enemy, damage);
            yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
            if (!IsEnemyPhase || !IsAssaulting(enemy) || !TargetFinder.IsInPlay(enemy) || !points.TrySpend(MeleeRules.ActionCost))
            {
                yield break;
            }
            assaultObjective.TakeDamage(damage, enemy);
            lastStrikeSucceeded = true;
            yield return new WaitForSeconds(behavior.DelayAfterShot);
        }

        /// <summary>
        /// Case où se rendre ce tour-ci : la plus avancée, avec les points restants, sur le plus court chemin vers une case au contact
        /// de l'objectif.
        /// </summary>
        private bool TryChooseAssaultDestination(TacticalGrid grid, Unit enemy, UnitMovement movement, int actionPoints, out GridPosition destination)
        {
            destination = default;
            pathfinder.ComputeReachableArea(grid, enemy.GridPosition, AssaultSearchSteps, 1, assaultArea);
            int nearest = int.MaxValue;
            GridPosition contact = default;
            IReadOnlyList<GridPosition> cells = assaultArea.ReachableCells;
            for (int i = 0; i < cells.Count; i++)
            {
                int distance = assaultArea.GetDistance(cells[i]);
                if (distance < nearest && InteractionRules.CanReach(grid, cells[i], assaultObjective.Cell))
                {
                    nearest = distance;
                    contact = cells[i];
                }
            }
            return nearest < int.MaxValue && assaultArea.TryGetPath(contact, assaultPath) && TryAdvanceAlong(grid, enemy, movement, actionPoints, out destination);
        }

        /// <summary>
        /// Case la plus avancée d'assaultPath accessible avec ces points. La zone d'une ou deux actions est laissée dans reachableArea pour MoveEnemy.
        /// </summary>
        private bool TryAdvanceAlong(TacticalGrid grid, Unit enemy, UnitMovement movement, int actionPoints, out GridPosition destination)
        {
            destination = default;
            int actions = Mathf.Clamp(actionPoints, 1, 2);
            pathfinder.ComputeReachableArea(grid, enemy.GridPosition, movement.MovementRange, actions, reachableArea);
            for (int i = assaultPath.Count - 1; i > 0; i--)
            {
                int cost = reachableArea.GetActionCost(assaultPath[i]);
                if (cost > 0 && cost <= actionPoints)
                {
                    destination = assaultPath[i];
                    return true;
                }
            }
            return false;
        }
    }
}
