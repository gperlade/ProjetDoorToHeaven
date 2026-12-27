using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Éventails translucides posés au sol pour la vigilance (GameDesign, section « Vigilance ») :
    /// - pendant le choix de la direction, l'éventail proposé (couleur vive) suit la souris ;
    /// - ensuite, chaque soldat en vigilance garde son éventail affiché en plus pâle, y compris pendant le tour ennemi.
    /// - étape 42 : un ennemi visible en vigilance a un éventail rouge, limité aux cases qu'il voit vraiment (y passer déclenche son tir).
    /// L'éventail est fait de carrés posés sur chaque case surveillée, à la hauteur de la case : il reste
    /// visible sur les plateaux. Les cases du cône que le soldat ne voit pas (pas de ligne de vue) sont
    /// plus sombres : un garde qui s'y trouve ne déclenche pas de tir de réaction.
    /// Les maillages sont calculés seulement quand la direction ou l'état de vigilance change ;
    /// les lignes de vue, qui ne dépendent que de la case du soldat, sont gardées en mémoire.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OverwatchConeView : MonoBehaviour
    {
        [Tooltip("Contrôleur de vigilance. Si vide, celui de la scène est recherché.")]
        [SerializeField] private OverwatchController overwatch;
        [Tooltip("Grille de la scène (hauteur du terrain). Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;
        [Tooltip("Calques qui arrêtent la ligne de vue : relief et obstacles.")]
        [SerializeField] private LayerMask sightBlockingLayers;

        [Header("Choix de la direction")]
        [Tooltip("Cases vues par le soldat.")]
        [SerializeField] private Material previewMaterial;
        [Tooltip("Cases du cône sans ligne de vue (plus sombres).")]
        [SerializeField] private Material previewHiddenMaterial;

        [Header("Soldats en vigilance (plus pâle)")]
        [Tooltip("Cases vues par le soldat.")]
        [SerializeField] private Material activeMaterial;
        [Tooltip("Cases du cône sans ligne de vue (plus sombres).")]
        [SerializeField] private Material activeHiddenMaterial;

        [Header("Ennemis en vigilance (étape 42)")]
        [Tooltip("Cases surveillées par un ennemi que le joueur voit.")]
        [SerializeField] private Material enemyMaterial;

        private readonly List<UnitVisibility> enemyVisibilities = new List<UnitVisibility>();
        private readonly List<UnitOverwatch> watchers = new List<UnitOverwatch>();
        private readonly List<ConeRenderer> activeCones = new List<ConeRenderer>();
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<int> visibleTriangles = new List<int>();
        private readonly List<int> hiddenTriangles = new List<int>();
        private ConeRenderer previewCone;

        // Lignes de vue déjà calculées depuis la case du soldat : une case est connue si son tampon vaut lineOfSightStamp.
        private bool[,] cellVisible;
        private int[,] cellStamp;
        private int lineOfSightStamp;
        private GridPosition lineOfSightOrigin;

        /// <summary>Un objet de la scène qui affiche un éventail (maillage réutilisé, deux matériaux).</summary>
        private sealed class ConeRenderer
        {
            public GameObject Root;
            public Mesh Mesh;
            public MeshRenderer Renderer;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(OverwatchController controller, GridManager grid, LayerMask sightBlockers,
            Material preview, Material previewHidden, Material active, Material activeHidden, Material enemy = null)
        {
            enemyMaterial = enemy;
            overwatch = controller;
            gridManager = grid;
            sightBlockingLayers = sightBlockers;
            previewMaterial = preview;
            previewHiddenMaterial = previewHidden;
            activeMaterial = active;
            activeHiddenMaterial = activeHidden;
        }

        private void Awake()
        {
            if (overwatch == null)
            {
                overwatch = FindAnyObjectByType<OverwatchController>();
            }
            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }
        }

        private void OnEnable()
        {
            if (overwatch != null)
            {
                overwatch.ChoiceStarted += RefreshPreview;
                overwatch.ChoiceEnded += RefreshPreview;
                overwatch.DirectionChanged += RefreshPreview;
            }
            for (int i = 0; i < watchers.Count; i++)
            {
                watchers[i].Changed += OnOverwatchChanged;
            }
            for (int i = 0; i < enemyVisibilities.Count; i++)
            {
                enemyVisibilities[i].VisibilityChanged += OnEnemyVisibilityChanged;
            }
        }

        private void OnDisable()
        {
            if (overwatch != null)
            {
                overwatch.ChoiceStarted -= RefreshPreview;
                overwatch.ChoiceEnded -= RefreshPreview;
                overwatch.DirectionChanged -= RefreshPreview;
            }
            for (int i = 0; i < watchers.Count; i++)
            {
                if (watchers[i] != null)
                {
                    watchers[i].Changed -= OnOverwatchChanged;
                }
            }
            for (int i = 0; i < enemyVisibilities.Count; i++)
            {
                if (enemyVisibilities[i] != null)
                {
                    enemyVisibilities[i].VisibilityChanged -= OnEnemyVisibilityChanged;
                }
            }
        }

        private void Start()
        {
            foreach (UnitOverwatch watcher in FindObjectsByType<UnitOverwatch>())
            {
                watchers.Add(watcher);
                watcher.Changed += OnOverwatchChanged;
                if (watcher.Unit.Team == UnitTeam.Enemy && watcher.TryGetComponent(out UnitVisibility visibility))
                {
                    enemyVisibilities.Add(visibility);
                    visibility.VisibilityChanged += OnEnemyVisibilityChanged;
                }
            }
            RefreshPreview();
            RefreshActiveCones();
        }

        private void OnEnemyVisibilityChanged(UnitVisibility visibility)
        {
            if (visibility.TryGetComponent(out UnitOverwatch watcher) && watcher.IsActive)
            {
                RefreshActiveCones();
            }
        }

        private void OnOverwatchChanged(UnitOverwatch watcher)
        {
            RefreshActiveCones();
        }

        private void RefreshPreview()
        {
            bool show = overwatch != null && overwatch.IsChoosing && overwatch.Watcher != null;
            if (!show)
            {
                if (previewCone != null)
                {
                    previewCone.Root.SetActive(false);
                }
                return;
            }

            previewCone ??= CreateConeRenderer("OverwatchCone_Preview", previewMaterial, previewHiddenMaterial);
            BuildCone(previewCone.Mesh, overwatch.Watcher.transform.position, overwatch.Direction, overwatch.RangeInCells,
                overwatch.ConeAngleDegrees);
            previewCone.Root.SetActive(true);
        }

        /// <summary>Un éventail pâle par soldat en vigilance (en jeu), un rouge par ennemi visible en vigilance ; les autres objets sont cachés.</summary>
        private void RefreshActiveCones()
        {
            int used = 0;
            for (int i = 0; i < watchers.Count; i++)
            {
                UnitOverwatch watcher = watchers[i];
                if (watcher == null || !watcher.IsActive || !TargetFinder.IsInPlay(watcher.Unit) || !UnitVisibility.IsVisibleToPlayer(watcher.Unit)
                    || !watcher.TryGetComponent(out Combatant combatant) || combatant.Weapon == null)
                {
                    continue;
                }

                if (used == activeCones.Count)
                {
                    activeCones.Add(CreateConeRenderer("OverwatchCone_Active_" + (used + 1), activeMaterial, activeHiddenMaterial));
                }

                ConeRenderer cone = activeCones[used];
                bool isEnemy = watcher.Unit.Team == UnitTeam.Enemy && enemyMaterial != null;
                cone.Renderer.sharedMaterials = isEnemy
                    ? new[] { enemyMaterial, enemyMaterial }
                    : new[] { activeMaterial, activeHiddenMaterial != null ? activeHiddenMaterial : activeMaterial };
                BuildCone(cone.Mesh, watcher.transform.position, watcher.Direction, combatant.WatchRangeInCells,
                    overwatch != null ? overwatch.GetConeAngle(watcher.Unit) : OverwatchSettings.Default.ConeAngleDegrees, !isEnemy);
                cone.Root.SetActive(true);
                used++;
            }

            for (int i = used; i < activeCones.Count; i++)
            {
                activeCones[i].Root.SetActive(false);
            }
        }

        private ConeRenderer CreateConeRenderer(string objectName, Material visibleMaterial, Material hiddenMaterial)
        {
            var root = new GameObject(objectName);
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); // sommets en coordonnées du monde
            var mesh = new Mesh { name = objectName };
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = root.AddComponent<MeshRenderer>();
            // Deux parties du maillage : 0 = cases vues, 1 = cases sans ligne de vue.
            meshRenderer.sharedMaterials = new[] { visibleMaterial, hiddenMaterial != null ? hiddenMaterial : visibleMaterial };
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            return new ConeRenderer { Root = root, Mesh = mesh, Renderer = meshRenderer };
        }

        /// <summary>
        /// Construit l'éventail case par case : chaque case dont le centre est dans le cône reçoit un carré
        /// posé sur sa surface (plus AreaHeight), comme la zone de déplacement. Les carrés des cases vues
        /// vont dans la première partie du maillage, ceux des cases sans ligne de vue dans la seconde.
        /// coneAngle : même ouverture que la règle de déclenchement (réglage commun, ou passif Observateur du soldat).
        /// drawHidden : faux pour un ennemi, dont on ne montre que les cases vraiment surveillées.
        /// </summary>
        private void BuildCone(Mesh mesh, Vector3 origin, Vector3 direction, float rangeInCells, float coneAngle, bool drawHidden = true)
        {
            vertices.Clear();
            visibleTriangles.Clear();
            hiddenTriangles.Clear();

            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid != null)
            {
                GridPosition originCell = grid.WorldToGrid(origin);
                Vector3 originFeet = grid.GridToWorld(originCell);
                float range = rangeInCells * grid.CellSize;
                float half = grid.CellSize * 0.5f;
                int radiusInCells = Mathf.CeilToInt(rangeInCells);
                PrepareLineOfSightCache(grid, originCell);

                for (int dx = -radiusInCells; dx <= radiusInCells; dx++)
                {
                    for (int dz = -radiusInCells; dz <= radiusInCells; dz++)
                    {
                        var cellPosition = new GridPosition(originCell.X + dx, originCell.Z + dz);
                        if (!grid.TryGetCell(cellPosition, out GridCell cell) || !cell.HasGround)
                        {
                            continue;
                        }

                        Vector3 center = grid.GridToWorld(cellPosition);
                        if (OverwatchRules.IsInCone(originFeet, direction, coneAngle, range, center))
                        {
                            bool visible = IsCellVisible(cellPosition, originFeet, center);
                            if (visible || drawHidden)
                            {
                                AddQuad(center + Vector3.up * GroundOverlay.AreaHeight, half, visible ? visibleTriangles : hiddenTriangles);
                            }
                        }
                    }
                }
            }

            mesh.Clear();
            mesh.subMeshCount = 2;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(visibleTriangles, 0);
            mesh.SetTriangles(hiddenTriangles, 1);
            mesh.RecalculateBounds();
        }

        /// <summary>Si le soldat a changé de case, les lignes de vue déjà calculées ne valent plus : on change de tampon.</summary>
        private void PrepareLineOfSightCache(TacticalGrid grid, GridPosition originCell)
        {
            if (cellVisible == null || cellVisible.GetLength(0) != grid.Width || cellVisible.GetLength(1) != grid.Depth)
            {
                cellVisible = new bool[grid.Width, grid.Depth];
                cellStamp = new int[grid.Width, grid.Depth];
                lineOfSightStamp = 0;
            }

            if (lineOfSightStamp == 0 || originCell != lineOfSightOrigin)
            {
                lineOfSightStamp++;
                lineOfSightOrigin = originCell;
            }
        }

        /// <summary>Ligne de vue du soldat vers la case (même test que le déclenchement), calculée une seule fois par case.</summary>
        private bool IsCellVisible(GridPosition cell, Vector3 originFeet, Vector3 cellFeet)
        {
            if (cellStamp[cell.X, cell.Z] != lineOfSightStamp)
            {
                cellVisible[cell.X, cell.Z] = LineOfSight.HasLineOfSight(originFeet, cellFeet, sightBlockingLayers);
                cellStamp[cell.X, cell.Z] = lineOfSightStamp;
            }
            return cellVisible[cell.X, cell.Z];
        }

        /// <summary>Carré horizontal centré sur un point, face visible vers le haut.</summary>
        private void AddQuad(Vector3 center, float half, List<int> triangles)
        {
            int start = vertices.Count;
            vertices.Add(center + new Vector3(-half, 0f, -half));
            vertices.Add(center + new Vector3(-half, 0f, half));
            vertices.Add(center + new Vector3(half, 0f, half));
            vertices.Add(center + new Vector3(half, 0f, -half));
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }
    }
}
