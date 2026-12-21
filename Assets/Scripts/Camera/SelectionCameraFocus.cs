using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.CameraSystem
{
    /// <summary>
    /// Recentre la caméra sur le soldat sélectionné.
    /// Placé sur CameraRig, à côté du CameraController : il écoute UnitSelectionController
    /// et appelle CameraController.FocusOn à chaque sélection, ainsi qu'au début de chaque tour du joueur
    /// (la caméra a pu suivre les gardes pendant le tour ennemi).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CameraController))]
    public sealed class SelectionCameraFocus : MonoBehaviour
    {
        [Tooltip("Sélection à suivre. Si vide, celle de la scène est recherchée.")]
        [SerializeField] private UnitSelectionController selection;
        [Tooltip("Gestionnaire des tours (recentrage au début du tour du joueur). Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;

        private CameraController cameraController;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(UnitSelectionController selectionToFollow, TurnManager turns)
        {
            selection = selectionToFollow;
            turnManager = turns;
        }

        private void Awake()
        {
            cameraController = GetComponent<CameraController>();
            if (selection == null)
            {
                selection = FindAnyObjectByType<UnitSelectionController>();
            }
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
        }

        private void OnEnable()
        {
            if (selection != null)
            {
                selection.SelectionChanged += FocusOnUnit;
            }
            if (turnManager != null)
            {
                turnManager.TurnStarted += OnTurnStarted;
            }
        }

        private void OnDisable()
        {
            if (selection != null)
            {
                selection.SelectionChanged -= FocusOnUnit;
            }
            if (turnManager != null)
            {
                turnManager.TurnStarted -= OnTurnStarted;
            }
        }

        private void OnTurnStarted(int turnNumber)
        {
            if (selection != null)
            {
                FocusOnUnit(selection.SelectedUnit);
            }
        }

        private void FocusOnUnit(Unit unit)
        {
            if (unit != null && !unit.IsEliminated)
            {
                cameraController.FocusOn(unit.transform.position);
            }
        }
    }
}
