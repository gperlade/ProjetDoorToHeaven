using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoorToHeaven.Grid
{
    /// <summary>Une échelle de la grille (étape 40b) : passage direct entre deux cases, par exemple du sol au toit.</summary>
    public readonly struct GridLink
    {
        public GridPosition A { get; }
        public GridPosition B { get; }

        public GridLink(GridPosition a, GridPosition b)
        {
            A = a;
            B = b;
        }
    }

    /// <summary>
    /// La grille tactique : le tableau des cases et les règles de déplacement entre elles.
    ///
    /// Cette classe ne dépend pas de la scène : elle ne fait que des calculs sur ses données.
    /// Elle est remplie par GridManager, puis interrogée par les autres systèmes
    /// (caméra, recherche de chemin, couvertures, IA).
    ///
    /// Étape 40b : chaque colonne (X, Z) peut avoir deux étages (le sol, et un toit praticable au-dessus) ;
    /// chaque case connaît ses 4 côtés (murs, murets, fenêtres, portes) ; des échelles relient deux cases.
    /// </summary>
    public sealed class TacticalGrid
    {
        /// <summary>Nombre d'étages possibles dans une colonne : le sol (0) et un toit (1).</summary>
        public const int LevelCount = 2;

        // Petite marge pour les erreurs d'arrondi des nombres à virgule.
        private const float HeightTolerance = 0.001f;

        private readonly GridCell[,,] cells;
        private readonly List<GridLink> links = new List<GridLink>();
        private readonly HashSet<GridPosition> burningCells = new HashSet<GridPosition>();
        private readonly Dictionary<GridPosition, List<GridPosition>> linkedCells = new Dictionary<GridPosition, List<GridPosition>>();

        public int Width { get; }
        public int Depth { get; }
        public float CellSize { get; }

        /// <summary>Coin sud-ouest de la grille dans la scène.</summary>
        public Vector3 Origin { get; }

        /// <summary>Écart de hauteur maximal entre deux cases voisines pour pouvoir passer de l'une à l'autre.</summary>
        public float MaxStepHeight { get; }

        /// <summary>Échelles de la grille.</summary>
        public IReadOnlyList<GridLink> Links => links;

        /// <summary>Nombre de numéros de cases (tous étages compris) : taille des tableaux indexés par GetCellIndex.</summary>
        public int CellIndexCount => Width * Depth * LevelCount;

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
            cells = new GridCell[width, depth, LevelCount];
        }

        /// <summary>Vrai si la colonne (x, z) est dans la grille.</summary>
        public bool IsInsideColumn(int x, int z)
        {
            return x >= 0 && x < Width && z >= 0 && z < Depth;
        }

        /// <summary>
        /// Vrai si la case existe : colonne dans la grille et, pour un étage au-dessus du sol, un toit a bien été trouvé.
        /// </summary>
        public bool IsInside(GridPosition position)
        {
            if (!IsInsideColumn(position.X, position.Z) || position.Level < 0 || position.Level >= LevelCount)
            {
                return false;
            }
            return position.Level == 0 || cells[position.X, position.Z, position.Level] != null;
        }

        /// <summary>Numéro unique de la case (0 à CellIndexCount - 1), pour ranger des valeurs par case dans un tableau.</summary>
        public int GetCellIndex(GridPosition position)
        {
            return position.X + position.Z * Width + position.Level * Width * Depth;
        }

        /// <summary>Retourne la case, ou lève une exception si la position est hors de la grille.</summary>
        public GridCell GetCell(GridPosition position)
        {
            if (!IsInside(position))
            {
                throw new ArgumentOutOfRangeException(nameof(position), $"La case {position} est hors de la grille.");
            }
            return cells[position.X, position.Z, position.Level];
        }

        /// <summary>Version sans exception : retourne false si la position est hors de la grille ou pas encore remplie.</summary>
        public bool TryGetCell(GridPosition position, out GridCell cell)
        {
            cell = IsInside(position) ? cells[position.X, position.Z, position.Level] : null;
            return cell != null;
        }

        /// <summary>Vrai si la colonne a un toit praticable (une case à l'étage 1).</summary>
        public bool HasUpperLevel(int x, int z)
        {
            return IsInsideColumn(x, z) && cells[x, z, 1] != null;
        }

        /// <summary>Enregistre une case. Réservé à GridManager, qui remplit la grille pendant le scan.</summary>
        internal void SetCell(GridCell cell)
        {
            if (cell == null) throw new ArgumentNullException(nameof(cell));
            GridPosition position = cell.Position;
            if (!IsInsideColumn(position.X, position.Z) || position.Level < 0 || position.Level >= LevelCount)
            {
                throw new ArgumentOutOfRangeException(nameof(cell), $"La case {position} est hors de la grille.");
            }
            cells[position.X, position.Z, position.Level] = cell;
        }

        /// <summary>Retire une case d'étage (un toit qui n'existe plus). Le sol (étage 0) est toujours gardé.</summary>
        internal void RemoveUpperCell(GridPosition position)
        {
            if (position.Level > 0 && position.Level < LevelCount && IsInsideColumn(position.X, position.Z))
            {
                cells[position.X, position.Z, position.Level] = null;
            }
        }

        /// <summary>Ajoute une échelle entre deux cases (dans les deux sens). Réservé au scan et aux tests.</summary>
        internal void AddLink(GridPosition a, GridPosition b)
        {
            if (a == b || AreLinked(a, b))
            {
                return;
            }
            links.Add(new GridLink(a, b));
            AddLinkedCell(a, b);
            AddLinkedCell(b, a);
        }

        private void AddLinkedCell(GridPosition from, GridPosition to)
        {
            if (!linkedCells.TryGetValue(from, out List<GridPosition> targets))
            {
                targets = new List<GridPosition>(1);
                linkedCells.Add(from, targets);
            }
            targets.Add(to);
        }

        /// <summary>Vrai si une échelle relie directement les deux cases.</summary>
        public bool AreLinked(GridPosition a, GridPosition b)
        {
            return linkedCells.TryGetValue(a, out List<GridPosition> targets) && targets.Contains(b);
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
        /// - par une échelle qui les relie ;
        /// - ou si elles sont voisines (pas en diagonale), praticables toutes les deux, avec un écart de hauteur
        ///   d'au plus MaxStepHeight (sinon c'est une falaise, ou le toit au-dessus du sol), et sans mur, muret
        ///   ni fenêtre entre elles (une porte se franchit).
        /// </summary>
        public bool CanMoveBetween(GridPosition from, GridPosition to)
        {
            if (!TryGetCell(from, out GridCell fromCell) || !TryGetCell(to, out GridCell toCell))
            {
                return false;
            }
            if (!fromCell.IsWalkable || !toCell.IsWalkable)
            {
                return false;
            }
            if (AreLinked(from, to))
            {
                return true;
            }

            int directionIndex = GridPosition.GetDirectionIndex(to.X - from.X, to.Z - from.Z);
            if (directionIndex < 0)
            {
                return false;
            }
            if (Mathf.Abs(fromCell.SurfaceHeight - toCell.SurfaceHeight) > MaxStepHeight + HeightTolerance)
            {
                return false;
            }
            return !IsEdgeBlocking(fromCell, toCell, directionIndex);
        }

        /// <summary>
        /// Côté qui sépare deux cases voisines, vu depuis la case "from" (le plus fermé des deux côtés qui se touchent).
        /// Retourne false si les cases ne sont pas voisines ou n'existent pas.
        /// </summary>
        public bool TryGetEdgeBetween(GridPosition from, GridPosition to, out CellEdge edge)
        {
            edge = CellEdge.Open;
            int directionIndex = GridPosition.GetDirectionIndex(to.X - from.X, to.Z - from.Z);
            if (directionIndex < 0 || !TryGetCell(from, out GridCell fromCell))
            {
                return false;
            }

            edge = fromCell.GetEdge(directionIndex);
            if (TryGetCell(to, out GridCell toCell))
            {
                CellEdge facing = toCell.GetEdge(GridPosition.GetOppositeDirectionIndex(directionIndex));
                if (CellEdge.GetClosureRank(facing.Kind) > CellEdge.GetClosureRank(edge.Kind))
                {
                    edge = facing;
                }
            }
            return true;
        }

        /// <summary>Porte fermée entre deux cases voisines, s'il y en a une.</summary>
        public bool TryGetClosedDoorBetween(GridPosition from, GridPosition to, out IGridDoor door)
        {
            door = null;
            int directionIndex = GridPosition.GetDirectionIndex(to.X - from.X, to.Z - from.Z);
            if (directionIndex < 0)
            {
                return false;
            }
            if (TryGetCell(from, out GridCell fromCell))
            {
                door = fromCell.GetEdge(directionIndex).Door;
            }
            if ((door == null || door.IsOpen) && TryGetCell(to, out GridCell toCell))
            {
                door = toCell.GetEdge(GridPosition.GetOppositeDirectionIndex(directionIndex)).Door;
            }
            if (door != null && door.IsOpen)
            {
                door = null;
            }
            return door != null;
        }

        private static bool IsEdgeBlocking(GridCell fromCell, GridCell toCell, int directionIndex)
        {
            return fromCell.GetEdge(directionIndex).BlocksMovement
                || toCell.GetEdge(GridPosition.GetOppositeDirectionIndex(directionIndex)).BlocksMovement;
        }

        /// <summary>Vrai si la case est en feu (étape 124) : personne n'y entre à pied, mais on peut en sortir.</summary>
        public bool IsBurning(GridPosition position) => burningCells.Count > 0 && burningCells.Contains(position);

        /// <summary>Remplace les cases en feu. Réservé à GridManager, à la demande de FieldDevices.</summary>
        internal void SetBurningCells(IReadOnlyList<GridPosition> cells)
        {
            burningCells.Clear();
            for (int i = 0; i < cells.Count; i++)
            {
                burningCells.Add(cells[i]);
            }
        }

        /// <summary>Un pas vers une case en feu n'est permis qu'à celui qui est déjà dans les flammes.</summary>
        private bool IsStoppedByFire(GridPosition from, GridPosition to) => burningCells.Count > 0 && burningCells.Contains(to) && !burningCells.Contains(from);

        /// <summary>
        /// Remplit la liste avec les cases atteignables en un pas depuis cette case : les voisines (à tous les étages,
        /// si la hauteur le permet) et le bout des échelles.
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
                int x = position.X + directions[i].X;
                int z = position.Z + directions[i].Z;
                for (int level = 0; level < LevelCount; level++)
                {
                    var neighbor = new GridPosition(x, z, level);
                    if (CanMoveBetween(position, neighbor) && !IsStoppedByFire(position, neighbor))
                    {
                        results.Add(neighbor);
                    }
                }
            }

            if (linkedCells.TryGetValue(position, out List<GridPosition> targets))
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    if (CanMoveBetween(position, targets[i]) && !IsStoppedByFire(position, targets[i]) && !results.Contains(targets[i]))
                    {
                        results.Add(targets[i]);
                    }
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

        /// <summary>Centre de la case dans la scène, posé sur sa surface (sol, plateau, rampe ou toit).</summary>
        public Vector3 GridToWorld(GridPosition position)
        {
            Vector3 center = GetFlatCellCenter(position);
            if (TryGetCell(position, out GridCell cell) && cell.HasGround)
            {
                center.y = cell.SurfaceHeight;
            }
            return center;
        }

        /// <summary>
        /// Case située sous un point de la scène. Si la colonne a un toit, l'étage est choisi d'après la hauteur du point
        /// (au-dessus de la mi-hauteur entre le sol et le toit : le toit). Le résultat peut être hors de la grille :
        /// vérifier avec IsInside.
        /// </summary>
        public GridPosition WorldToGrid(Vector3 worldPoint)
        {
            int x = Mathf.FloorToInt((worldPoint.x - Origin.x) / CellSize);
            int z = Mathf.FloorToInt((worldPoint.z - Origin.z) / CellSize);
            if (!IsInsideColumn(x, z))
            {
                return new GridPosition(x, z);
            }

            int level = 0;
            for (int upper = 1; upper < LevelCount; upper++)
            {
                GridCell upperCell = cells[x, z, upper];
                if (upperCell == null)
                {
                    break;
                }
                GridCell lowerCell = cells[x, z, upper - 1];
                float lowerHeight = lowerCell != null && lowerCell.HasGround ? lowerCell.SurfaceHeight : Origin.y;
                if (worldPoint.y < (lowerHeight + upperCell.SurfaceHeight) / 2f)
                {
                    break;
                }
                level = upper;
            }
            return new GridPosition(x, z, level);
        }
    }
}
