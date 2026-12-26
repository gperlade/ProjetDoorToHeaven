using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Pendant la visée (étape 87) : la case de chaque couverture explosive qu'on peut viser est éclairée ; une fois l'une d'elles choisie,
    /// toute la zone de son explosion. Ajouté au lancement par GrenadeTargetView, dont il reprend la couleur.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class ExplosiveTargetView : MonoBehaviour
    {
        private const float CellDrawRatio = 0.92f;

        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();
        private ExplosiveTargeting targeting;
        private GridManager gridManager;
        private MeshRenderer meshRenderer;
        private Mesh mesh;

        /// <summary>Crée la vue. Sans visée dans la scène, elle reste vide.</summary>
        public static ExplosiveTargetView Create(Transform parent, Material material)
        {
            var root = new GameObject("ExplosiveTargetArea", typeof(MeshFilter), typeof(MeshRenderer));
            root.transform.SetParent(parent, false);
            var view = root.AddComponent<ExplosiveTargetView>();
            view.meshRenderer.sharedMaterial = material;
            return view;
        }

        private void Awake()
        {
            meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.enabled = false;
            mesh = new Mesh { name = "ExplosiveTargetArea" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        private void Start()
        {
            gridManager = FindAnyObjectByType<GridManager>();
            targeting = FindAnyObjectByType<ExplosiveTargeting>();
            if (targeting != null)
            {
                targeting.Changed += Rebuild;
            }
        }

        private void OnDestroy()
        {
            if (targeting != null)
            {
                targeting.Changed -= Rebuild;
            }
            Destroy(mesh);
        }

        private void Rebuild()
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            vertices.Clear();
            triangles.Clear();
            if (grid != null)
            {
                float half = grid.CellSize * CellDrawRatio / 2f;
                if (targeting.Current != null)
                {
                    foreach (GridPosition cell in targeting.BlastCells)
                    {
                        AddQuad(grid.GridToWorld(cell), half);
                    }
                }
                else
                {
                    foreach (ExplosiveCover cover in targeting.Targets)
                    {
                        AddQuad(grid.GridToWorld(cover.GetCell(grid)), half);
                    }
                }
            }
            meshRenderer.enabled = vertices.Count > 0;
            // Le maillage est en coordonnées de la scène.
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        private void AddQuad(Vector3 ground, float half)
        {
            Vector3 center = ground + Vector3.up * GroundOverlay.MarkerHeight;
            int start = vertices.Count;
            vertices.Add(center + new Vector3(-half, 0f, -half));
            vertices.Add(center + new Vector3(-half, 0f, half));
            vertices.Add(center + new Vector3(half, 0f, half));
            vertices.Add(center + new Vector3(half, 0f, -half));
            triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }
    }
}
