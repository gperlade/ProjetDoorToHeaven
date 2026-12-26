using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Zone d'explosion pendant la visée de la grenade, sur un objet de la scène avec MeshFilter et MeshRenderer :
    /// un carré lumineux par case de la zone, posé sur le sol de chaque case (orange si le lancer est possible,
    /// gris sinon), et une croix au-dessus de chaque rocher qui sera détruit.
    /// Les personnages qui seront touchés sont entourés par TargetMarkersView.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class GrenadeTargetView : MonoBehaviour
    {
        [Tooltip("Visée de la grenade à suivre. Si vide, elle est recherchée.")]
        [SerializeField] private GrenadeController grenade;
        [Tooltip("Matériau de la zone quand le lancer est possible.")]
        [SerializeField] private Material validMaterial;
        [Tooltip("Matériau de la zone quand le lancer est impossible (hors de portée, case non visible).")]
        [SerializeField] private Material invalidMaterial;
        [Tooltip("Modèle (désactivé) de la croix affichée au-dessus d'un rocher qui sera détruit.")]
        [SerializeField] private GameObject coverMarkerTemplate;
        [Tooltip("Part de la case couverte par chaque carré (un petit espace sépare les cases).")]
        [SerializeField, Range(0.5f, 1f)] private float cellDrawRatio = 0.92f;
        [Tooltip("Hauteur de la croix au-dessus du sommet du rocher, en mètres.")]
        [SerializeField, Min(0f)] private float coverMarkerLift = 0.25f;

        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();
        private readonly List<GameObject> coverMarkers = new List<GameObject>();

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Color DeviceColor = new Color(0.35f, 0.75f, 1f, 0.34f); // bleu : objet posé, personne n'est blessé (étape 90)

        private Mesh mesh;
        private MeshRenderer meshRenderer;
        private MaterialPropertyBlock deviceProperties;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GrenadeController controller, Material valid, Material invalid, GameObject coverMarker)
        {
            grenade = controller;
            validMaterial = valid;
            invalidMaterial = invalid;
            coverMarkerTemplate = coverMarker;
        }

        private void Awake()
        {
            if (grenade == null)
            {
                grenade = FindAnyObjectByType<GrenadeController>();
            }

            mesh = new Mesh { name = "GrenadeBlastArea" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.enabled = false;
            ExplosiveTargetView.Create(transform.parent, validMaterial); // étape 87
            if (coverMarkerTemplate != null)
            {
                coverMarkerTemplate.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (grenade != null)
            {
                grenade.ChoiceStarted += Rebuild;
                grenade.ChoiceEnded += Rebuild;
                grenade.PreviewChanged += Rebuild;
            }
        }

        private void OnDisable()
        {
            if (grenade != null)
            {
                grenade.ChoiceStarted -= Rebuild;
                grenade.ChoiceEnded -= Rebuild;
                grenade.PreviewChanged -= Rebuild;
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
            TacticalGrid grid = grenade != null ? grenade.Grid : null;
            bool visible = grid != null && grenade.IsChoosing && grenade.HasTarget && grenade.BlastCells.Count > 0;
            meshRenderer.enabled = visible;
            RefreshCoverMarkers(visible);
            if (!visible)
            {
                return;
            }

            vertices.Clear();
            normals.Clear();
            triangles.Clear();
            float half = grid.CellSize * cellDrawRatio / 2f;
            IReadOnlyList<GridPosition> cells = grenade.BlastCells;
            for (int i = 0; i < cells.Count; i++)
            {
                AddQuad(grid.GridToWorld(cells[i]) + Vector3.up * GroundOverlay.MarkerHeight, half);
            }

            // Le maillage est en coordonnées de la scène : l'objet doit rester à l'origine, sans rotation.
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            transform.localScale = Vector3.one;

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            meshRenderer.sharedMaterial = grenade.TargetStatus == GrenadeTargetStatus.Valid ? validMaterial : invalidMaterial;
            deviceProperties ??= new MaterialPropertyBlock();
            deviceProperties.SetColor(BaseColorId, DeviceColor);
            bool device = grenade.Item.IsDevice && grenade.TargetStatus == GrenadeTargetStatus.Valid;
            meshRenderer.SetPropertyBlock(device ? deviceProperties : null);
        }

        /// <summary>Une croix au-dessus de chaque rocher qui sera détruit, les autres croix sont cachées.</summary>
        private void RefreshCoverMarkers(bool visible)
        {
            IReadOnlyList<DestructibleCover> covers = grenade != null ? grenade.PreviewCovers : null;
            int needed = visible && covers != null ? covers.Count : 0;
            while (coverMarkers.Count < needed && coverMarkerTemplate != null)
            {
                GameObject copy = Instantiate(coverMarkerTemplate, transform);
                copy.name = "CoverDestroyedMarker_" + (coverMarkers.Count + 1);
                coverMarkers.Add(copy);
            }

            for (int i = 0; i < coverMarkers.Count; i++)
            {
                bool active = i < needed && covers[i] != null;
                coverMarkers[i].SetActive(active);
                if (active)
                {
                    coverMarkers[i].transform.position = GetTopOf(covers[i]) + Vector3.up * coverMarkerLift;
                }
            }
        }

        /// <summary>Point le plus haut du rocher, au-dessus de son centre (lu dans ses colliders).</summary>
        private static Vector3 GetTopOf(DestructibleCover cover)
        {
            Collider[] colliders = cover.GetComponentsInChildren<Collider>();
            if (colliders.Length == 0)
            {
                return cover.transform.position;
            }

            Bounds bounds = colliders[0].bounds;
            for (int i = 1; i < colliders.Length; i++)
            {
                bounds.Encapsulate(colliders[i].bounds);
            }
            return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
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
