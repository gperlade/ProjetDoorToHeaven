using System;
using DoorToHeaven.CameraSystem;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.BaseManagement
{
    /// <summary>
    /// Étage regardé dans la base : Page précédente monte d'un étage, Page suivante descend (ou les boutons de l'interface).
    /// Affiche l'étage choisi (BaseView) et y amène la caméra.
    /// </summary>
    [DefaultExecutionOrder(100)] // après BaseView.Start, qui construit les étages
    [DisallowMultipleComponent]
    public sealed class BaseFloorController : MonoBehaviour
    {
        private const string LogPrefix = "[BaseFloorController] ";
        private const string ActionMapName = "Camera";

        [SerializeField] private BaseView baseView;
        [SerializeField] private CameraController cameraController;

        private InputAction floorUpAction;
        private InputAction floorDownAction;

        /// <summary>Étage regardé (0 = le plus haut).</summary>
        public int CurrentFloor { get; private set; }
        public int FloorCount => baseView != null ? baseView.FloorCount : 0;
        public bool CanGoUp => CurrentFloor > 0;
        public bool CanGoDown => CurrentFloor < FloorCount - 1;

        /// <summary>Prévient que l'étage regardé a changé.</summary>
        public event Action<int> FloorChanged;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(BaseView view, CameraController cameraToMove)
        {
            baseView = view;
            cameraController = cameraToMove;
        }

        public void GoUp()
        {
            SetFloor(CurrentFloor - 1);
        }

        public void GoDown()
        {
            SetFloor(CurrentFloor + 1);
        }

        public void SetFloor(int floor)
        {
            if (baseView == null || !baseView.IsBuilt)
            {
                return;
            }
            int clamped = BaseLayout.ClampFloor(floor, FloorCount);
            bool changed = clamped != CurrentFloor;
            CurrentFloor = clamped;
            baseView.ShowFloor(CurrentFloor);
            if (cameraController != null)
            {
                cameraController.SetFixedArea(baseView.GetFloorArea(), baseView.GetFloorHeight(CurrentFloor));
            }
            if (changed)
            {
                FloorChanged?.Invoke(CurrentFloor);
            }
        }

        private void Awake()
        {
            InputActionMap map = InputSystem.actions != null ? InputSystem.actions.FindActionMap(ActionMapName) : null;
            floorUpAction = map?.FindAction("FloorUp");
            floorDownAction = map?.FindAction("FloorDown");
            if (floorUpAction == null || floorDownAction == null)
            {
                Debug.LogWarning(LogPrefix + "Actions FloorUp / FloorDown introuvables : seuls les boutons changent d'étage.", this);
            }
        }

        private void OnEnable()
        {
            floorUpAction?.actionMap.Enable();
        }

        private void Start()
        {
            // Premier étage affiché : celui du haut.
            SetFloor(0);
            FloorChanged?.Invoke(CurrentFloor);
        }

        private void Update()
        {
            if (floorUpAction != null && floorUpAction.WasPressedThisFrame())
            {
                GoUp();
            }
            else if (floorDownAction != null && floorDownAction.WasPressedThisFrame())
            {
                GoDown();
            }
        }
    }
}
