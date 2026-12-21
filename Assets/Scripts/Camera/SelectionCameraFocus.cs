using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.CameraSystem
{
    /// <summary>
    /// Recentre la caméra sur le soldat sélectionné.
    /// Placé sur CameraRig, à côté du CameraController : il écoute UnitSelectionController
    /// et appelle CameraController.FocusOn à chaque sélection.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CameraController))]
    public sealed class SelectionCameraFocus : MonoBehaviour
    {
        [Tooltip("Sélection à suivre. Si vide, celle de la scène est recherchée.")]
        [SerializeField] private UnitSelectionController selection;

        private CameraController cameraController;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(UnitSelectionController selectionToFollow)
        {
            selection = selectionToFollow;
        }

        private void Awake()
        {
            cameraController = GetComponent<CameraController>();
            if (selection == null)
            {
                selection = FindAnyObjectByType<UnitSelectionController>();
            }
        }

        private void OnEnable()
        {
            if (selection != null)
            {
                selection.SelectionChanged += FocusOnUnit;
            }
        }

        private void OnDisable()
        {
            if (selection != null)
            {
                selection.SelectionChanged -= FocusOnUnit;
            }
        }

        private void FocusOnUnit(Unit unit)
        {
            if (unit != null)
            {
                cameraController.FocusOn(unit.transform.position);
            }
        }
    }
}
