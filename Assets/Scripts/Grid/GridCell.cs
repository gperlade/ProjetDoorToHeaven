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

        /// <summary>Un personnage peut-il se tenir sur cette case ?</summary>
        public bool IsWalkable => HasGround && !HasObstacle;

        public GridCell(GridPosition position, bool hasGround, float surfaceHeight, bool hasObstacle)
        {
            Position = position;
            HasGround = hasGround;
            SurfaceHeight = surfaceHeight;
            HasObstacle = hasObstacle;
        }
    }
}
