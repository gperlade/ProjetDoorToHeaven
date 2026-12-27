using DoorToHeaven.Deployment;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Cases que le vortex va balayer (étape 142), en orange devant la porte, avec un texte : quand le soldat sélectionné peut composer l'adresse,
    /// et quand l'ennemi compose la nôtre. Créé par ObjectiveHud.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GateVortexView : MonoBehaviour
    {
        private const int FontSize = 18;
        private const float LabelHeight = 1.6f;
        private const float CellDrawRatio = 0.92f;
        private const float AreaLift = 0.02f; // au-dessus des cases de déplacement

        private static readonly Color ZoneColor = new Color(1f, 0.5f, 0.1f, 0.8f);
        private static readonly Color LabelColor = new Color(1f, 0.78f, 0.45f);

        private Text label;
        private GateVortex vortex;
        private ExtractionController extraction;
        private UnitSelectionController selection;
        private MeshRenderer zone;
        private Mesh mesh;
        private Material material;
        private Camera mainCamera;
        private Vector3 center;

        /// <summary>Vrai si les cases sont montrées en ce moment.</summary>
        public bool IsShown { get; private set; }

        /// <summary>Texte montré au-dessus des cases.</summary>
        public string Text => label.text;

        public static GateVortexView Create(Text marker, GateVortex gateVortex, ExtractionController extractionController, DeploymentController arrival,
            UnitSelectionController unitSelection, Material zoneMaterial)
        {
            Text text = Instantiate(marker, marker.transform.parent);
            text.name = "VortexLabel";
            text.transform.SetSiblingIndex(marker.transform.GetSiblingIndex()); // sous les panneaux
            text.fontSize = FontSize;
            text.color = LabelColor;
            text.raycastTarget = false;
            text.enabled = false;
            text.gameObject.SetActive(true);
            var view = text.gameObject.AddComponent<GateVortexView>();
            view.label = text;
            view.vortex = gateVortex;
            view.extraction = extractionController;
            view.selection = unitSelection;
            view.BuildZone(arrival, zoneMaterial);
            return view;
        }

        /// <summary>Ce qui attend les cases orange. friend : un des nôtres qui s'y trouve ; enemies : ennemis visibles.</summary>
        public static string FormatLabel(bool isThreatening, string friend, int enemies)
        {
            if (isThreatening)
            {
                return string.IsNullOrEmpty(friend) ? "VORTEX AU PROCHAIN TOUR" : $"VORTEX AU PROCHAIN TOUR\n{friend} sera emporté : dégagez la porte";
            }
            if (!string.IsNullOrEmpty(friend))
            {
                return $"DÉGAGEZ LA PORTE\n{friend} est devant le vortex";
            }
            return enemies > 1 ? $"LE VORTEX EMPORTERA\n{enemies} ennemis" : enemies == 1 ? "LE VORTEX EMPORTERA\n1 ennemi" : "VORTEX À L'OUVERTURE";
        }

        private void BuildZone(DeploymentController arrival, Material zoneMaterial)
        {
            var area = new GameObject("VortexZone", typeof(MeshFilter), typeof(MeshRenderer));
            area.transform.position = Vector3.up * AreaLift;
            mesh = new Mesh { name = "VortexZone" };
            area.GetComponent<MeshFilter>().sharedMesh = mesh;
            zone = area.GetComponent<MeshRenderer>();
            zone.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            zone.enabled = false;
            if (zoneMaterial != null)
            {
                material = new Material(zoneMaterial);
                material.SetColor("_BaseColor", ZoneColor);
                material.renderQueue++; // dessinées après elles
                zone.sharedMaterial = material;
            }
            if (arrival != null && arrival.Grid != null)
            {
                CellAreaMesh.Build(mesh, arrival.Grid, vortex.Cells, CellDrawRatio);
                Vector2Int middle = vortex.Cells[vortex.Cells.Count / 2];
                center = arrival.Grid.GridToWorld(new Grid.GridPosition(middle.x, middle.y));
            }
        }

        private void LateUpdate()
        {
            bool threatens = vortex != null && vortex.IsThreatening;
            IsShown = vortex != null && !extraction.IsGateOpen && (threatens || extraction.CanDial(selection != null ? selection.SelectedUnit : null));
            zone.enabled = IsShown;
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }
            if (!IsShown || mainCamera == null)
            {
                label.enabled = false;
                return;
            }
            Unit friend = vortex.FindFriend();
            string text = FormatLabel(threatens, friend != null ? friend.DisplayName : string.Empty, friend == null ? vortex.CountVisibleEnemies() : 0);
            if (label.text != text)
            {
                label.text = text;
            }
            Vector3 screen = mainCamera.WorldToScreenPoint(center + Vector3.up * LabelHeight);
            label.enabled = screen.z > 0f;
            label.rectTransform.position = new Vector3(screen.x, screen.y, 0f);
        }

        private void OnDestroy()
        {
            Destroy(mesh);
            Destroy(material);
            if (zone != null)
            {
                Destroy(zone.gameObject);
            }
        }
    }
}
