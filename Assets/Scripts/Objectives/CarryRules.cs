using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>Soldat à terre porté par un camarade (étape 45), logique pure testée : où le poser.</summary>
    public static class CarryRules
    {
        /// <summary>Rayon de recherche d'une case libre quand le porteur tombe.</summary>
        private const int MaxDropDistance = 12;

        /// <summary>Case libre à côté du porteur (les 8 cases, sans mur entre les deux) ; les côtés avant les diagonales.</summary>
        public static bool TryFindPutDownCell(TacticalGrid grid, GridPosition carrier, out GridPosition cell)
        {
            cell = default;
            float best = float.MaxValue;
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    var candidate = new GridPosition(carrier.X + dx, carrier.Z + dz, carrier.Level);
                    float distance = dx * dx + dz * dz;
                    if (distance > 0f && distance < best && IsFree(grid, candidate) && InteractionRules.CanReach(grid, carrier, candidate))
                    {
                        best = distance;
                        cell = candidate;
                    }
                }
            }
            return best < float.MaxValue;
        }

        /// <summary>Le porteur tombe : le blessé roule à côté, ou sur la case libre la plus proche s'il n'y a pas de place.</summary>
        public static bool TryFindDropCell(TacticalGrid grid, GridPosition carrier, out GridPosition cell)
        {
            if (TryFindPutDownCell(grid, carrier, out cell))
            {
                return true;
            }
            float best = float.MaxValue;
            for (int z = carrier.Z - MaxDropDistance; z <= carrier.Z + MaxDropDistance; z++)
            {
                for (int x = carrier.X - MaxDropDistance; x <= carrier.X + MaxDropDistance; x++)
                {
                    var candidate = new GridPosition(x, z);
                    float distance = Mathf.Pow(x - carrier.X, 2f) + Mathf.Pow(z - carrier.Z, 2f);
                    if (distance < best && IsFree(grid, candidate))
                    {
                        best = distance;
                        cell = candidate;
                    }
                }
            }
            return best < float.MaxValue;
        }

        private static bool IsFree(TacticalGrid grid, GridPosition position)
        {
            return grid.TryGetCell(position, out GridCell cell) && cell.IsWalkable && !cell.IsOccupied;
        }
    }
}
