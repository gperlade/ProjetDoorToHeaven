using System.Collections.Generic;
using DoorToHeaven.Grid;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Brouillard de guerre au sol (GameDesign, section « Brouillard de guerre ») : un voile sombre sur chaque case
    /// qu'aucun soldat ne voit. Un seul maillage, reconstruit seulement quand les cases vues changent
    /// (SquadVision.SeenCellsChanged : un soldat atteint une case, un soldat est éliminé, un rocher est détruit).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class FogOverlayView : MonoBehaviour
    {
        [Tooltip("Vision de l'escouade. Si vide, elle est recherchée.")]
        [SerializeField] private SquadVision vision;
        [Tooltip("Hauteur du voile au-dessus du sol, en mètres (sous la zone de déplacement).")]
        [SerializeField, Min(0f)] private float heightOffset = GroundOverlay.DecorationThickness + 0.015f;

        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();
        private Mesh mesh;
        private MeshRenderer meshRenderer;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(SquadVision squadVision)
        {
            vision = squadVision;
        }

        private void Awake()
        {
            meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.enabled = false; // rien avant le premier calcul de la vision
            mesh = new Mesh { name = "FogOfWar", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            if (vision == null)
            {
                vision = FindAnyObjectByType<SquadVision>();
            }
        }

        private void OnEnable()
        {
            if (vision != null)
            {
                vision.SeenCellsChanged += Rebuild;
            }
            RoofSection.VisibilityChanged += Rebuild;
        }

        private void OnDisable()
        {
            RoofSection.VisibilityChanged -= Rebuild;
            if (vision != null)
            {
                vision.SeenCellsChanged -= Rebuild;
            }
        }

        private void OnDestroy()
        {
            if (mesh != null)
            {
                Destroy(mesh);
            }
        }

        private void Rebuild()
        {
            TacticalGrid grid = vision != null ? vision.Grid : null;
            if (grid == null)
            {
                meshRenderer.enabled = false;
                return;
            }

            vertices.Clear();
            normals.Clear();
            triangles.Clear();
            float half = grid.CellSize / 2f; // cases entières : le voile est continu
            for (int z = 0; z < grid.Depth; z++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    // Le sol, et le toit s'il y en a un (sauf un toit effacé : on regarde alors l'intérieur).
                    for (int level = 0; level < TacticalGrid.LevelCount; level++)
                    {
                        var cell = new GridPosition(x, z, level);
                        if (!grid.TryGetCell(cell, out GridCell gridCell) || !gridCell.HasGround || vision.IsCellSeen(cell)
                            || RoofSection.IsCellHidden(cell))
                        {
                            continue;
                        }
                        AddQuad(grid.GridToWorld(cell) + Vector3.up * heightOffset, half);
                    }
                }
            }

            // Le maillage est en coordonnées de la scène : l'objet doit rester à l'origine, sans rotation.
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            transform.localScale = Vector3.one;

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            meshRenderer.enabled = vertices.Count > 0;
        }

        /// <summary>Ajoute un carré horizontal, face visible vers le haut.</summary>
        private void AddQuad(Vector3 center, float half)
        {
            int start = vertices.Count;
            vertices.Add(center + new Vector3(-half, 0f, -half));
            vertices.Add(center + new Vector3(-half, 0f, half));
            vertices.Add(center + new Vector3(half, 0f, half));
            vertices.Add(center + new Vector3(half, 0f, -half));
            for (int i = 0; i < 4; i++)
            {
                normals.Add(Vector3.up);
            }
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }
    }
}
