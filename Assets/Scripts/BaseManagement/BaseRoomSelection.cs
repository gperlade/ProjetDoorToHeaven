using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace DoorToHeaven.BaseManagement
{
    /// <summary>
    /// Clic gauche sur une salle de la base : elle est sélectionnée (cadre lumineux au sol) et sa fiche s'affiche.
    /// Un clic ailleurs (roche, couloir) ou un changement d'étage la désélectionne.
    /// La sélection est suspendue pendant le placement d'une construction, et effacée avant que la base soit reconstruite.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BaseRoomSelection : MonoBehaviour
    {
        private const string ActionMapName = "Tactical";
        private const float FrameThickness = 0.25f;
        private const float FrameHeight = 0.12f;

        [SerializeField] private Camera viewCamera;
        [SerializeField] private BaseFloorController floors;
        [SerializeField] private BaseView baseView;
        [Tooltip("Matériau du cadre de sélection.")]
        [SerializeField] private Material frameMaterial;
        [SerializeField, Min(1f)] private float maxRayDistance = 300f;

        private InputAction selectAction;
        private InputAction pointerPositionAction;
        private Transform frame;
        private readonly Transform[] frameSides = new Transform[4];

        public BaseRoomView Selected { get; private set; }

        /// <summary>Vrai pendant le placement d'une construction : les clics ne sélectionnent pas de salle.</summary>
        public bool Suspended { get; set; }

        /// <summary>Prévient que la salle sélectionnée a changé (null : aucune).</summary>
        public event Action<BaseRoomView> SelectionChanged;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(Camera cameraForClicks, BaseFloorController floorController, BaseView view, Material selectionMaterial)
        {
            baseView = view;
            viewCamera = cameraForClicks;
            floors = floorController;
            frameMaterial = selectionMaterial;
        }

        public void Select(BaseRoomView room)
        {
            if (room == Selected)
            {
                return;
            }
            Selected = room;
            UpdateFrame();
            SelectionChanged?.Invoke(Selected);
        }

        private void Awake()
        {
            if (viewCamera == null)
            {
                viewCamera = Camera.main;
            }
            InputActionMap map = InputSystem.actions != null ? InputSystem.actions.FindActionMap(ActionMapName) : null;
            selectAction = map?.FindAction("Select");
            pointerPositionAction = map?.FindAction("PointerPosition");
            CreateFrame();
        }

        private void OnEnable()
        {
            selectAction?.actionMap.Enable();
            if (floors != null)
            {
                floors.FloorChanged += OnFloorChanged;
            }
            if (baseView != null)
            {
                baseView.Rebuilding += OnBaseRebuilding;
            }
        }

        private void OnDisable()
        {
            if (floors != null)
            {
                floors.FloorChanged -= OnFloorChanged;
            }
            if (baseView != null)
            {
                baseView.Rebuilding -= OnBaseRebuilding;
            }
        }

        private void Update()
        {
            if (Suspended || selectAction == null || pointerPositionAction == null || viewCamera == null || !selectAction.WasPressedThisFrame())
            {
                return;
            }
            // Un clic sur l'interface n'agit pas sur la base derrière.
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            Ray ray = viewCamera.ScreenPointToRay(pointerPositionAction.ReadValue<Vector2>());
            BaseRoomView room = null;
            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                room = hit.collider.GetComponentInParent<BaseRoomView>();
            }
            Select(room);
        }

        private void OnFloorChanged(int floor)
        {
            Select(null);
        }

        /// <summary>Les salles vont être détruites et recréées : la sélection est effacée.</summary>
        private void OnBaseRebuilding()
        {
            Select(null);
        }

        /// <summary>Cadre de 4 barres posé au sol autour de la salle sélectionnée.</summary>
        private void CreateFrame()
        {
            frame = new GameObject("RoomSelectionFrame").transform;
            frame.SetParent(transform, false);
            for (int i = 0; i < frameSides.Length; i++)
            {
                GameObject side = GameObject.CreatePrimitive(PrimitiveType.Cube);
                side.name = "Side_" + i;
                Destroy(side.GetComponent<Collider>()); // le cadre ne doit pas capter les clics
                if (frameMaterial != null)
                {
                    side.GetComponent<Renderer>().sharedMaterial = frameMaterial;
                }
                side.transform.SetParent(frame, false);
                frameSides[i] = side.transform;
            }
            frame.gameObject.SetActive(false);
        }

        private void UpdateFrame()
        {
            if (frame == null)
            {
                return;
            }
            if (Selected == null || Selected.Room == null)
            {
                frame.SetParent(transform, false); // le cadre ne doit pas être détruit avec la salle
                frame.gameObject.SetActive(false);
                return;
            }

            BoxCollider area = Selected.GetComponent<BoxCollider>();
            Vector3 size = area != null ? area.size : new Vector3(6f, 0f, 6f);
            frame.SetParent(Selected.transform, false);
            frame.localPosition = Vector3.zero;
            float y = FrameHeight / 2f + 0.25f;
            frameSides[0].localPosition = new Vector3(size.x / 2f, y, 0f);
            frameSides[0].localScale = new Vector3(size.x, FrameHeight, FrameThickness);
            frameSides[1].localPosition = new Vector3(size.x / 2f, y, size.z);
            frameSides[1].localScale = new Vector3(size.x, FrameHeight, FrameThickness);
            frameSides[2].localPosition = new Vector3(0f, y, size.z / 2f);
            frameSides[2].localScale = new Vector3(FrameThickness, FrameHeight, size.z);
            frameSides[3].localPosition = new Vector3(size.x, y, size.z / 2f);
            frameSides[3].localScale = new Vector3(FrameThickness, FrameHeight, size.z);
            frame.gameObject.SetActive(true);
        }
    }
}
