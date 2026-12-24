using System;
using System.Collections.Generic;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Trajet d'une patrouille (étape 41, logique pure) : une boucle de trois points autour de la position de départ,
    /// et la case où chaque membre s'arrête à la fin de son tour.
    /// </summary>
    public static class PatrolPlanner
    {
        /// <summary>Distance de marche entre le départ et les points du trajet, en cases.</summary>
        public const int MinWaypointSteps = 6;
        public const int MaxWaypointSteps = 14;
        /// <summary>Une patrouille ne s'approche pas à moins de cette distance de la zone d'arrivée (à vol d'oiseau).</summary>
        public const int MinDistanceToArrival = 18;

        /// <summary>
        /// Boucle de trois points : deux cases tirées au hasard, éloignées l'une de l'autre, puis le départ.
        /// area : zone de marche depuis le départ. Vide si aucune case ne convient (le groupe reste alors sur place).
        /// </summary>
        public static List<GridPosition> CreateRoute(ReachableArea area, GridPosition arrival, MapRandom random)
        {
            if (area == null) throw new ArgumentNullException(nameof(area));
            if (random == null) throw new ArgumentNullException(nameof(random));

            var candidates = new List<GridPosition>();
            foreach (GridPosition cell in area.ReachableCells)
            {
                int steps = area.GetDistance(cell);
                if (steps >= MinWaypointSteps && steps <= MaxWaypointSteps && cell.Level == 0 && FlatDistance(cell, arrival) >= MinDistanceToArrival)
                {
                    candidates.Add(cell);
                }
            }
            var route = new List<GridPosition>();
            if (candidates.Count == 0)
            {
                return route;
            }

            GridPosition first = candidates[random.Next(0, candidates.Count)];
            GridPosition second = first;
            float bestSpread = 0f;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                GridPosition candidate = candidates[random.Next(0, candidates.Count)];
                float spread = FlatDistance(candidate, first);
                if (spread > bestSpread)
                {
                    bestSpread = spread;
                    second = candidate;
                }
            }
            route.Add(first);
            if (second != first)
            {
                route.Add(second);
            }
            route.Add(area.Origin);
            return route;
        }

        /// <summary>
        /// Chemin vers le point du trajet, coupé à maxSteps cases. Retourne false si le point ne peut pas être atteint.
        /// path contient la case de départ en premier.
        /// </summary>
        public static bool TryGetStep(ReachableArea area, GridPosition waypoint, int maxSteps, List<GridPosition> path)
        {
            if (area == null || !area.TryGetPath(waypoint, path) || path.Count < 2)
            {
                return false;
            }
            if (path.Count > maxSteps + 1)
            {
                path.RemoveRange(maxSteps + 1, path.Count - maxSteps - 1);
            }
            return true;
        }

        /// <summary>
        /// Case d'un membre qui suit le chef : la plus proche de lui sans le coller (2 cases d'écart si possible), à maxSteps cases au plus.
        /// Retourne la case actuelle s'il n'y a pas mieux.
        /// </summary>
        public static GridPosition ChooseFollowerCell(ReachableArea area, GridPosition leader, int maxSteps)
        {
            GridPosition best = area.Origin;
            float bestScore = Score(area.Origin, leader, 0);
            foreach (GridPosition cell in area.ReachableCells)
            {
                int steps = area.GetDistance(cell);
                if (steps <= 0 || steps > maxSteps)
                {
                    continue;
                }
                float score = Score(cell, leader, steps);
                if (score < bestScore - 0.001f)
                {
                    bestScore = score;
                    best = cell;
                }
            }
            return best;
        }

        // Écart à la bonne distance du chef, puis le trajet le plus court.
        private static float Score(GridPosition cell, GridPosition leader, int steps)
        {
            return Mathf.Abs(FlatDistance(cell, leader) - 2f) + (cell.Level != leader.Level ? 3f : 0f) + steps * 0.01f;
        }

        internal static float FlatDistance(GridPosition a, GridPosition b)
        {
            float dx = a.X - b.X, dz = a.Z - b.Z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
