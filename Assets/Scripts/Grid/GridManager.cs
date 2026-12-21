using UnityEngine;

namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Composant placé dans la scène. Au démarrage, il scanne la scène pour construire la grille tactique :
    /// - un rayon descend au centre de chaque case pour trouver la hauteur du sol (calques "sol") ;
    /// - une boîte invisible vérifie si un obstacle occupe la case (calques "obstacles").
    /// Les autres systèmes lisent ensuite la grille via la propriété Grid.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GridManager : MonoBehaviour
    {
        private const string LogPrefix = "[GridManager] ";

        // Hauteur, au-dessus de la surface, du bas de la boîte de détection des obstacles.
        private const float ObstacleCheckLift = 0.05f;

        [Header("Dimensions")]
        [SerializeField, Min(1)] private int width = 30;
        [SerializeField, Min(1)] private int depth = 30;
        [SerializeField, Min(0.1f)] private float cellSize = 1f;
        [Tooltip("Coin sud-ouest de la grille dans la scène.")]
        [SerializeField] private Vector3 origin = Vector3.zero;

        [Header("Règle de marche")]
        [Tooltip("Écart de hauteur maximal (en mètres) entre deux cases voisines pour passer de l'une à l'autre.")]
        [SerializeField, Min(0f)] private float maxStepHeight = 0.6f;

        [Header("Scan de la scène")]
        [Tooltip("Calques considérés comme du sol : terrain, blocs, rampes.")]
        [SerializeField] private LayerMask groundLayers;
        [Tooltip("Calques considérés comme des obstacles : arbres, rochers.")]
        [SerializeField] private LayerMask obstacleLayers;
        [Tooltip("Hauteur (au-dessus de l'origine) d'où partent les rayons. Doit dépasser le plus haut plateau.")]
        [SerializeField, Min(1f)] private float scanStartHeight = 20f;
        [Tooltip("Largeur de la boîte de détection des obstacles, en proportion de la case.")]
        [SerializeField, Range(0.1f, 1f)] private float obstacleCheckWidthRatio = 0.8f;
        [Tooltip("Hauteur de la boîte de détection des obstacles, en mètres.")]
        [SerializeField, Min(0.1f)] private float obstacleCheckHeight = 1.8f;

        /// <summary>La grille construite par le dernier scan. Null tant qu'aucun scan n'a eu lieu.</summary>
        public TacticalGrid Grid { get; private set; }

        private void Awake()
        {
            Scan();
        }

        /// <summary>
        /// Réglages appliqués par les outils d'éditeur (construction automatique des scènes).
        /// </summary>
        public void Configure(int gridWidth, int gridDepth, float gridCellSize, Vector3 gridOrigin, LayerMask ground, LayerMask obstacles)
        {
            width = gridWidth;
            depth = gridDepth;
            cellSize = gridCellSize;
            origin = gridOrigin;
            groundLayers = ground;
            obstacleLayers = obstacles;
        }

        /// <summary>
        /// Construit la grille en scannant la scène.
        /// Aussi disponible hors du mode Play : clic droit sur le composant > "Scanner maintenant".
        /// </summary>
        [ContextMenu("Scanner maintenant")]
        public void Scan()
        {
            if (groundLayers.value == 0)
            {
                Debug.LogWarning(LogPrefix + "Aucun calque de sol n'est sélectionné : aucune case n'aura de sol.", this);
            }

            // Met à jour les positions des colliders avant les tests physiques (utile hors du mode Play).
            Physics.SyncTransforms();

            var grid = new TacticalGrid(width, depth, cellSize, origin, maxStepHeight);
            float checkHalfWidth = cellSize * obstacleCheckWidthRatio / 2f;
            var obstacleHalfExtents = new Vector3(checkHalfWidth, obstacleCheckHeight / 2f, checkHalfWidth);
            float rayLength = scanStartHeight + 1f;

            int walkableCount = 0;
            int obstacleCount = 0;
            int noGroundCount = 0;

            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    var position = new GridPosition(x, z);
                    Vector3 flatCenter = grid.GetFlatCellCenter(position);
                    Vector3 rayStart = flatCenter + Vector3.up * scanStartHeight;

                    bool hasGround = Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, rayLength, groundLayers, QueryTriggerInteraction.Ignore);
                    float surfaceHeight = hasGround ? hit.point.y : origin.y;

                    bool hasObstacle = false;
                    if (hasGround)
                    {
                        Vector3 boxCenter = new Vector3(flatCenter.x, surfaceHeight + ObstacleCheckLift + obstacleCheckHeight / 2f, flatCenter.z);
                        hasObstacle = Physics.CheckBox(boxCenter, obstacleHalfExtents, Quaternion.identity, obstacleLayers, QueryTriggerInteraction.Ignore);
                    }

                    var cell = new GridCell(position, hasGround, surfaceHeight, hasObstacle);
                    grid.SetCell(cell);

                    if (!hasGround) noGroundCount++;
                    else if (hasObstacle) obstacleCount++;
                    else walkableCount++;
                }
            }

            Grid = grid;

            Debug.Log(LogPrefix + $"Grille {width} × {depth} : {walkableCount} cases praticables, "
                + $"{obstacleCount} bloquées par un obstacle, {noGroundCount} sans sol, "
                + $"{CountBlockedPassages(grid)} passages bloqués par une falaise.", this);
        }

        /// <summary>
        /// Compte les passages bloqués entre deux cases praticables voisines (falaises).
        /// Chaque paire n'est comptée qu'une fois : on ne regarde que vers l'est et vers le nord.
        /// </summary>
        private static int CountBlockedPassages(TacticalGrid grid)
        {
            int count = 0;
            for (int z = 0; z < grid.Depth; z++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var position = new GridPosition(x, z);
                    if (!grid.GetCell(position).IsWalkable)
                    {
                        continue;
                    }

                    count += IsBlockedPassage(grid, position, position + GridPosition.East) ? 1 : 0;
                    count += IsBlockedPassage(grid, position, position + GridPosition.North) ? 1 : 0;
                }
            }
            return count;
        }

        private static bool IsBlockedPassage(TacticalGrid grid, GridPosition from, GridPosition to)
        {
            return grid.TryGetCell(to, out GridCell neighbor) && neighbor.IsWalkable && !grid.CanMoveBetween(from, to);
        }

        // Appelé par Unity quand on ajoute le composant à la main : présélectionne les calques du projet.
        private void Reset()
        {
            groundLayers = LayerMask.GetMask("Ground");
            obstacleLayers = LayerMask.GetMask("Obstacle");
        }
    }
}
