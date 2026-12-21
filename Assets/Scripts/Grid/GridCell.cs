namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Une case de la grille tactique, telle que le scan de la scène l'a trouvée.
    /// </summary>
    public sealed class GridCell
    {
        public GridPosition Position { get; }

        /// <summary>Vrai si le scan a trouvé du sol (terrain, bloc ou rampe) sous la case.</summary>
        public bool HasGround { get; }

        /// <summary>Hauteur de la surface, en mètres (0 au sol, 1 sur un plateau de niveau 1…).</summary>
        public float SurfaceHeight { get; }

        /// <summary>Vrai si un arbre, un rocher ou un autre obstacle occupe la case.</summary>
        public bool HasObstacle { get; }

        /// <summary>Le terrain permet-il de se tenir sur cette case ? (sans tenir compte des occupants)</summary>
        public bool IsWalkable => HasGround && !HasObstacle;

        /// <summary>Ce qui occupe la case (un soldat, par exemple), ou null si elle est libre.</summary>
        public IGridOccupant Occupant { get; internal set; }

        public bool IsOccupied => Occupant != null;

        public GridCell(GridPosition position, bool hasGround, float surfaceHeight, bool hasObstacle)
        {
            Position = position;
            HasGround = hasGround;
            SurfaceHeight = surfaceHeight;
            HasObstacle = hasObstacle;
        }
    }
}
