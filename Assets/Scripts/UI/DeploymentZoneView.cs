using System.Collections.Generic;
using DoorToHeaven.Core;
using DoorToHeaven.Deployment;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Zone de déploiement au sol : un carré vert translucide par case de la zone, affiché seulement
    /// pendant la phase de déploiement. Le maillage est construit une fois (la zone ne change pas).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class DeploymentZoneView : MonoBehaviour
    {
        [Tooltip("Déploiement à afficher. Si vide, il est recherché.")]
        [SerializeField] private DeploymentController deployment;
        [Tooltip("Gestionnaire des tours (la zone disparaît au lancement de la mission). Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Part de la case couverte par le carré (un petit écart sépare les cases).")]
        [SerializeField, Range(0.5f, 1f)] private float cellDrawRatio = 0.92f;

        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();
        private MeshRenderer meshRenderer;
        private Mesh mesh;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(DeploymentController controller, TurnManager turns)
        {
            deployment = controller;
            turnManager = turns;
        }

        private void Awake()
        {
            meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.enabled = false;
            mesh = new Mesh { name = "DeploymentZone" };
            GetComponent<MeshFilter>().sharedMesh = mesh;
            if (deployment == null)
            {
                deployment = FindAnyObjectByType<DeploymentController>();
            }
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
        }

        private void OnEnable()
        {
            if (turnManager != null)
            {
                turnManager.PhaseChanged += OnPhaseChanged;
            }
        }

        private void OnDisable()
        {
            if (turnManager != null)
            {
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
        }

        private void OnDestroy()
        {
            if (mesh != null)
            {
                Destroy(mesh);
            }
        }

        // Start : la grille est scannée (GridManager.Awake), les hauteurs des cases sont connues.
        private void Start()
        {
            Build();
            OnPhaseChanged(turnManager != null ? turnManager.Phase : TurnPhase.Player);
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            meshRenderer.enabled = phase == TurnPhase.Deployment && vertices.Count > 0;
        }

        private void Build()
        {
            TacticalGrid grid = deployment != null ? deployment.Grid : null;
            if (grid == null)
            {
                return;
            }

            float half = grid.CellSize * cellDrawRatio / 2f;
            IReadOnlyList<Vector2Int> cells = deployment.ZoneCells;
            for (int i = 0; i < cells.Count; i++)
            {
                Vector3 center = grid.GridToWorld(new GridPosition(cells[i].x, cells[i].y)) + Vector3.up * GroundOverlay.AreaHeight;
                int start = vertices.Count;
                vertices.Add(center + new Vector3(-half, 0f, -half));
                vertices.Add(center + new Vector3(-half, 0f, half));
                vertices.Add(center + new Vector3(half, 0f, half));
                vertices.Add(center + new Vector3(half, 0f, -half));
                for (int n = 0; n < 4; n++)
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

            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            transform.localScale = Vector3.one;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }
    }
}
