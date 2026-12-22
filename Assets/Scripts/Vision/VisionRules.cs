using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Vision
{
    /// <summary>
    /// Règles du brouillard de guerre (GameDesign, section « Brouillard de guerre »), sans dépendance à la scène :
    /// un personnage est vu par l'escouade si au moins un soldat le voit (ligne de vue, distance de vue de 20 cases).
    /// </summary>
    public static class VisionRules
    {
        /// <summary>Distance de vue des soldats, en cases (validée : 20, comme la portée des fusils).</summary>
        public const float DefaultVisionRangeInCells = 20f;

        /// <summary>
        /// Case depuis laquelle le personnage voit et est vu : celle où se trouve son modèle.
        /// Pendant un déplacement, c'est la dernière case atteinte (Unit.GridPosition est déjà la destination).
        /// </summary>
        public static GridPosition GetVisionCell(TacticalGrid grid, Unit unit)
        {
            return grid.WorldToGrid(unit.transform.position);
        }

        /// <summary>Vrai si au moins un des observateurs voit la case cible.</summary>
        public static bool IsCellSeenByAny(TacticalGrid grid, IReadOnlyList<GridPosition> observerCells, GridPosition targetCell,
            float rangeInCells, LayerMask sightBlockingLayers)
        {
            for (int i = 0; i < observerCells.Count; i++)
            {
                if (TargetFinder.CanSeeFrom(grid, observerCells[i], targetCell, rangeInCells, sightBlockingLayers))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
