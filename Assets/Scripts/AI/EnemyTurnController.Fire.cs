using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Feu d'une grenade incendiaire pendant le tour ennemi (étape 124) : celui qui est pris dans les flammes en sort d'abord, avec son premier
    /// point d'action, puis joue normalement. Sous suppression ou assommé, il y reste. Les machines ne brûlent pas et n'y font pas attention.
    /// </summary>
    public sealed partial class EnemyTurnController
    {
        private static bool IsInFire(TacticalGrid grid, Unit enemy) => grid.IsBurning(enemy.GridPosition) && !UnitEnemyType.IsMachine(enemy);

        private IEnumerator LeaveFire(TacticalGrid grid, Unit enemy, UnitMovement movement)
        {
            if (movement == null || movement.IsFixed || !IsInFire(grid, enemy) || UnitStun.IsStunned(enemy) || UnitSuppression.GetPenalty(enemy) > 0
                || !enemy.TryGetComponent(out UnitActionPoints points) || !points.CanSpend(1))
            {
                yield break;
            }
            awareness.UpdateKnowledge();
            awareness.GetKnownSoldierCells(enemy, knownSoldierCells);
            pathfinder.ComputeReachableArea(grid, enemy.GridPosition, movement.MovementRange, 1, reachableArea);
            if (!TryChooseFireExit(grid, enemy, out GridPosition exit))
            {
                Debug.Log(LogPrefix + $"{enemy.DisplayName} ne peut pas sortir des flammes.", enemy);
                yield break;
            }
            Debug.Log(LogPrefix + $"{enemy.DisplayName} sort des flammes, en {exit}.", enemy);
            yield return MoveEnemy(enemy, movement, points, exit);
            if (UnitVisibility.IsVisibleToPlayer(enemy))
            {
                yield return new WaitForSeconds(behavior.DelayAfterMove);
            }
        }

        /// <summary>
        /// Où aller, parmi les cases de la zone calculée : la mieux protégée pour celui qui se met à couvert (la plus proche à égalité), la plus
        /// proche d'un soldat connu pour celui qui fonce au contact.
        /// </summary>
        private bool TryChooseFireExit(TacticalGrid grid, Unit enemy, out GridPosition exit)
        {
            exit = default;
            EnemyTypeData type = UnitEnemyType.GetData(enemy);
            if (enemy.TryGetComponent(out Combatant combatant) && combatant.Weapon != null && (type == null || (type.SeeksCover && !type.IsMeleeOnly)))
            {
                holdsPost = false; // un poste en flammes ne se garde pas
                cellOptions.Clear();
                AddCellOptions(grid, combatant, 1);
                int choice = EnemyDecisionMaker.ChooseBestProtectedCell(cellOptions);
                if (choice >= 0)
                {
                    exit = cellOptions[choice].Cell;
                }
                return choice >= 0;
            }

            bool found = false;
            float best = float.MaxValue;
            IReadOnlyList<GridPosition> cells = reachableArea.ReachableCells;
            for (int i = 0; i < cells.Count; i++)
            {
                if (grid.IsBurning(cells[i]) || reachableArea.GetActionCost(cells[i]) != 1)
                {
                    continue;
                }
                float distance = 0f; // personne en vue : la première case hors du feu, donc la plus proche
                for (int k = 0; k < knownSoldierCells.Count; k++)
                {
                    float toSoldier = PatrolPlanner.FlatDistance(cells[i], knownSoldierCells[k]);
                    distance = k == 0 ? toSoldier : Mathf.Min(distance, toSoldier);
                }
                if (!found || distance < best)
                {
                    found = true;
                    best = distance;
                    exit = cells[i];
                }
            }
            return found;
        }
    }
}
