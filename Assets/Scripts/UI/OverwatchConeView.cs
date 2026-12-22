using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Éventails translucides posés au sol pour la vigilance (GameDesign, section « Vigilance ») :
    /// - pendant le choix de la direction, l'éventail proposé (couleur vive) suit la souris ;
    /// - ensuite, chaque soldat en vigilance garde son éventail affiché en plus pâle, y compris pendant le tour ennemi.
    /// L'éventail est fait de carrés posés sur chaque case surveillée, à la hauteur de la case : il reste
    /// visible sur les plateaux. La ligne de vue, elle, n'est pas dessinée (elle est vérifiée au moment du tir).
    /// Les maillages sont calculés seulement quand la direction ou l'état de vigilance change.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OverwatchConeView : MonoBehaviour
    {
        [Tooltip("Contrôleur de vigilance. Si vide, celui de la scène est recherché.")]
        [SerializeField] private OverwatchController overwatch;
        [Tooltip("Grille de la scène (hauteur du terrain). Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;
        [Tooltip("Matériau de l'éventail pendant le choix de la direction.")]
        [SerializeField] private Material previewMaterial;
        [Tooltip("Matériau, plus pâle, des éventails des soldats en vigilance.")]
        [SerializeField] private Material activeMaterial;

        private readonly List<UnitOverwatch> watchers = new List<UnitOverwatch>();
        private readonly List<ConeRenderer> activeCones = new List<ConeRenderer>();
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();
        private ConeRenderer previewCone;

        /// <summary>Un objet de la scène qui affiche un éventail (maillage réutilisé).</summary>
        private sealed class ConeRenderer
        {
            public GameObject Root;
            public Mesh Mesh;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(OverwatchController controller, GridManager grid, Material preview, Material active)
        {
            overwatch = controller;
            gridManager = grid;
            previewMaterial = preview;
            activeMaterial = active;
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
        }

        private void Start()
        {
            foreach (UnitOverwatch watcher in FindObjectsByType<UnitOverwatch>())
            {
                watchers.Add(watcher);
                watcher.Changed += OnOverwatchChanged;
            }
            RefreshPreview();
            RefreshActiveCones();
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

            previewCone ??= CreateConeRenderer("OverwatchCone_Preview", previewMaterial);
            BuildCone(previewCone.Mesh, overwatch.Watcher.transform.position, overwatch.Direction, overwatch.RangeInCells);
            previewCone.Root.SetActive(true);
        }

        /// <summary>Un éventail pâle par soldat en vigilance (en jeu) ; les autres objets sont cachés.</summary>
        private void RefreshActiveCones()
        {
            int used = 0;
            for (int i = 0; i < watchers.Count; i++)
            {
                UnitOverwatch watcher = watchers[i];
                if (watcher == null || !watcher.IsActive || !TargetFinder.IsInPlay(watcher.Unit)
                    || !watcher.TryGetComponent(out Combatant combatant) || combatant.Weapon == null)
                {
                    continue;
                }

                if (used == activeCones.Count)
                {
                    activeCones.Add(CreateConeRenderer("OverwatchCone_Active_" + (used + 1), activeMaterial));
                }

                ConeRenderer cone = activeCones[used];
                BuildCone(cone.Mesh, watcher.transform.position, watcher.Direction, combatant.Weapon.Range);
                cone.Root.SetActive(true);
                used++;
            }

            for (int i = used; i < activeCones.Count; i++)
            {
                activeCones[i].Root.SetActive(false);
            }
        }

        private ConeRenderer CreateConeRenderer(string objectName, Material material)
        {
            var root = new GameObject(objectName);
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); // sommets en coordonnées du monde
            var mesh = new Mesh { name = objectName };
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = root.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            return new ConeRenderer { Root = root, Mesh = mesh };
        }

        /// <summary>
        /// Construit l'éventail case par case : chaque case dont le centre est dans le cône reçoit un carré
        /// posé sur sa surface (plus AreaHeight), comme la zone de déplacement. C'est la règle de déclenchement
        /// (centre de la case dans le cône), et l'éventail reste visible sur tous les niveaux du relief.
        /// </summary>
        private void BuildCone(Mesh mesh, Vector3 origin, Vector3 direction, float rangeInCells)
        {
            vertices.Clear();
            triangles.Clear();

            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid != null)
            {
                GridPosition originCell = grid.WorldToGrid(origin);
                Vector3 originFeet = grid.GridToWorld(originCell);
                float range = rangeInCells * grid.CellSize;
                float half = grid.CellSize * 0.5f;
                int radiusInCells = Mathf.CeilToInt(rangeInCells);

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
                        if (OverwatchRules.IsInCone(originFeet, direction, OverwatchRules.ConeAngleDegrees, range, center))
                        {
                            AddQuad(center + Vector3.up * GroundOverlay.AreaHeight, half);
                        }
                    }
                }
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        /// <summary>Carré horizontal centré sur un point, face visible vers le haut.</summary>
        private void AddQuad(Vector3 center, float half)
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
