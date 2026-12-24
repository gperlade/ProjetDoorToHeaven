namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Une case de la grille tactique, telle que le scan de la scène l'a trouvée.
    /// </summary>
    public sealed class GridCell
    {
        // Les 4 côtés de la case, dans l'ordre de GridPosition.CardinalDirections (nord, est, sud, ouest).
        private readonly CellEdge[] edges = { CellEdge.Open, CellEdge.Open, CellEdge.Open, CellEdge.Open };

        public GridPosition Position { get; }

        /// <summary>Étage de la case : 0 = sol, 1 = toit (étape 40b).</summary>
        public int Level => Position.Level;

        /// <summary>Vrai si le scan a trouvé du sol (terrain, bloc ou rampe) sous la case.</summary>
        public bool HasGround { get; }

        /// <summary>Hauteur de la surface, en mètres (0 au sol, 1 sur un plateau de niveau 1…).</summary>
        public float SurfaceHeight { get; }

        /// <summary>Vrai si un arbre, un rocher ou un autre obstacle occupe la case.</summary>
        public bool HasObstacle { get; }

        /// <summary>Couverture offerte par l'obstacle de la case (None s'il n'y a pas d'obstacle).</summary>
        public CoverLevel ObstacleCover { get; }

        /// <summary>
        /// Eau profonde ou lave (étape 40c) : la case a une surface (la vue la voit, les tirs la traversent) mais on ne peut ni s'y tenir
        /// ni la traverser. Ce n'est pas un obstacle : elle ne protège pas.
        /// </summary>
        public bool IsLiquid { get; }

        /// <summary>Le terrain permet-il de se tenir sur cette case ? (sans tenir compte des occupants)</summary>
        public bool IsWalkable => HasGround && !HasObstacle && !IsLiquid;

        /// <summary>Ce qui occupe la case (un soldat, par exemple), ou null si elle est libre.</summary>
        public IGridOccupant Occupant { get; internal set; }

        public bool IsOccupied => Occupant != null;

        /// <param name="obstacleCover">
        /// Couverture de l'obstacle. Si elle n'est pas précisée, un obstacle offre une couverture totale.
        /// </param>
        /// <param name="isLiquid">Eau profonde ou lave (étape 40c) : la case n'est pas praticable.</param>
        public GridCell(GridPosition position, bool hasGround, float surfaceHeight, bool hasObstacle, CoverLevel? obstacleCover = null,
            bool isLiquid = false)
        {
            Position = position;
            HasGround = hasGround;
            SurfaceHeight = surfaceHeight;
            HasObstacle = hasObstacle;
            ObstacleCover = hasObstacle ? obstacleCover ?? CoverLevel.Full : CoverLevel.None;
            IsLiquid = isLiquid;
        }

        /// <summary>Côté de la case dans une direction (numéro 0 à 3 de GridPosition.CardinalDirections).</summary>
        public CellEdge GetEdge(int directionIndex)
        {
            return directionIndex >= 0 && directionIndex < edges.Length ? edges[directionIndex] : CellEdge.Open;
        }

        /// <summary>Côté de la case dans une direction (North, East, South ou West).</summary>
        public CellEdge GetEdge(GridPosition direction)
        {
            return GetEdge(GridPosition.GetDirectionIndex(direction.X, direction.Z));
        }

        /// <summary>Vrai si au moins un côté porte un mur, un muret, une fenêtre ou une porte.</summary>
        public bool HasAnyEdge
        {
            get
            {
                for (int i = 0; i < edges.Length; i++)
                {
                    if (edges[i].Kind != EdgeKind.None)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        /// <summary>Enregistre un côté. Réservé au scan (GridManager) et aux tests.</summary>
        internal void SetEdge(int directionIndex, CellEdge edge)
        {
            if (directionIndex >= 0 && directionIndex < edges.Length)
            {
                edges[directionIndex] = edge;
            }
        }
    }
}
