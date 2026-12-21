using System.Collections.Generic;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Qui voit qui : règles communes au mode visée du joueur et à l'intelligence artificielle ennemie.
    /// Une cible est visible si elle est encore en jeu, à portée (distance à vol d'oiseau entre les centres
    /// des cases) et en ligne de vue (LineOfSight).
    /// </summary>
    public static class TargetFinder
    {
        /// <summary>Vrai si le personnage est encore en jeu : actif, placé sur la grille, ni éliminé ni mort.</summary>
        public static bool IsInPlay(Unit unit)
        {
            if (unit == null || !unit.isActiveAndEnabled || !unit.IsPlacedOnGrid || unit.IsEliminated)
            {
                return false;
            }
            return !(unit.TryGetComponent(out Health health) && health.IsDead);
        }

        /// <summary>Vrai si l'observateur voit la cible à moins de rangeInCells cases.</summary>
        public static bool CanSee(TacticalGrid grid, Unit observer, Unit target, float rangeInCells, LayerMask sightBlockingLayers)
        {
            Vector3 observerFeet = grid.GridToWorld(observer.GridPosition);
            Vector3 targetFeet = grid.GridToWorld(target.GridPosition);

            Vector3 flatOffset = targetFeet - observerFeet;
            flatOffset.y = 0f;
            float maxDistance = rangeInCells * grid.CellSize;
            if (flatOffset.sqrMagnitude > maxDistance * maxDistance)
            {
                return false;
            }

            return LineOfSight.HasLineOfSight(observerFeet, targetFeet, sightBlockingLayers);
        }

        /// <summary>Remplit results (vidée d'abord) avec les candidats en jeu que l'observateur voit.</summary>
        public static void FindVisibleTargets(TacticalGrid grid, Unit observer, IReadOnlyList<Unit> candidates,
            float rangeInCells, LayerMask sightBlockingLayers, List<Unit> results)
        {
            results.Clear();
            for (int i = 0; i < candidates.Count; i++)
            {
                Unit candidate = candidates[i];
                if (IsInPlay(candidate) && CanSee(grid, observer, candidate, rangeInCells, sightBlockingLayers))
                {
                    results.Add(candidate);
                }
            }
        }
    }
}
