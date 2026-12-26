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
        /// <summary>
        /// Vrai si le personnage est encore en jeu : actif, placé sur la grille, ni éliminé, ni mort, ni prisonnier, ni sous l'emprise du Nish'ta.
        /// </summary>
        public static bool IsInPlay(Unit unit)
        {
            return !(unit != null && unit.IsControlled) && IsExposed(unit);
        }

        /// <summary>Vrai si une explosion blesse ce personnage : tous ceux en jeu, et un soldat sous l'emprise du Nish'ta (étape 119).</summary>
        public static bool IsExposed(Unit unit)
        {
            if (unit == null || !unit.isActiveAndEnabled || !unit.IsPlacedOnGrid || unit.IsEliminated || unit.IsCaptive)
            {
                return false;
            }
            return !(unit.TryGetComponent(out Health health) && health.IsDead);
        }

        /// <summary>Vrai si l'observateur voit la cible à moins de rangeInCells cases (jamais un adversaire voilé, sauf de près : étape 118).</summary>
        public static bool CanSee(TacticalGrid grid, Unit observer, Unit target, float rangeInCells, LayerMask sightBlockingLayers)
        {
            return !(observer.Team != target.Team && UnitVeil.Hides(target, observer.GridPosition))
                && CanSeeFrom(grid, observer.GridPosition, target.GridPosition, rangeInCells, sightBlockingLayers);
        }

        /// <summary>
        /// Vrai si un personnage placé sur observerCell verrait targetCell à moins de rangeInCells cases
        /// (sert aussi à l'aperçu des lignes de vue depuis une case de destination).
        /// Les deux bouts d'une échelle se voient toujours (étape 109) : le bord du toit cachait l'un à l'autre, et chacun barrait la route à l'autre.
        /// </summary>
        public static bool CanSeeFrom(TacticalGrid grid, GridPosition observerCell, GridPosition targetCell, float rangeInCells, LayerMask sightBlockingLayers)
        {
            if (grid.AreLinked(observerCell, targetCell))
            {
                return true;
            }
            Vector3 observerFeet = grid.GridToWorld(observerCell);
            Vector3 targetFeet = grid.GridToWorld(targetCell);

            Vector3 flatOffset = targetFeet - observerFeet;
            flatOffset.y = 0f;
            float maxDistance = rangeInCells * grid.CellSize;
            if (flatOffset.sqrMagnitude > maxDistance * maxDistance)
            {
                return false;
            }

            return LineOfSight.HasLineOfSight(observerFeet, targetFeet, sightBlockingLayers);
        }

        /// <summary>Remplit results (vidée d'abord) avec les candidats en jeu qu'un personnage placé sur observerCell verrait.</summary>
        public static void FindVisibleTargetsFrom(TacticalGrid grid, GridPosition observerCell, IReadOnlyList<Unit> candidates,
            float rangeInCells, LayerMask sightBlockingLayers, List<Unit> results)
        {
            results.Clear();
            for (int i = 0; i < candidates.Count; i++)
            {
                Unit candidate = candidates[i];
                if (IsInPlay(candidate) && !UnitCloak.IsHidden(candidate) && CanSeeFrom(grid, observerCell, candidate.GridPosition, rangeInCells, sightBlockingLayers))
                {
                    results.Add(candidate);
                }
            }
        }

        /// <summary>Remplit results (vidée d'abord) avec les candidats en jeu que l'observateur voit (jamais un ennemi camouflé, étape 89).</summary>
        public static void FindVisibleTargets(TacticalGrid grid, Unit observer, IReadOnlyList<Unit> candidates,
            float rangeInCells, LayerMask sightBlockingLayers, List<Unit> results)
        {
            results.Clear();
            for (int i = 0; i < candidates.Count; i++)
            {
                Unit candidate = candidates[i];
                if (IsInPlay(candidate) && !UnitCloak.IsHidden(candidate) && CanSee(grid, observer, candidate, rangeInCells, sightBlockingLayers))
                {
                    results.Add(candidate);
                }
            }
        }
    }
}
