using System;
using System.Collections.Generic;

namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Recherche de chemin sur la grille tactique : parcours en largeur (BFS).
    ///
    /// Depuis la case de départ, on "inonde" la grille couche par couche : d'abord les cases à 1 pas,
    /// puis celles à 2 pas, etc. La première fois qu'une case est atteinte, c'est forcément
    /// par le chemin le plus court (tous les pas coûtent pareil et il n'y a pas de diagonale).
    ///
    /// Règles d'un pas : la règle de marche de la grille (TacticalGrid.CanMoveBetween : voisines,
    /// praticables, écart de hauteur limité) et l'interdiction de traverser ou d'atteindre
    /// une case occupée par quelqu'un d'autre.
    ///
    /// L'objet garde ses listes de travail d'un calcul à l'autre : pas d'allocation mémoire inutile.
    /// </summary>
    public sealed class GridPathfinder
    {
        private readonly Queue<GridPosition> frontier = new Queue<GridPosition>();
        private readonly List<GridPosition> neighbors = new List<GridPosition>(4);

        /// <summary>
        /// Calcule les cases atteignables depuis origin avec au plus stepsPerAction × actions pas.
        /// </summary>
        /// <param name="result">Résultat à réutiliser ; si null, un nouveau est créé.</param>
        /// <param name="groundOnly">Vrai : sans emprunter les échelles (véhicule, étape 106).</param>
        /// <param name="stepsBefore">Pas déjà utilisés pour arriver à origin, un point de passage (étape 130) : ils comptent dans les distances.</param>
        public ReachableArea ComputeReachableArea(TacticalGrid grid, GridPosition origin, int stepsPerAction, int actions, ReachableArea result = null, bool groundOnly = false,
            int stepsBefore = 0)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            if (!grid.IsInside(origin)) throw new ArgumentOutOfRangeException(nameof(origin), $"La case de départ {origin} est hors de la grille.");
            if (stepsPerAction < 0) throw new ArgumentOutOfRangeException(nameof(stepsPerAction), "La portée ne peut pas être négative.");
            if (actions < 0) throw new ArgumentOutOfRangeException(nameof(actions), "Le nombre d'actions ne peut pas être négatif.");

            result ??= new ReachableArea();
            result.Reset(grid, origin, stepsPerAction, actions, Math.Max(0, stepsBefore));

            int maxSteps = stepsPerAction * actions;
            frontier.Clear();
            frontier.Enqueue(origin);

            while (frontier.Count > 0)
            {
                GridPosition current = frontier.Dequeue();
                int nextDistance = result.GetDistance(current) + 1;
                if (nextDistance > maxSteps)
                {
                    continue;
                }

                grid.GetReachableNeighbors(current, neighbors);
                for (int i = 0; i < neighbors.Count; i++)
                {
                    GridPosition neighbor = neighbors[i];
                    if (result.IsVisited(neighbor) || grid.IsOccupied(neighbor) || (groundOnly && grid.AreLinked(current, neighbor)))
                    {
                        continue;
                    }

                    result.Visit(neighbor, current, nextDistance);
                    frontier.Enqueue(neighbor);
                }
            }

            return result;
        }
    }
}
