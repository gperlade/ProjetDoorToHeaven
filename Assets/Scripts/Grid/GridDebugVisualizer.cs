using UnityEngine;

namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Affiche la grille dans la vue Scene, pour vérifier le scan :
    /// - carré vert : case praticable ;
    /// - carré rouge : case bloquée par un obstacle ;
    /// - bande orange : passage bloqué entre deux cases (falaise).
    ///
    /// Les dessins (Gizmos) n'existent que dans l'éditeur : rien n'apparaît dans le jeu final.
    /// La grille est visible en mode Play, ou après "Scanner maintenant" sur le GridManager.
    /// </summary>
    [RequireComponent(typeof(GridManager))]
    public sealed class GridDebugVisualizer : MonoBehaviour
    {
        [SerializeField] private bool showCells = true;
        [SerializeField] private bool showBlockedPassages = true;

        [Tooltip("Décalage vertical des dessins, pour qu'ils ne soient pas cachés par le sol.")]
        [SerializeField, Min(0f)] private float heightOffset = 0.05f;
        [Tooltip("Taille des carrés, en proportion de la case (laisse un espace entre les cases).")]
        [SerializeField, Range(0.1f, 1f)] private float cellDrawRatio = 0.9f;

        [SerializeField] private Color walkableColor = new Color(0f, 1f, 0f, 0.35f);
        [SerializeField] private Color obstacleColor = new Color(1f, 0f, 0f, 0.5f);
        [SerializeField] private Color blockedPassageColor = new Color(1f, 0.5f, 0f, 1f);

        private const float CellDrawThickness = 0.02f;
        private const float PassageDrawThickness = 0.06f;
        private const float PassageDrawHeight = 0.15f;

        private GridManager gridManager;

        private void OnDrawGizmos()
        {
            if (gridManager == null)
            {
                gridManager = GetComponent<GridManager>();
            }

            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid == null)
            {
                return;
            }

            for (int z = 0; z < grid.Depth; z++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    // Le sol, et le toit au-dessus s'il y en a un (étape 40b).
                    for (int level = 0; level < TacticalGrid.LevelCount; level++)
                    {
                        if (!grid.TryGetCell(new GridPosition(x, z, level), out GridCell cell) || !cell.HasGround)
                        {
                            continue;
                        }

                        if (showCells)
                        {
                            DrawCell(grid, cell);
                        }

                        if (showBlockedPassages && cell.IsWalkable)
                        {
                            // Seulement vers l'est et le nord, pour ne dessiner chaque bord qu'une fois.
                            DrawPassageIfBlocked(grid, cell, GridPosition.East);
                            DrawPassageIfBlocked(grid, cell, GridPosition.North);
                        }
                    }
                }
            }
        }

        private void DrawCell(TacticalGrid grid, GridCell cell)
        {
            float size = grid.CellSize * cellDrawRatio;
            Gizmos.color = cell.IsWalkable ? walkableColor : obstacleColor;
            Gizmos.DrawCube(
                grid.GridToWorld(cell.Position) + Vector3.up * heightOffset,
                new Vector3(size, CellDrawThickness, size));
        }

        private void DrawPassageIfBlocked(TacticalGrid grid, GridCell cell, GridPosition direction)
        {
            GridPosition neighborPosition = cell.Position + direction;
            if (!grid.TryGetCell(neighborPosition, out GridCell neighbor) || !neighbor.IsWalkable
                || grid.CanMoveBetween(cell.Position, neighborPosition))
            {
                return;
            }

            // La bande est posée sur le bord commun aux deux cases, à la hauteur de la plus haute.
            Vector3 edgeCenter = (grid.GetFlatCellCenter(cell.Position) + grid.GetFlatCellCenter(neighborPosition)) / 2f;
            edgeCenter.y = Mathf.Max(cell.SurfaceHeight, neighbor.SurfaceHeight) + heightOffset + PassageDrawHeight / 2f;

            bool alongZ = direction == GridPosition.East; // un bord est-ouest s'étend le long de l'axe z
            Vector3 size = alongZ
                ? new Vector3(PassageDrawThickness, PassageDrawHeight, grid.CellSize)
                : new Vector3(grid.CellSize, PassageDrawHeight, PassageDrawThickness);

            Gizmos.color = blockedPassageColor;
            Gizmos.DrawCube(edgeCenter, size);
        }
    }
}
