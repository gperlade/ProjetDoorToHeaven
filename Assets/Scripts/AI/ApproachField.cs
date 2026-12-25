using System.Collections.Generic;
using DoorToHeaven.Grid;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Distance de marche entre chaque case de la carte et le soldat connu le plus proche (étape 56), en cases. Un ennemi qui avance
    /// s'en sert à la place de la distance à vol d'oiseau : il contourne un mur ou une falaise au lieu de rester collé derrière.
    /// Les personnages sont ignorés (ils bougent) ; les portes comptent comme ouvertes. L'objet est réutilisé d'un calcul à l'autre.
    /// </summary>
    public sealed class ApproachField
    {
        public const int Unreachable = -1;

        private readonly Queue<GridPosition> frontier = new Queue<GridPosition>();
        private readonly List<GridPosition> neighbors = new List<GridPosition>(4);
        private TacticalGrid grid;
        private int[,,] distances;

        /// <summary>Calcule les distances depuis les cases des soldats connus. Retourne false s'il n'y en a aucune.</summary>
        public bool Compute(TacticalGrid tacticalGrid, IReadOnlyList<GridPosition> soldiers)
        {
            grid = tacticalGrid;
            if (distances == null || distances.GetLength(0) != grid.Width || distances.GetLength(1) != grid.Depth)
            {
                distances = new int[grid.Width, grid.Depth, TacticalGrid.LevelCount];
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

            frontier.Clear();
            for (int i = 0; i < soldiers.Count; i++)
            {
                if (grid.IsInside(soldiers[i]) && GetDistance(soldiers[i]) == Unreachable)
                {
                    SetDistance(soldiers[i], 0);
                    frontier.Enqueue(soldiers[i]);
                }
            }
            bool hasSoldiers = frontier.Count > 0;
            while (frontier.Count > 0)
            {
                GridPosition current = frontier.Dequeue();
                int next = GetDistance(current) + 1;
                grid.GetReachableNeighbors(current, neighbors);
                for (int i = 0; i < neighbors.Count; i++)
                {
                    if (GetDistance(neighbors[i]) == Unreachable)
                    {
                        SetDistance(neighbors[i], next);
                        frontier.Enqueue(neighbors[i]);
                    }
                }
            }
            return hasSoldiers;
        }

        /// <summary>Distance de marche jusqu'au soldat connu le plus proche, ou Unreachable.</summary>
        public int GetDistance(GridPosition cell)
        {
            return grid != null && grid.IsInside(cell) ? distances[cell.X, cell.Z, cell.Level] : Unreachable;
        }

        private void SetDistance(GridPosition cell, int distance)
        {
            distances[cell.X, cell.Z, cell.Level] = distance;
        }
    }
}
