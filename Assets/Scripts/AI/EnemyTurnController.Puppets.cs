using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Soldats sous l'emprise du Nish'ta (étape 119) : au début du tour ennemi, chacun tire une fois sur le camarade qu'il a le plus de chances
    /// de toucher. S'il n'en voit pas, il va d'abord chercher une case d'où il en voit un ; chargeur vide, il recharge. Rien d'autre : ni
    /// grenade, ni compétence.
    /// </summary>
    public sealed partial class EnemyTurnController
    {
        private readonly List<Unit> comrades = new List<Unit>();
        private readonly ShotPrediction controlledShot = new ShotPrediction();
        private readonly ShotPrediction controlledCandidate = new ShotPrediction();

        /// <summary>Prévient qu'un soldat contrôlé va tirer sur un camarade (soldat, cible, chance de toucher).</summary>
        public event System.Action<Unit, Unit, int> ControlledShotAnnounced;

        private IEnumerator PlayControlledSoldiers()
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            IReadOnlyList<Unit> squad = awareness.Soldiers;
            for (int i = 0; grid != null && shots != null && i < squad.Count; i++)
            {
                Unit soldier = squad[i];
                if (soldier != null && soldier.IsControlled && soldier.TryGetComponent(out Combatant combatant) && combatant.Weapon != null)
                {
                    yield return PlayControlledSoldier(grid, soldier, combatant);
                    if (!IsEnemyPhase)
                    {
                        yield break;
                    }
                }
            }
        }

        private IEnumerator PlayControlledSoldier(TacticalGrid grid, Unit soldier, Combatant combatant)
        {
            if (!UnitAmmo.HasAmmo(soldier))
            {
                if (soldier.TryGetComponent(out UnitAmmo ammo) && ammo.IsReloadable)
                {
                    ammo.Reload();
                    ReloadAnnounced?.Invoke(soldier);
                    yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
                }
                else if (soldier.TryGetComponent(out UnitSidearm sidearm))
                {
                    sidearm.TrySwap(); // arme de poing vide : il reprend l'autre
                }
                yield break; // son tour y est passé
            }
            if (cameraController != null)
            {
                cameraController.FocusOn(soldier.transform.position);
            }
            if (!TryChooseControlledShot(grid, soldier, combatant) && soldier.TryGetComponent(out UnitMovement movement)
                && TryFindFiringCell(grid, soldier, combatant, movement, out GridPosition destination)
                && reachableArea.TryGetPath(destination, path) && movement.StartMove(path, false))
            {
                Debug.Log(LogPrefix + $"{soldier.DisplayName}, sous l'emprise du Nish'ta, va en {destination}.", soldier);
                yield return EnemyPatrolController.WaitForArrival(movement);
                if (!IsEnemyPhase || !soldier.IsControlled)
                {
                    yield break;
                }
            }
            if (!TryChooseControlledShot(grid, soldier, combatant))
            {
                yield break;
            }
            ControlledShotAnnounced?.Invoke(soldier, controlledShot.Target, controlledShot.HitChance);
            yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
            if (IsEnemyPhase && soldier.IsControlled && TargetFinder.IsInPlay(controlledShot.Target) && shots.Fire(controlledShot, false))
            {
                yield return new WaitForSeconds(behavior.DelayAfterShot);
            }
        }

        /// <summary>Remplit controlledShot avec son meilleur tir ; faux s'il ne voit personne.</summary>
        private bool TryChooseControlledShot(TacticalGrid grid, Unit soldier, Combatant combatant)
        {
            TargetFinder.FindVisibleTargets(grid, soldier, awareness.Soldiers, combatant.ShotRangeInCells, sightBlockingLayers, comrades);
            Unit best = null;
            int bestChance = -1;
            for (int i = 0; i < comrades.Count; i++)
            {
                controlledCandidate.Compute(grid, soldier, combatant, comrades[i]);
                if (controlledCandidate.HitChance > bestChance)
                {
                    best = comrades[i];
                    bestChance = controlledCandidate.HitChance;
                }
            }
            if (best == null)
            {
                return false;
            }
            controlledShot.Compute(grid, soldier, combatant, best);
            return true;
        }

        /// <summary>Case la plus proche, à une action de déplacement, d'où il voit un camarade.</summary>
        private bool TryFindFiringCell(TacticalGrid grid, Unit soldier, Combatant combatant, UnitMovement movement, out GridPosition destination)
        {
            destination = default;
            pathfinder.ComputeReachableArea(grid, soldier.GridPosition, movement.MovementRange, 1, reachableArea);
            IReadOnlyList<GridPosition> cells = reachableArea.ReachableCells;
            float nearest = float.MaxValue;
            Vector3 feet = grid.GridToWorld(soldier.GridPosition);
            for (int i = 0; i < cells.Count; i++)
            {
                float distance = (grid.GridToWorld(cells[i]) - feet).sqrMagnitude;
                if (distance < nearest && SeesComradeFrom(grid, cells[i], combatant.ShotRangeInCells))
                {
                    nearest = distance;
                    destination = cells[i];
                }
            }
            return nearest < float.MaxValue;
        }

        private bool SeesComradeFrom(TacticalGrid grid, GridPosition cell, float rangeInCells)
        {
            IReadOnlyList<Unit> squad = awareness.Soldiers;
            for (int i = 0; i < squad.Count; i++)
            {
                if (TargetFinder.IsInPlay(squad[i]) && TargetFinder.CanSeeFrom(grid, cell, squad[i].GridPosition, rangeInCells, sightBlockingLayers))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
