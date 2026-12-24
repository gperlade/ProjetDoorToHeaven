using DoorToHeaven.Objectives;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Zone de retour (étape 40d) : les cases de la zone d'arrivée en bleu, affichées quand la porte a été rouverte au DHD.
    /// Un soldat placé là peut passer la porte.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class ExtractionZoneView : MonoBehaviour
    {
        [Tooltip("Retour par la porte. Si vide, il est recherché.")]
        [SerializeField] private ExtractionController extraction;
        [Tooltip("Part de la case couverte par le carré (un petit écart sépare les cases).")]
        [SerializeField, Range(0.5f, 1f)] private float cellDrawRatio = 0.92f;

        private MeshRenderer meshRenderer;
        private Mesh mesh;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(ExtractionController controller)
        {
            extraction = controller;
        }

        private void Awake()
        {
            meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.enabled = false;
            mesh = new Mesh { name = "ExtractionZone" };
            GetComponent<MeshFilter>().sharedMesh = mesh;
            if (extraction == null)
            {
                extraction = FindAnyObjectByType<ExtractionController>();
            }
            if (extraction != null)
            {
                extraction.GateOpened += Show;
            }
        }

        private void OnDestroy()
        {
            if (extraction != null)
            {
                extraction.GateOpened -= Show;
            }
            if (mesh != null)
            {
                Destroy(mesh);
            }
        }

        private void Show()
        {
            if (extraction.ArrivalZone == null)
            {
                return;
            }
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            transform.localScale = Vector3.one;
            meshRenderer.enabled = CellAreaMesh.Build(mesh, extraction.ArrivalZone.Grid, extraction.ArrivalZone.ZoneCells, cellDrawRatio) > 0;
        }
    }
}
