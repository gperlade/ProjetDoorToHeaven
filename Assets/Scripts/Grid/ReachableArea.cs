using System;
using System.Collections.Generic;

namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Résultat d'une recherche de chemin : les cases qu'un soldat peut atteindre depuis sa case,
    /// avec leur distance (en cases) et le chemin pour y aller.
    ///
    /// L'objet est réutilisable : GridPathfinder le remplit à nouveau à chaque calcul,
    /// sans recréer ses tableaux (pas d'allocation mémoire inutile).
    /// </summary>
    public sealed class ReachableArea
    {
        /// <summary>Distance des cases non atteignables.</summary>
        public const int Unreachable = -1;

        // Rangés par colonne et par étage : [x, z, étage].
        private int[,,] distances;
        private GridPosition[,,] previous;
        private readonly List<GridPosition> reachableCells = new List<GridPosition>();

        public TacticalGrid Grid { get; private set; }

        /// <summary>Case de départ (celle du soldat).</summary>
        public GridPosition Origin { get; private set; }

        /// <summary>Nombre de cases parcourues avec une action de déplacement.</summary>
        public int StepsPerAction { get; private set; }

        /// <summary>Nombre d'actions de déplacement prises en compte.</summary>
        public int Actions { get; private set; }

        public int MaxSteps => StepsPerAction * Actions;

        /// <summary>Toutes les cases atteignables, sans la case de départ.</summary>
        public IReadOnlyList<GridPosition> ReachableCells => reachableCells;

        /// <summary>Vrai si on peut se rendre sur cette case (la case de départ n'est pas une destination).</summary>
        public bool IsReachable(GridPosition position)
        {
            return GetDistance(position) > 0;
        }

        /// <summary>Distance en cases depuis le départ : 0 pour le départ, Unreachable si non atteignable.</summary>
        public int GetDistance(GridPosition position)
        {
            if (Grid == null || !Grid.IsInside(position))
            {
                return Unreachable;
            }
            return distances[position.X, position.Z, position.Level];
        }

        /// <summary>
        /// Nombre d'actions nécessaires pour atteindre la case : 1 jusqu'à StepsPerAction cases (zone bleue),
        /// 2 au-delà (zone jaune)… 0 si la case n'est pas une destination possible.
        /// </summary>
        public int GetActionCost(GridPosition position)
        {
            int distance = GetDistance(position);
            if (distance <= 0 || StepsPerAction <= 0)
            {
                return 0;
            }
            return (distance + StepsPerAction - 1) / StepsPerAction; // division arrondie au supérieur
        }

        /// <summary>
        /// Remplit la liste avec le chemin, de la case de départ (incluse) à la destination (incluse).
        /// Retourne false (liste vide) si la destination n'est pas atteignable.
        /// </summary>
        public bool TryGetPath(GridPosition destination, List<GridPosition> path)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));

            path.Clear();
            if (!IsReachable(destination))
            {
                return false;
            }

            // On remonte de la destination vers le départ, puis on inverse la liste.
            GridPosition current = destination;
            path.Add(current);
            while (current != Origin)
            {
                current = previous[current.X, current.Z, current.Level];
                path.Add(current);
            }
            path.Reverse();
            return true;
        }

        // --- Utilisé par GridPathfinder pendant le calcul ---

        /// <summary>stepsBefore : pas déjà faits avant origin (étape 130) ; origin est alors un point de passage, où l'on peut s'arrêter.</summary>
        internal void Reset(TacticalGrid grid, GridPosition origin, int stepsPerAction, int actions, int stepsBefore = 0)
        {
            Grid = grid;
            Origin = origin;
            StepsPerAction = stepsPerAction;
            Actions = actions;
            reachableCells.Clear();

            if (distances == null || distances.GetLength(0) != grid.Width || distances.GetLength(1) != grid.Depth)
            {
                distances = new int[grid.Width, grid.Depth, TacticalGrid.LevelCount];
                previous = new GridPosition[grid.Width, grid.Depth, TacticalGrid.LevelCount];
            }

            for (int x = 0; x < grid.Width; x++)
            {
                for (int z = 0; z < grid.Depth; z++)
                {
                    for (int level = 0; level < TacticalGrid.LevelCount; level++)
                    {
                        distances[x, z, level] = Unreachable;
                    }
                }
            }

            distances[origin.X, origin.Z, origin.Level] = stepsBefore;
            previous[origin.X, origin.Z, origin.Level] = origin;
            if (stepsBefore > 0)
            {
                reachableCells.Add(origin);
            }
        }

        internal bool IsVisited(GridPosition position) => distances[position.X, position.Z, position.Level] != Unreachable;

        internal void Visit(GridPosition position, GridPosition from, int distance)
        {
            distances[position.X, position.Z, position.Level] = distance;
            previous[position.X, position.Z, position.Level] = from;
            reachableCells.Add(position);
        }
    }
}
