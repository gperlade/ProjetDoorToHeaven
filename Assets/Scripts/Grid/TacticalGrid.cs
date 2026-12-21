using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoorToHeaven.Grid
{
    /// <summary>
    /// La grille tactique : le tableau des cases et les règles de déplacement entre elles.
    ///
    /// Cette classe ne dépend pas de la scène : elle ne fait que des calculs sur ses données.
    /// Elle est remplie par GridManager, puis interrogée par les autres systèmes
    /// (caméra, recherche de chemin, plus tard les couvertures).
    /// </summary>
    public sealed class TacticalGrid
    {
        // Petite marge pour les erreurs d'arrondi des nombres à virgule.
        private const float HeightTolerance = 0.001f;

        private readonly GridCell[,] cells;

        public int Width { get; }
        public int Depth { get; }
        public float CellSize { get; }

        /// <summary>Coin sud-ouest de la grille dans la scène.</summary>
        public Vector3 Origin { get; }

        /// <summary>Écart de hauteur maximal entre deux cases voisines pour pouvoir passer de l'une à l'autre.</summary>
        public float MaxStepHeight { get; }

        public TacticalGrid(int width, int depth, float cellSize, Vector3 origin, float maxStepHeight)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width), "La largeur doit être positive.");
            if (depth <= 0) throw new ArgumentOutOfRangeException(nameof(depth), "La profondeur doit être positive.");
            if (cellSize <= 0f) throw new ArgumentOutOfRangeException(nameof(cellSize), "La taille de case doit être positive.");
            if (maxStepHeight < 0f) throw new ArgumentOutOfRangeException(nameof(maxStepHeight), "La hauteur de marche ne peut pas être négative.");

            Width = width;
            Depth = depth;
            CellSize = cellSize;
            Origin = origin;
            MaxStepHeight = maxStepHeight;
            cells = new GridCell[width, depth];
        }

        public bool IsInside(GridPosition position)
        {
            return position.X >= 0 && position.X < Width && position.Z >= 0 && position.Z < Depth;
        }

        /// <summary>Retourne la case, ou lève une exception si la position est hors de la grille.</summary>
        public GridCell GetCell(GridPosition position)
        {
            if (!IsInside(position))
            {
                throw new ArgumentOutOfRangeException(nameof(position), $"La case {position} est hors de la grille.");
            }
            return cells[position.X, position.Z];
        }

        /// <summary>Version sans exception : retourne false si la position est hors de la grille ou pas encore remplie.</summary>
        public bool TryGetCell(GridPosition position, out GridCell cell)
        {
            cell = IsInside(position) ? cells[position.X, position.Z] : null;
            return cell != null;
        }

        /// <summary>Enregistre une case. Réservé à GridManager, qui remplit la grille pendant le scan.</summary>
        internal void SetCell(GridCell cell)
        {
            if (cell == null) throw new ArgumentNullException(nameof(cell));
            if (!IsInside(cell.Position)) throw new ArgumentOutOfRangeException(nameof(cell), $"La case {cell.Position} est hors de la grille.");
            cells[cell.Position.X, cell.Position.Z] = cell;
        }

        public bool IsOccupied(GridPosition position)
        {
            return TryGetCell(position, out GridCell cell) && cell.IsOccupied;
        }

        /// <summary>
        /// Place un occupant sur une case. Retourne false (sans rien changer) si la case est hors de la grille,
        /// non praticable, ou déjà occupée par quelqu'un d'autre.
        /// </summary>
        public bool SetOccupant(GridPosition position, IGridOccupant occupant)
        {
            if (occupant == null) throw new ArgumentNullException(nameof(occupant));

            if (!TryGetCell(position, out GridCell cell) || !cell.IsWalkable)
            {
                return false;
            }
            if (cell.IsOccupied && cell.Occupant != occupant)
            {
                return false;
            }

            cell.Occupant = occupant;
            return true;
        }

        /// <summary>
        /// Libère une case, seulement si elle est bien occupée par cet occupant
        /// (évite de libérer par erreur la case de quelqu'un d'autre).
        /// </summary>
        public void ClearOccupant(GridPosition position, IGridOccupant occupant)
        {
            if (TryGetCell(position, out GridCell cell) && cell.Occupant == occupant)
            {
                cell.Occupant = null;
            }
        }

        /// <summary>
        /// Règle de marche : peut-on passer directement de la case A à la case B ?
        /// Il faut que A et B soient voisines (pas en diagonale), praticables toutes les deux,
        /// et que leur écart de hauteur ne dépasse pas MaxStepHeight (sinon c'est une falaise).
        /// </summary>
        public bool CanMoveBetween(GridPosition from, GridPosition to)
        {
            if (!TryGetCell(from, out GridCell fromCell) || !TryGetCell(to, out GridCell toCell))
            {
                return false;
            }

            int distance = Math.Abs(from.X - to.X) + Math.Abs(from.Z - to.Z);
            if (distance != 1)
            {
                return false;
            }

            if (!fromCell.IsWalkable || !toCell.IsWalkable)
            {
                return false;
            }

            return Mathf.Abs(fromCell.SurfaceHeight - toCell.SurfaceHeight) <= MaxStepHeight + HeightTolerance;
        }

        /// <summary>
        /// Remplit la liste avec les voisines atteignables en un pas depuis cette case.
        /// La liste est fournie par l'appelant et réutilisée, pour éviter de créer
        /// une nouvelle liste à chaque appel (la recherche de chemin appellera cette méthode très souvent).
        /// </summary>
        public void GetReachableNeighbors(GridPosition position, List<GridPosition> results)
        {
            if (results == null) throw new ArgumentNullException(nameof(results));

            results.Clear();
            IReadOnlyList<GridPosition> directions = GridPosition.CardinalDirections;
            for (int i = 0; i < directions.Count; i++)
            {
                GridPosition neighbor = position + directions[i];
                if (CanMoveBetween(position, neighbor))
                {
                    results.Add(neighbor);
                }
            }
        }

        /// <summary>Centre de la case dans la scène, à la hauteur de l'origine (sans tenir compte du relief).</summary>
        public Vector3 GetFlatCellCenter(GridPosition position)
        {
            return new Vector3(
                Origin.x + (position.X + 0.5f) * CellSize,
                Origin.y,
                Origin.z + (position.Z + 0.5f) * CellSize);
        }

        /// <summary>Centre de la case dans la scène, posé sur sa surface (sol, plateau ou rampe).</summary>
        public Vector3 GridToWorld(GridPosition position)
        {
            Vector3 center = GetFlatCellCenter(position);
            if (TryGetCell(position, out GridCell cell) && cell.HasGround)
            {
                center.y = cell.SurfaceHeight;
            }
            return center;
        }

        /// <summary>Case située sous un point de la scène. Le résultat peut être hors de la grille : vérifier avec IsInside.</summary>
        public GridPosition WorldToGrid(Vector3 worldPoint)
        {
            return new GridPosition(
                Mathf.FloorToInt((worldPoint.x - Origin.x) / CellSize),
                Mathf.FloorToInt((worldPoint.z - Origin.z) / CellSize));
        }
    }
}
