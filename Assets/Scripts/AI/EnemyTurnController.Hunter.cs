using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Tour de l'Ashrak (étape 89), assassin invisible sans arme à distance. Il sait toujours où est l'équipe : il suit ses traces.
    /// - Il se camoufle, sauf si on l'a blessé (UnitCloak.BeginTurn).
    /// - Sa cible à portée de lame ce tour-ci : il y va et la frappe, une seule fois. Sinon, n'importe quel soldat à portée.
    /// - Personne à portée : il approche de sa cible, en restant hors de la distance où on le devine.
    /// Les choix eux-mêmes sont dans HunterRules (logique pure, testée).
    /// </summary>
    public sealed partial class EnemyTurnController
    {
        /// <summary>L'Ashrak vient d'entrer en chasse (paramètre : lui).</summary>
        public event System.Action<Unit> HunterAnnounced;

        private readonly List<Unit> hunted = new List<Unit>();
        private readonly List<bool> hunterCellSafe = new List<bool>();
        private readonly List<float> hunterDistances = new List<float>();

        private IEnumerator PlayHunter(TacticalGrid grid, Unit enemy, UnitCloak cloak, UnitActionPoints points, UnitMovement movement)
        {
            holdsPost = false;
            if (points.Current <= 0 || UnitStun.IsStunned(enemy))
            {
                yield break;
            }
            cloak.BeginTurn();
            if (UnitVisibility.IsVisibleToPlayer(enemy))
            {
                cameraController?.FocusOn(enemy.transform.position);
                yield return new WaitForSeconds(behavior.DelayAfterFocus);
            }

            for (int step = 0; step < 3; step++)
            {
                if (!IsEnemyPhase || !TargetFinder.IsInPlay(enemy) || points.Current <= 0 || !FindHunted())
                {
                    yield break;
                }
                bool canMove = movement != null && UnitSuppression.GetPenalty(enemy) <= 0;
                if (canMove)
                {
                    pathfinder.ComputeReachableArea(grid, enemy.GridPosition, movement.MovementRange, Mathf.Clamp(points.Current, 1, 2), reachableArea);
                }
                Unit prey = hunted.Contains(cloak.Prey) ? cloak.Prey : null;

                // 1. Quelqu'un à frapper tout de suite, ou après un seul déplacement ; sa cible d'abord.
                Unit target = prey != null && IsInBladeReach(grid, enemy, prey) ? prey : null;
                GridPosition destination = default;
                bool moves = target == null && canMove && prey != null && TryFindStrikeCell(grid, prey, points.Current, out destination);
                if (target == null && !moves)
                {
                    target = melee != null ? melee.FindTargetAmong(enemy, hunted) : null;
                    moves = target == null && canMove && TryFindStrikeCell(grid, null, points.Current, out destination);
                }
                if (target != null)
                {
                    cloak.Drop(); // avant les tirs de réaction : tout le monde le voit
                    vision?.Reveal(enemy);
                    yield return StrikeInMelee(enemy, points, target);
                    points.SpendAll(); // une seule frappe par tour
                    yield break;
                }
                // 2. Personne à portée : il se rapproche, sans se faire deviner.
                if (!moves && !(canMove && TryFindStalkCell(grid, enemy, prey, points.Current, out destination)))
                {
                    yield break;
                }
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

        /// <summary>Soldats encore debout sur la carte.</summary>
        private bool FindHunted()
        {
            hunted.Clear();
            foreach (Unit soldier in awareness.Soldiers)
            {
                if (TargetFinder.IsInPlay(soldier))
                {
                    hunted.Add(soldier);
                }
            }
            return hunted.Count > 0;
        }

        private static bool IsInBladeReach(TacticalGrid grid, Unit enemy, Unit target)
        {
            return MeleeRules.CanReach(grid, enemy.GridPosition, target.GridPosition);
        }

        /// <summary>Case au contact de ce soldat (null : de n'importe lequel), en gardant un point pour frapper.</summary>
        private bool TryFindStrikeCell(TacticalGrid grid, Unit target, int actionPoints, out GridPosition destination)
        {
            destination = default;
            meleeCosts.Clear();
            meleeAdjacent.Clear();
            IReadOnlyList<GridPosition> cells = reachableArea.ReachableCells;
            for (int i = 0; i < cells.Count; i++)
            {
                bool adjacent = false;
                for (int k = 0; k < hunted.Count && !adjacent; k++)
                {
                    adjacent = (target == null || hunted[k] == target) && MeleeRules.CanReach(grid, cells[i], hunted[k].GridPosition);
                }
                meleeCosts.Add(reachableArea.GetActionCost(cells[i]));
                meleeAdjacent.Add(adjacent);
            }
            int choice = EnemyDecisionMaker.ChooseMeleeApproach(meleeCosts, meleeAdjacent, actionPoints - MeleeRules.ActionCost);
            if (choice < 0)
            {
                return false;
            }
            destination = cells[choice];
            return true;
        }

        /// <summary>Case qui le rapproche de sa cible (à défaut, du soldat le plus proche) sans entrer dans la zone où on le devine.</summary>
        private bool TryFindStalkCell(TacticalGrid grid, Unit enemy, Unit prey, int actionPoints, out GridPosition destination)
        {
            destination = default;
            knownSoldierCells.Clear();
            foreach (Unit soldier in hunted)
            {
                if (prey == null || soldier == prey)
                {
                    knownSoldierCells.Add(soldier.GridPosition);
                }
            }
            meleeCells.Clear();
            meleeCosts.Clear();
            hunterCellSafe.Clear();
            hunterDistances.Clear();
            usesApproachField = PrepareApproachField(grid, enemy);
            float current = DistanceToNearestKnownSoldier(grid, enemy.GridPosition);
            IReadOnlyList<GridPosition> cells = reachableArea.ReachableCells;
            for (int i = 0; i < cells.Count; i++)
            {
                meleeCells.Add(cells[i]);
                meleeCosts.Add(reachableArea.GetActionCost(cells[i]));
                hunterCellSafe.Add(IsOutsideRevealZone(grid, cells[i]));
                hunterDistances.Add(DistanceToNearestKnownSoldier(grid, cells[i]));
            }
            usesApproachField = false;
            int choice = HunterRules.ChooseStalkCell(meleeCosts, hunterDistances, hunterCellSafe, actionPoints, current);
            if (choice < 0)
            {
                return false;
            }
            destination = meleeCells[choice];
            return true;
        }

        private bool IsOutsideRevealZone(TacticalGrid grid, GridPosition cell)
        {
            foreach (Unit soldier in hunted)
            {
                // Derrière un mur, il peut être tout près sans être deviné.
                if (TargetFinder.CanSeeFrom(grid, soldier.GridPosition, cell, UnitCloak.RevealRadius + HunterRules.SafetyMargin, sightBlockingLayers))
                {
                    return false;
                }
            }
            return true;
        }
    }

    /// <summary>Choix de l'Ashrak (étape 89), logique pure testée.</summary>
    public static class HunterRules
    {
        /// <summary>Case gardée en plus entre lui et la zone où on le devine.</summary>
        public const float SafetyMargin = 1f;

        /// <summary>
        /// Case d'attente : la plus proche de sa cible parmi celles où personne ne le devine ; à distance égale, la moins chère. Si le seul
        /// chemin passe près d'un soldat, il le prend quand même. Retourne -1 si aucune case ne le rapproche.
        /// </summary>
        public static int ChooseStalkCell(IReadOnlyList<int> costs, IReadOnlyList<float> distances, IReadOnlyList<bool> safe, int actionPoints,
            float currentDistance)
        {
            int best = ChooseCloser(costs, distances, safe, actionPoints, currentDistance);
            return best >= 0 ? best : ChooseCloser(costs, distances, null, actionPoints, currentDistance);
        }

        private static int ChooseCloser(IReadOnlyList<int> costs, IReadOnlyList<float> distances, IReadOnlyList<bool> safe, int actionPoints,
            float currentDistance)
        {
            int best = -1;
            for (int i = 0; i < costs.Count; i++)
            {
                if ((safe != null && !safe[i]) || costs[i] <= 0 || costs[i] > actionPoints || distances[i] >= currentDistance)
                {
                    continue;
                }
                if (best < 0 || distances[i] < distances[best] || (distances[i] == distances[best] && costs[i] < costs[best]))
                {
                    best = i;
                }
            }
            return best;
        }
    }
}
