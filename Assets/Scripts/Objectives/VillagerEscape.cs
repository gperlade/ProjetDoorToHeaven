using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Ce qui est commun aux villageois à évacuer (étape 105) et aux habitants cachés (étape 149) : leur fuite, et l'effet d'une explosion.
    /// </summary>
    internal static class VillagerEscape
    {
        /// <summary>Longueur du chemin montré quand un habitant s'enfuit, en cases : ensuite il disparaît.</summary>
        private const int RunLength = 9;

        private static readonly GridPathfinder Pathfinder = new GridPathfinder();
        private static readonly ReachableArea Area = new ReachableArea();
        private static readonly List<GridPosition> Path = new List<GridPosition>();

        /// <summary>Premières cases du chemin vers la zone d'arrivée ; null s'il n'y en a pas.</summary>
        public static List<Vector3> FindWayOut(TacticalGrid grid, GridPosition from, GridPosition arrival)
        {
            Pathfinder.ComputeReachableArea(grid, from, 200, 1, Area);
            GridPosition best = from;
            float nearest = float.MaxValue;
            foreach (GridPosition cell in Area.ReachableCells)
            {
                float distance = Area.GetDistance(cell) <= RunLength ? Vector2.Distance(new Vector2(cell.X, cell.Z), new Vector2(arrival.X, arrival.Z)) : float.MaxValue;
                if (distance < nearest)
                {
                    nearest = distance;
                    best = cell;
                }
            }
            if (nearest == float.MaxValue || !Area.TryGetPath(best, Path))
            {
                return null;
            }
            var points = new List<Vector3>();
            foreach (GridPosition cell in Path)
            {
                points.Add(grid.GridToWorld(cell));
            }
            return points;
        }

        /// <summary>Vrai si cette explosion atteint cette case.</summary>
        public static bool IsHit(GridPosition cell, GrenadeExplosion explosion) => cell.Level == explosion.Center.Level
            && Mathf.Max(Mathf.Abs(cell.X - explosion.Center.X), Mathf.Abs(cell.Z - explosion.Center.Z)) <= explosion.Radius;

        public static bool Contains(IReadOnlyList<GridPosition> cells, GridPosition cell)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                if (cells[i] == cell)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>« ATTENTION : 2 villageois seraient tués » en couleur, ou vide.</summary>
        public static string FormatBlastWarning(int count, string one, string many)
        {
            return count == 0 ? string.Empty : $"<color=#FF8A70>ATTENTION : {(count == 1 ? $"1 {one} serait tué" : $"{count} {many} seraient tués")}</color>";
        }
    }
}
