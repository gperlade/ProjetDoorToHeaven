using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Portée d'une interaction (étape 40d, logique pure testée) : la case de l'objet ou l'une des 8 cases autour,
    /// à 1 m de hauteur au plus, sans mur, fenêtre ni porte fermée entre les deux (on peut se pencher par-dessus un muret).
    /// </summary>
    public static class InteractionRules
    {
        /// <summary>Coût d'une interaction en points d'action.</summary>
        public const int ActionCost = 1;

        /// <summary>Différence de hauteur maximale, en mètres.</summary>
        public const float MaxHeightDifference = 1.05f;

        public static bool CanReach(TacticalGrid grid, GridPosition from, GridPosition to)
        {
            int dx = to.X - from.X, dz = to.Z - from.Z;
            if (grid == null || Mathf.Abs(dx) > 1 || Mathf.Abs(dz) > 1 || !grid.IsInside(from) || !grid.IsInside(to))
            {
                return false;
            }
            if (Mathf.Abs(grid.GetCell(from).SurfaceHeight - grid.GetCell(to).SurfaceHeight) > MaxHeightDifference)
            {
                return false;
            }
            if (dx == 0 && dz == 0)
            {
                return true;
            }
            if (dx == 0 || dz == 0)
            {
                return IsOpen(grid, from, to);
            }
            // En diagonale : par l'un des deux coins.
            var cornerA = new GridPosition(to.X, from.Z, from.Level);
            var cornerB = new GridPosition(from.X, to.Z, from.Level);
            return (IsOpen(grid, from, cornerA) && IsOpen(grid, cornerA, to)) || (IsOpen(grid, from, cornerB) && IsOpen(grid, cornerB, to));
        }

        /// <summary>
        /// Porte fermée sur l'un des 4 côtés de cette case (étape 50). behind : seulement si un personnage de ce camp se tient juste derrière,
        /// ce qui empêche d'ouvrir la porte en la franchissant.
        /// </summary>
        public static bool TryFindClosedDoor(TacticalGrid grid, GridPosition cell, out IGridDoor door, UnitTeam? behind = null)
        {
            door = null;
            if (grid == null || !grid.IsInside(cell))
            {
                return false;
            }
            for (int i = 0; i < GridPosition.CardinalDirections.Count; i++)
            {
                GridPosition other = cell + GridPosition.CardinalDirections[i];
                if (grid.TryGetClosedDoorBetween(cell, other, out IGridDoor found)
                    && (behind == null || (grid.TryGetCell(other, out GridCell otherCell) && otherCell.Occupant is Unit unit && unit.Team == behind)))
                {
                    door = found;
                    return true;
                }
            }
            return false;
        }

        private static bool IsOpen(TacticalGrid grid, GridPosition from, GridPosition to)
        {
            if (!grid.TryGetEdgeBetween(from, to, out CellEdge edge))
            {
                return false;
            }
            return edge.Kind != EdgeKind.Wall && edge.Kind != EdgeKind.Window && !grid.TryGetClosedDoorBetween(from, to, out _);
        }
    }
}
