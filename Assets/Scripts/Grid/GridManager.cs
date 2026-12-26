using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Composant placé dans la scène. Au démarrage, il scanne la scène pour construire la grille tactique :
    /// - un rayon descend au centre de chaque case et relève toutes les surfaces de sol (calques « sol ») :
    ///   le sol, et un toit praticable s'il y a assez de place pour se tenir dessous (étape 40b : deux étages) ;
    /// - une boîte invisible vérifie si un obstacle occupe chaque case (calques « obstacles ») ;
    /// - un rayon court, au niveau des genoux, traverse chaque bord de case pour trouver les murs, murets,
    ///   fenêtres et portes (EdgeBarrier) ;
    /// - une petite boîte cherche l'eau profonde et la lave (étape 40c, calques « liquides ») : la case n'est pas praticable,
    ///   mais elle ne protège pas et n'arrête pas la vue ;
    /// - les échelles (GridLadder) relient leurs deux cases.
    /// Les autres systèmes lisent ensuite la grille via la propriété Grid.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GridManager : MonoBehaviour
    {
        private const string LogPrefix = "[GridManager] ";

        // Hauteur, au-dessus de la surface, du bas de la boîte de détection des obstacles.
        private const float ObstacleCheckLift = 0.05f;

        /// <summary>Hauteur libre minimale (en mètres) au-dessus d'une surface pour qu'on puisse s'y tenir.</summary>
        public const float MinHeadroom = 2.2f;

        /// <summary>Hauteur, au-dessus de la surface, du rayon qui cherche les murs au bord des cases (les genoux).</summary>
        public const float EdgeCheckHeight = 0.35f;

        // Le rayon qui cherche les murs part à cette distance du bord, dans la case, et s'arrête autant après.
        private const float EdgeCheckReach = 0.25f;

        // Deux surfaces plus proches que cela sont la même (deux colliders posés l'un sur l'autre).
        private const float SameSurfaceTolerance = 0.05f;

        // Petite boîte posée juste au-dessus d'une surface basse : si elle est dans un collider du sol, la surface est enfouie
        // (le terrain sous un bloc de relief de 3 m, par exemple) et ne compte pas comme un étage.
        private const float BuriedCheckLift = 0.3f;
        private static readonly Vector3 BuriedCheckHalfExtents = new Vector3(0.15f, 0.15f, 0.15f);

        // Étape 40c : petite boîte posée au centre de la case, à hauteur de la surface de l'eau ou de la lave (quelques centimètres
        // au-dessus du sol). Assez petite pour ne jamais toucher la surface d'une case voisine (elle s'arrête à mi-chemin).
        private const float LiquidCheckLift = 0.03f;
        private const float LiquidCheckHalfWidthRatio = 0.2f;
        private const float LiquidCheckHalfHeight = 0.15f;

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
        [Tooltip("Calques considérés comme du sol : terrain, blocs, rampes, toits.")]
        [SerializeField] private LayerMask groundLayers;
        [Tooltip("Calques considérés comme des obstacles : arbres, rochers, murs.")]
        [SerializeField] private LayerMask obstacleLayers;
        [Tooltip("Calques de l'eau profonde et de la lave (étape 40c) : la case garde sa surface (la vue la voit) mais on ne peut ni "
            + "s'y tenir ni la traverser. Ne pas les mettre dans les calques qui arrêtent la vue.")]
        [SerializeField] private LayerMask liquidLayers;
        [Tooltip("Hauteur (au-dessus de l'origine) d'où partent les rayons. Doit dépasser le plus haut plateau.")]
        [SerializeField, Min(1f)] private float scanStartHeight = 20f;
        [Tooltip("Largeur de la boîte de détection des obstacles, en proportion de la case.")]
        [SerializeField, Range(0.1f, 1f)] private float obstacleCheckWidthRatio = 0.8f;
        [Tooltip("Hauteur de la boîte de détection des obstacles, en mètres.")]
        [SerializeField, Min(0.1f)] private float obstacleCheckHeight = 1.8f;

        // Tableaux réutilisés pendant le scan : pas d'allocation par case.
        private readonly Collider[] obstacleBuffer = new Collider[8];
        private readonly RaycastHit[] groundHits = new RaycastHit[16];
        private readonly RaycastHit[] edgeHits = new RaycastHit[8];
        private readonly float[] surfaceHeights = new float[16];
        private readonly float[] keptHeights = new float[16];
        private readonly float[] validSurfaces = new float[TacticalGrid.LevelCount];
        private readonly IGridOccupant[] columnOccupants = new IGridOccupant[TacticalGrid.LevelCount];

        /// <summary>La grille construite par le dernier scan. Null tant qu'aucun scan n'a eu lieu.</summary>
        public TacticalGrid Grid { get; private set; }

        /// <summary>Prévient qu'une case a été relue après un changement du décor (RescanCell, porte ouverte).</summary>
        public event Action<GridPosition> CellChanged;

        /// <summary>Prévient que les cases en feu ont changé (étape 124) : les zones de déplacement sont à recalculer.</summary>
        public event Action BurningChanged;

        /// <summary>Remplace les cases en feu (FieldDevices, étape 124).</summary>
        public void SetBurningCells(IReadOnlyList<GridPosition> cells)
        {
            if (Grid != null)
            {
                Grid.SetBurningCells(cells);
                BurningChanged?.Invoke();
            }
        }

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

        /// <summary>Réglages des outils d'éditeur, avec les calques de l'eau et de la lave (étape 40c).</summary>
        public void Configure(int gridWidth, int gridDepth, float gridCellSize, Vector3 gridOrigin, LayerMask ground, LayerMask obstacles,
            LayerMask liquids)
        {
            Configure(gridWidth, gridDepth, gridCellSize, gridOrigin, ground, obstacles);
            liquidLayers = liquids;
        }

        /// <summary>Taille de la carte construite au lancement de la mission (étape 40), réglée avant le scan.</summary>
        public void SetSize(int gridWidth, int gridDepth)
        {
            width = Mathf.Max(1, gridWidth);
            depth = Mathf.Max(1, gridDepth);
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
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    ScanColumn(grid, x, z, null);
                }
            }
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    ScanColumnEdges(grid, x, z);
                }
            }
            int ladderCount = ScanLadders(grid);

            Grid = grid;
            LogSummary(grid, ladderCount);
        }

        /// <summary>
        /// Met à jour une colonne de cases après un changement du décor (rocher, caisse ou muret détruit par une grenade) :
        /// sol, étages, obstacles, couvertures et murs sont relus dans la scène ; les murs des cases voisines aussi.
        /// Les occupants sont gardés. Couvertures, déplacements et IA lisent la grille : ils voient le changement aussitôt.
        /// </summary>
        public void RescanCell(GridPosition position)
        {
            if (Grid == null || !Grid.IsInsideColumn(position.X, position.Z))
            {
                return;
            }

            Physics.SyncTransforms();
            for (int level = 0; level < TacticalGrid.LevelCount; level++)
            {
                columnOccupants[level] = Grid.TryGetCell(new GridPosition(position.X, position.Z, level), out GridCell previous)
                    ? previous.Occupant
                    : null;
            }
            ScanColumn(Grid, position.X, position.Z, columnOccupants);
            RescanEdgesNear(position.X, position.Z);
            CellChanged?.Invoke(position);
        }

        /// <summary>
        /// Relit les murs autour d'un point du bord d'une case (une porte vient de s'ouvrir) : les deux cases de part
        /// et d'autre du bord, dans la direction donnée.
        /// </summary>
        public void RescanEdgesAround(Vector3 worldPoint, Vector3 acrossDirection)
        {
            if (Grid == null)
            {
                return;
            }

            Physics.SyncTransforms();
            acrossDirection.y = 0f;
            acrossDirection = acrossDirection.sqrMagnitude > 0.0001f ? acrossDirection.normalized : Vector3.forward;
            Vector3 lifted = worldPoint + Vector3.up * EdgeCheckHeight;
            GridPosition first = Grid.WorldToGrid(lifted + acrossDirection * (cellSize / 2f));
            GridPosition second = Grid.WorldToGrid(lifted - acrossDirection * (cellSize / 2f));
            RescanEdgesNear(first.X, first.Z);
            RescanEdgesNear(second.X, second.Z);
            if (Grid.IsInside(first))
            {
                CellChanged?.Invoke(first);
            }
            if (Grid.IsInside(second))
            {
                CellChanged?.Invoke(second);
            }
        }

        /// <summary>
        /// Remplit results (vidée d'abord) avec les colliders d'obstacles présents dans la case
        /// (même boîte de détection que le scan).
        /// </summary>
        public void CollectObstacles(GridPosition position, List<Collider> results)
        {
            results.Clear();
            if (Grid == null || !Grid.TryGetCell(position, out GridCell cell) || !cell.HasGround)
            {
                return;
            }

            int hitCount = OverlapObstacles(Grid, position, cell.SurfaceHeight);
            for (int i = 0; i < hitCount; i++)
            {
                results.Add(obstacleBuffer[i]);
            }
        }

        /// <summary>
        /// Ajoute à results (sans la vider) les colliders de murs, murets, fenêtres et portes trouvés sur les 4 bords
        /// de la case (mêmes rayons que le scan). Sert aux grenades, qui détruisent les murets.
        /// </summary>
        public void CollectEdgeBarriers(GridPosition position, List<Collider> results)
        {
            if (Grid == null || !Grid.TryGetCell(position, out GridCell cell) || !cell.HasGround)
            {
                return;
            }

            for (int direction = 0; direction < 4; direction++)
            {
                int hitCount = CastAcrossEdge(Grid, cell, direction);
                for (int i = 0; i < hitCount; i++)
                {
                    Collider hitCollider = edgeHits[i].collider;
                    if (hitCollider.GetComponentInParent<EdgeBarrier>() != null && !results.Contains(hitCollider))
                    {
                        results.Add(hitCollider);
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // Colonnes : sol, toit, obstacles
        // ------------------------------------------------------------------

        /// <summary>
        /// Lit une colonne dans la scène : ses surfaces (sol, et toit éventuel), puis l'obstacle et la couverture de
        /// chaque étage. Les côtés des nouvelles cases sont relus ensuite (ScanColumnEdges).
        /// </summary>
        private void ScanColumn(TacticalGrid grid, int x, int z, IGridOccupant[] occupantsToKeep)
        {
            int surfaceCount = FindSurfaces(grid, x, z);
            if (surfaceCount == 0)
            {
                grid.SetCell(new GridCell(new GridPosition(x, z), false, origin.y, false));
            }

            for (int level = 0; level < TacticalGrid.LevelCount; level++)
            {
                var position = new GridPosition(x, z, level);
                if (level >= surfaceCount)
                {
                    if (level > 0)
                    {
                        grid.RemoveUpperCell(position);
                    }
                    continue;
                }

                float surfaceHeight = validSurfaces[level];
                int hitCount = OverlapObstacles(grid, position, surfaceHeight);
                bool liquid = IsUnderLiquid(grid, position, surfaceHeight);
                var cell = new GridCell(position, true, surfaceHeight, hitCount > 0, GetBestCover(hitCount), liquid);
                IGridOccupant occupant = occupantsToKeep != null ? occupantsToKeep[level] : null;
                if (occupant != null && cell.IsWalkable)
                {
                    cell.Occupant = occupant;
                }
                grid.SetCell(cell);
            }
        }

        /// <summary>
        /// Surfaces où l'on peut se tenir dans la colonne, rangées de bas en haut dans validSurfaces (au plus LevelCount).
        /// Le rayon descendant relève toutes les faces supérieures des colliders de sol ; une surface n'est gardée que
        /// s'il reste au moins MinHeadroom de hauteur libre jusqu'à la surface du dessus (sinon c'est le terrain caché
        /// sous un bloc de relief, par exemple). La plus haute est toujours gardée.
        /// </summary>
        private int FindSurfaces(TacticalGrid grid, int x, int z)
        {
            Vector3 flatCenter = grid.GetFlatCellCenter(new GridPosition(x, z));
            Vector3 rayStart = flatCenter + Vector3.up * scanStartHeight;
            float rayLength = scanStartHeight + 1f;
            int hitCount = Physics.RaycastNonAlloc(rayStart, Vector3.down, groundHits, rayLength, groundLayers, QueryTriggerInteraction.Ignore);

            int heightCount = 0;
            for (int i = 0; i < hitCount && heightCount < surfaceHeights.Length; i++)
            {
                if (groundHits[i].normal.y > 0.3f)
                {
                    surfaceHeights[heightCount++] = groundHits[i].point.y;
                }
            }
            if (heightCount == 0)
            {
                return 0;
            }
            Array.Sort(surfaceHeights, 0, heightCount);

            // De haut en bas : la plus haute est gardée, les autres seulement s'il reste assez de place au-dessus.
            int keptCount = 0;
            float above = float.PositiveInfinity;
            for (int i = heightCount - 1; i >= 0; i--)
            {
                float height = surfaceHeights[i];
                if (above - height < SameSurfaceTolerance)
                {
                    continue; // même surface que la précédente
                }
                if (i < heightCount - 1 && IsBuried(flatCenter, height))
                {
                    continue; // dans un bloc plein : ce n'est pas un sol sous un toit
                }
                if (above - height >= MinHeadroom)
                {
                    keptHeights[keptCount++] = height;
                }
                above = height;
            }

            // Les plus basses d'abord : l'étage 0 est le sol, l'étage 1 le toit au-dessus.
            int validCount = Mathf.Min(keptCount, validSurfaces.Length);
            for (int level = 0; level < validCount; level++)
            {
                validSurfaces[level] = keptHeights[keptCount - 1 - level];
            }
            return validCount;
        }

        /// <summary>Vrai si l'espace juste au-dessus de cette surface est plein (dans un collider du sol).</summary>
        private bool IsBuried(Vector3 flatCenter, float surfaceHeight)
        {
            var center = new Vector3(flatCenter.x, surfaceHeight + BuriedCheckLift, flatCenter.z);
            return Physics.CheckBox(center, BuriedCheckHalfExtents, Quaternion.identity, groundLayers, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Vrai si la surface de la case est recouverte d'eau profonde ou de lave (étape 40c).</summary>
        private bool IsUnderLiquid(TacticalGrid grid, GridPosition position, float surfaceHeight)
        {
            if (liquidLayers.value == 0)
            {
                return false;
            }
            Vector3 flatCenter = grid.GetFlatCellCenter(position);
            float halfWidth = cellSize * LiquidCheckHalfWidthRatio;
            var center = new Vector3(flatCenter.x, surfaceHeight + LiquidCheckLift, flatCenter.z);
            return Physics.CheckBox(center, new Vector3(halfWidth, LiquidCheckHalfHeight, halfWidth), Quaternion.identity, liquidLayers,
                QueryTriggerInteraction.Ignore);
        }

        /// <summary>Colliders d'obstacles dans la boîte de détection de la case, rangés dans obstacleBuffer.</summary>
        private int OverlapObstacles(TacticalGrid grid, GridPosition position, float surfaceHeight)
        {
            Vector3 flatCenter = grid.GetFlatCellCenter(position);
            float checkHalfWidth = cellSize * obstacleCheckWidthRatio / 2f;
            var halfExtents = new Vector3(checkHalfWidth, obstacleCheckHeight / 2f, checkHalfWidth);
            var boxCenter = new Vector3(flatCenter.x, surfaceHeight + ObstacleCheckLift + obstacleCheckHeight / 2f, flatCenter.z);
            return Physics.OverlapBoxNonAlloc(boxCenter, halfExtents, obstacleBuffer, Quaternion.identity, obstacleLayers, QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// Meilleure couverture parmi les obstacles trouvés dans la case (lue dans leur CoverProvider).
        /// Un obstacle sans CoverProvider compte comme une couverture totale.
        /// </summary>
        private CoverLevel GetBestCover(int hitCount)
        {
            CoverLevel best = CoverLevel.None;
            for (int i = 0; i < hitCount && best != CoverLevel.Full; i++)
            {
                CoverProvider provider = obstacleBuffer[i].GetComponentInParent<CoverProvider>();
                CoverLevel cover = provider != null ? provider.Cover : CoverLevel.Full;
                if (cover > best)
                {
                    best = cover;
                }
            }
            return best;
        }

        // ------------------------------------------------------------------
        // Bords des cases : murs, murets, fenêtres, portes
        // ------------------------------------------------------------------

        private void ScanColumnEdges(TacticalGrid grid, int x, int z)
        {
            for (int level = 0; level < TacticalGrid.LevelCount; level++)
            {
                if (grid.TryGetCell(new GridPosition(x, z, level), out GridCell cell) && cell.HasGround)
                {
                    for (int direction = 0; direction < 4; direction++)
                    {
                        cell.SetEdge(direction, ScanEdge(grid, cell, direction));
                    }
                }
            }
        }

        /// <summary>Relit les côtés de la colonne et de ses 4 voisines (les côtés qui se font face changent ensemble).</summary>
        private void RescanEdgesNear(int x, int z)
        {
            ScanColumnEdgesIfInside(x, z);
            IReadOnlyList<GridPosition> directions = GridPosition.CardinalDirections;
            for (int i = 0; i < directions.Count; i++)
            {
                ScanColumnEdgesIfInside(x + directions[i].X, z + directions[i].Z);
            }
        }

        private void ScanColumnEdgesIfInside(int x, int z)
        {
            if (Grid != null && Grid.IsInsideColumn(x, z))
            {
                ScanColumnEdges(Grid, x, z);
            }
        }

        /// <summary>Le côté le plus fermé trouvé en traversant le bord de la case dans cette direction.</summary>
        private CellEdge ScanEdge(TacticalGrid grid, GridCell cell, int direction)
        {
            int hitCount = CastAcrossEdge(grid, cell, direction);
            CellEdge best = CellEdge.Open;
            for (int i = 0; i < hitCount; i++)
            {
                EdgeBarrier barrier = edgeHits[i].collider.GetComponentInParent<EdgeBarrier>();
                if (barrier == null || CellEdge.GetClosureRank(barrier.Kind) <= CellEdge.GetClosureRank(best.Kind))
                {
                    continue; // un obstacle de case (rocher) qui déborde, ou moins fermé que ce qui a déjà été trouvé
                }
                best = new CellEdge(barrier.Kind, barrier.Cover, barrier.Kind == EdgeKind.Door ? barrier.GetComponent<GridDoor>() : null);
            }
            return best;
        }

        /// <summary>Rayon court, au niveau des genoux, qui traverse le bord de la case ; les touches sont rangées dans edgeHits.</summary>
        private int CastAcrossEdge(TacticalGrid grid, GridCell cell, int direction)
        {
            GridPosition step = GridPosition.CardinalDirections[direction];
            var across = new Vector3(step.X, 0f, step.Z);
            Vector3 start = grid.GridToWorld(cell.Position) + across * (cellSize / 2f - EdgeCheckReach) + Vector3.up * EdgeCheckHeight;
            return Physics.RaycastNonAlloc(start, across, edgeHits, EdgeCheckReach * 2f, obstacleLayers, QueryTriggerInteraction.Ignore);
        }

        // ------------------------------------------------------------------
        // Échelles
        // ------------------------------------------------------------------

        /// <summary>Relie les deux cases de chaque échelle de la scène. Retourne le nombre d'échelles reliées.</summary>
        private static int ScanLadders(TacticalGrid grid)
        {
            int count = 0;
            foreach (GridLadder ladder in FindObjectsByType<GridLadder>())
            {
                if (!ladder.isActiveAndEnabled)
                {
                    continue;
                }
                GridPosition bottom = grid.WorldToGrid(ladder.BottomPoint + Vector3.up * 0.1f);
                GridPosition top = grid.WorldToGrid(ladder.TopPoint + Vector3.up * 0.1f);
                if (grid.IsInside(bottom) && grid.IsInside(top) && bottom != top)
                {
                    grid.AddLink(bottom, top);
                    count++;
                }
                else
                {
                    Debug.LogWarning(LogPrefix + $"Échelle « {ladder.name} » : ses deux bouts ({bottom} et {top}) ne sont pas deux cases de la grille.", ladder);
                }
            }
            return count;
        }

        // ------------------------------------------------------------------
        // Bilan
        // ------------------------------------------------------------------

        private void LogSummary(TacticalGrid grid, int ladderCount)
        {
            int walkableCount = 0, obstacleCount = 0, noGroundCount = 0, partialCoverCount = 0, fullCoverCount = 0, liquidCount = 0;
            int roofCount = 0, wallSides = 0, doorSides = 0, windowSides = 0, lowWallSides = 0;
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    for (int level = 0; level < TacticalGrid.LevelCount; level++)
                    {
                        if (!grid.TryGetCell(new GridPosition(x, z, level), out GridCell cell))
                        {
                            continue;
                        }
                        if (level > 0) roofCount++;
                        if (!cell.HasGround) noGroundCount++;
                        else if (cell.HasObstacle) obstacleCount++;
                        else if (cell.IsLiquid) liquidCount++;
                        else walkableCount++;

                        if (cell.ObstacleCover == CoverLevel.Partial) partialCoverCount++;
                        else if (cell.ObstacleCover == CoverLevel.Full) fullCoverCount++;

                        for (int direction = 0; direction < 4; direction++)
                        {
                            switch (cell.GetEdge(direction).Kind)
                            {
                                case EdgeKind.Wall: wallSides++; break;
                                case EdgeKind.Door: doorSides++; break;
                                case EdgeKind.Window: windowSides++; break;
                                case EdgeKind.LowWall: lowWallSides++; break;
                            }
                        }
                    }
                }
            }

            Debug.Log(LogPrefix + $"Grille {width} × {depth} : {walkableCount} cases praticables, "
                + $"{obstacleCount} bloquées par un obstacle ({partialCoverCount} couvertures partielles, {fullCoverCount} totales), "
                + $"{noGroundCount} sans sol, {liquidCount} d'eau ou de lave, {CountBlockedPassages(grid)} passages bloqués par une falaise ; "
                + $"{roofCount} cases de toit, {ladderCount} échelles ; côtés de cases : {wallSides} murs, {lowWallSides} murets, "
                + $"{windowSides} fenêtres, {doorSides} portes.", this);
        }

        /// <summary>
        /// Compte les passages bloqués entre deux cases praticables voisines du sol (falaises).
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

                    count += IsCliff(grid, position, position + GridPosition.East) ? 1 : 0;
                    count += IsCliff(grid, position, position + GridPosition.North) ? 1 : 0;
                }
            }
            return count;
        }

        private static bool IsCliff(TacticalGrid grid, GridPosition from, GridPosition to)
        {
            return grid.TryGetCell(to, out GridCell neighbor) && neighbor.IsWalkable
                && Mathf.Abs(grid.GetCell(from).SurfaceHeight - neighbor.SurfaceHeight) > grid.MaxStepHeight + 0.001f;
        }

        // Appelé par Unity quand on ajoute le composant à la main : présélectionne les calques du projet.
        private void Reset()
        {
            groundLayers = LayerMask.GetMask("Ground");
            obstacleLayers = LayerMask.GetMask("Obstacle");
            liquidLayers = LayerMask.GetMask("Water");
        }
    }
}
