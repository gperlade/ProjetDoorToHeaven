using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Approche discrète (étape 79) : un œil rouge sur chaque case accessible où un ennemi visible remarquerait le soldat sélectionné,
    /// comme dans XCOM 2. Un seul maillage, refait quand la zone accessible change. Créé par ConcealmentHud.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DetectionZoneView : MonoBehaviour
    {
        private const int EyeSegments = 6;
        private const float EyeWidth = 0.27f;
        private const float EyeHeight = 0.15f;
        private const float LineWidth = 0.045f;
        private const float PupilSize = 0.075f;
        private static readonly Color EyeColor = new Color(1f, 0.16f, 0.1f, 1f);

        private readonly HashSet<GridPosition> noticed = new HashSet<GridPosition>();
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();
        private SquadConcealment concealment;
        private EnemyAwareness awareness;
        private UnitMoveController moves;
        private UnitSelectionController selection;
        private TurnManager turns;
        private Camera viewCamera;
        private Mesh mesh;
        private Material material;
        private MeshRenderer meshRenderer;
        private bool dirty = true;
        private float drawnYaw = float.NaN;

        /// <summary>Cases accessibles où le soldat sélectionné serait remarqué.</summary>
        public IReadOnlyCollection<GridPosition> NoticedCells => noticed;

        /// <summary>Crée l'affichage. model : matériau des cases accessibles, dont l'œil reprend le rendu avec sa propre couleur.</summary>
        public static DetectionZoneView Create(SquadConcealment squadConcealment, Material model)
        {
            var view = new GameObject("DetectionZoneView").AddComponent<DetectionZoneView>();
            view.concealment = squadConcealment;
            view.awareness = squadConcealment.GetComponent<EnemyAwareness>();
            view.meshRenderer.sharedMaterial = view.material = new Material(model) { name = "DetectionEye", color = EyeColor };
            view.material.renderQueue = model.renderQueue + 1; // par-dessus les cases bleues et jaunes
            return view;
        }

        /// <summary>Vrai si le soldat serait remarqué quelque part sur ce chemin (sa case de départ ne compte pas).</summary>
        public bool IsNoticedOn(IReadOnlyList<GridPosition> path)
        {
            for (int i = 1; i < path.Count; i++)
            {
                if (noticed.Contains(path[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private void Awake()
        {
            mesh = new Mesh { name = "DetectionEyes" };
            mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            meshRenderer = gameObject.AddComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.enabled = false;
            moves = FindAnyObjectByType<UnitMoveController>();
            selection = FindAnyObjectByType<UnitSelectionController>();
            turns = FindAnyObjectByType<TurnManager>();
            viewCamera = Camera.main;
        }

        private void OnEnable()
        {
            if (moves != null)
            {
                moves.AreaChanged += MarkDirty;
            }
            RoofSection.VisibilityChanged += MarkDirty;
        }

        private void OnDisable()
        {
            if (moves != null)
            {
                moves.AreaChanged -= MarkDirty;
            }
            RoofSection.VisibilityChanged -= MarkDirty;
        }

        private void OnDestroy()
        {
            Destroy(mesh);
            Destroy(material);
        }

        private void MarkDirty() => dirty = true;

        // En fin d'image : la zone accessible et les ennemis visibles sont à jour, quel que soit l'ordre des événements.
        private void LateUpdate()
        {
            ReachableArea area = moves != null && concealment.IsConcealed && (turns == null || turns.IsPlayerTurn) ? moves.CurrentArea : null;
            if (area == null)
            {
                if (meshRenderer.enabled)
                {
                    meshRenderer.enabled = false;
                    noticed.Clear();
                    dirty = true;
                }
                return;
            }
            // Les yeux restent droits à l'écran : ils tournent avec la caméra, par quarts de tour divisés en deux.
            float yaw = viewCamera != null ? Mathf.Round(viewCamera.transform.eulerAngles.y / 45f) * 45f : 0f;
            if (dirty || !Mathf.Approximately(yaw, drawnYaw))
            {
                if (dirty)
                {
                    awareness.CollectNoticedCells(area.ReachableCells, noticed, selection != null ? selection.SelectedUnit : null);
                }
                dirty = false;
                drawnYaw = yaw;
                Rebuild(area.Grid, yaw);
            }
        }

        private void Rebuild(TacticalGrid grid, float yaw)
        {
            vertices.Clear();
            triangles.Clear();
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            foreach (GridPosition cell in noticed)
            {
                if (!RoofSection.IsCellHidden(cell))
                {
                    AddEye(grid.GridToWorld(cell) + Vector3.up * GroundOverlay.MarkerHeight, rotation);
                }
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            meshRenderer.enabled = vertices.Count > 0;
        }

        /// <summary>Une amande (deux arcs) et une pupille ronde, à plat sur le sol.</summary>
        private void AddEye(Vector3 center, Quaternion rotation)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                int first = vertices.Count;
                for (int i = 0; i <= EyeSegments; i++)
                {
                    float x = Mathf.Lerp(-1f, 1f, i / (float)EyeSegments);
                    float arc = (1f - x * x) * side;
                    vertices.Add(center + rotation * new Vector3(x * EyeWidth, 0f, arc * EyeHeight));
                    vertices.Add(center + rotation * new Vector3(x * (EyeWidth + LineWidth), 0f, arc * EyeHeight + side * LineWidth));
                }
                for (int i = 0; i < EyeSegments; i++)
                {
                    int a = first + i * 2;
                    AddTriangle(a, a + 1, a + 3, side < 0);
                    AddTriangle(a, a + 3, a + 2, side < 0);
                }
            }
            int middle = vertices.Count;
            vertices.Add(center);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                vertices.Add(center + new Vector3(Mathf.Sin(angle) * PupilSize, 0f, Mathf.Cos(angle) * PupilSize));
            }
            for (int i = 0; i < 8; i++)
            {
                AddTriangle(middle, middle + 1 + i, middle + 1 + (i + 1) % 8, false);
            }
        }

        private void AddTriangle(int a, int b, int c, bool flipped)
        {
            triangles.Add(a);
            triangles.Add(flipped ? c : b);
            triangles.Add(flipped ? b : c);
        }
    }
}
