using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Affiche la zone accessible du soldat sélectionné :
    /// bleu = atteignable avec 1 action, jaune = avec 2 actions.
    ///
    /// Toutes les cases sont regroupées dans un seul maillage (un seul objet à dessiner),
    /// reconstruit uniquement quand la zone change. Le maillage a deux parties (sous-maillages) :
    /// la partie 0 utilise le premier matériau (bleu), la partie 1 le second (jaune).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class MovementRangeView : MonoBehaviour
    {
        [Tooltip("Contrôleur de déplacement à écouter. Si vide, celui de la scène est recherché.")]
        [SerializeField] private UnitMoveController moveController;
        [Tooltip("Hauteur des cases colorées au-dessus de la surface.")]
        [SerializeField, Min(0f)] private float heightOffset = GroundOverlay.AreaHeight;
        [Tooltip("Taille d'une case colorée, en proportion de la case (laisse un fin espace entre les cases).")]
        [SerializeField, Range(0.5f, 1f)] private float cellDrawRatio = 0.92f;

        private const int OneActionSubmesh = 0;
        private const int TwoActionsSubmesh = 1;

        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<int> oneActionTriangles = new List<int>();
        private readonly List<int> twoActionsTriangles = new List<int>();

        private Mesh mesh;
        private MeshRenderer meshRenderer;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(UnitMoveController controller)
        {
            moveController = controller;
        }

        private void Awake()
        {
            meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.enabled = false;

            mesh = new Mesh { name = "MovementRange" };
            mesh.MarkDynamic(); // reconstruit souvent : Unity l'optimise pour les mises à jour
            mesh.subMeshCount = 2;
            GetComponent<MeshFilter>().sharedMesh = mesh;

            if (moveController == null)
            {
                moveController = FindAnyObjectByType<UnitMoveController>();
            }
        }

        private void OnEnable()
        {
            if (moveController != null)
            {
                moveController.AreaChanged += Rebuild;
                RoofSection.VisibilityChanged += Rebuild;
            }
        }

        private void OnDisable()
        {
            // Toujours, même si le contrôleur est déjà détruit (fin de scène) : un événement statique garderait l'ancienne vue en vie.
            RoofSection.VisibilityChanged -= Rebuild;
            if (moveController != null)
            {
                moveController.AreaChanged -= Rebuild;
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
            ReachableArea area = moveController.CurrentArea;
            if (area == null)
            {
                meshRenderer.enabled = false;
                return;
            }

            vertices.Clear();
            normals.Clear();
            oneActionTriangles.Clear();
            twoActionsTriangles.Clear();

            TacticalGrid grid = area.Grid;
            float half = grid.CellSize * cellDrawRatio / 2f;
            IReadOnlyList<GridPosition> cells = area.ReachableCells;

            for (int i = 0; i < cells.Count; i++)
            {
                GridPosition cell = cells[i];
                if (RoofSection.IsCellHidden(cell))
                {
                    continue; // case d'un toit effacé : on regarde l'intérieur du bâtiment
                }
                List<int> triangles = area.GetActionCost(cell) <= 1 ? oneActionTriangles : twoActionsTriangles;
                AddQuad(grid.GridToWorld(cell) + Vector3.up * heightOffset, half, triangles);
            }

            // Le maillage est en coordonnées de la scène : l'objet doit rester à l'origine, sans rotation.
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            transform.localScale = Vector3.one;

            mesh.Clear();
            mesh.subMeshCount = 2;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(oneActionTriangles, OneActionSubmesh);
            mesh.SetTriangles(twoActionsTriangles, TwoActionsSubmesh);
            mesh.RecalculateBounds();

            meshRenderer.enabled = true;
        }

        /// <summary>Ajoute un carré horizontal, face visible vers le haut.</summary>
        private void AddQuad(Vector3 center, float half, List<int> triangles)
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

            // Sens horaire vu du dessus (convention Unity pour une face visible).
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }
    }
}
