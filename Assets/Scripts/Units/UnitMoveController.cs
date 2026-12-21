using System;
using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Chef d'orchestre des déplacements, placé sur "Squad" à côté de UnitSelectionController.
    /// - Calcule la zone accessible du soldat sélectionné (GridPathfinder).
    /// - Suit la case sous la souris et prépare l'aperçu du trajet.
    /// - Au clic droit sur une case accessible, ordonne le déplacement (UnitMovement).
    ///
    /// Les affichages (MovementRangeView, PathPreview) écoutent AreaChanged et PreviewChanged.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelectionController))]
    public sealed class UnitMoveController : MonoBehaviour
    {
        private const string LogPrefix = "[UnitMoveController] ";
        private const string ActionMapName = "Tactical";

        // Le point touché par la souris est repoussé de cette distance à l'intérieur de la surface :
        // sur le flanc d'une falaise, on désigne ainsi le bloc touché et non la case voisine.
        private const float SurfacePushDistance = 0.01f;

        [Tooltip("Grille de la scène. Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;
        [Tooltip("Caméra utilisée pour savoir quelle case est sous la souris. Si vide, la caméra principale.")]
        [SerializeField] private Camera pointerCamera;
        [Tooltip("Calques du sol (terrain, blocs, rampes) visés par la souris.")]
        [SerializeField] private LayerMask groundLayers;
        [SerializeField, Min(1f)] private float maxPointerDistance = 200f;
        [Tooltip("Nombre d'actions de déplacement affichées. Provisoire : remplacé par les points d'action à l'étape 8.")]
        [SerializeField, Range(1, 2)] private int actionsForRange = 2;

        private readonly GridPathfinder pathfinder = new GridPathfinder();
        private readonly ReachableArea area = new ReachableArea();
        private readonly List<GridPosition> previewPath = new List<GridPosition>();
        private readonly List<UnitMovement> movements = new List<UnitMovement>();

        private UnitSelectionController selection;
        private InputAction pointerPositionAction;
        private InputAction moveOrderAction;
        private bool hasArea;
        private bool areaDirty;
        private bool hasHoveredCell;
        private GridPosition hoveredCell;

        /// <summary>Prévient que la zone accessible a changé (ou a disparu : CurrentArea vaut alors null).</summary>
        public event Action AreaChanged;

        /// <summary>Prévient que l'aperçu du trajet a changé (PreviewPath vide = pas d'aperçu).</summary>
        public event Action PreviewChanged;

        /// <summary>Zone accessible du soldat sélectionné, ou null si elle n'est pas affichée.</summary>
        public ReachableArea CurrentArea => hasArea ? area : null;

        /// <summary>Trajet vers la case survolée, départ inclus ; vide s'il n'y a pas d'aperçu.</summary>
        public IReadOnlyList<GridPosition> PreviewPath => previewPath;

        public TacticalGrid Grid => gridManager != null ? gridManager.Grid : null;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GridManager grid, Camera cameraForPointer, LayerMask ground)
        {
            gridManager = grid;
            pointerCamera = cameraForPointer;
            groundLayers = ground;
        }

        private void Awake()
        {
            selection = GetComponent<UnitSelectionController>();

            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }
            if (pointerCamera == null)
            {
                pointerCamera = Camera.main;
            }

            if (!ResolveInputActions())
            {
                enabled = false;
            }
        }

        private void OnEnable()
        {
            pointerPositionAction?.actionMap.Enable();
            selection.SelectionChanged += OnSelectionChanged;
        }

        private void OnDisable()
        {
            selection.SelectionChanged -= OnSelectionChanged;
        }

        private void Start()
        {
            // Start : tous les Awake sont faits, la liste des soldats de la sélection est prête.
            foreach (Unit unit in selection.Units)
            {
                if (unit.TryGetComponent(out UnitMovement movement))
                {
                    movements.Add(movement);
                    movement.MovementFinished += OnMovementFinished;
                }
            }
            areaDirty = true;
        }

        private void OnDestroy()
        {
            foreach (UnitMovement movement in movements)
            {
                if (movement != null)
                {
                    movement.MovementFinished -= OnMovementFinished;
                }
            }
        }

        private void Update()
        {
            if (areaDirty && !IsAnyUnitMoving())
            {
                RefreshArea();
            }

            if (!hasArea)
            {
                return;
            }

            UpdateHoveredCell();

            if (moveOrderAction.WasPressedThisFrame())
            {
                TryOrderMove();
            }
        }

        private void OnSelectionChanged(Unit unit)
        {
            areaDirty = true;
        }

        private void OnMovementFinished(UnitMovement movement)
        {
            areaDirty = true;
        }

        /// <summary>Recalcule la zone accessible du soldat sélectionné.</summary>
        private void RefreshArea()
        {
            Unit unit = selection.SelectedUnit;
            TacticalGrid grid = Grid;

            // Le soldat se place sur la grille dans son Start : on réessaiera à l'image suivante.
            if (unit == null || grid == null || !unit.IsPlacedOnGrid || !unit.TryGetComponent(out UnitMovement movement))
            {
                if (unit == null)
                {
                    areaDirty = false;
                }
                HideArea();
                return;
            }

            pathfinder.ComputeReachableArea(grid, unit.GridPosition, movement.MovementRange, actionsForRange, area);
            hasArea = true;
            areaDirty = false;
            hasHoveredCell = false;
            ClearPreview();
            AreaChanged?.Invoke();
        }

        private void HideArea()
        {
            if (!hasArea)
            {
                return;
            }

            hasArea = false;
            hasHoveredCell = false;
            ClearPreview();
            AreaChanged?.Invoke();
        }

        /// <summary>Met à jour l'aperçu quand la souris passe sur une autre case.</summary>
        private void UpdateHoveredCell()
        {
            bool hasCell = TryGetCellUnderPointer(out GridPosition cell);
            if (hasCell == hasHoveredCell && (!hasCell || cell == hoveredCell))
            {
                return; // même case qu'à l'image précédente : rien à recalculer
            }

            hasHoveredCell = hasCell;
            hoveredCell = cell;

            if (hasCell && area.TryGetPath(cell, previewPath))
            {
                PreviewChanged?.Invoke();
            }
            else
            {
                ClearPreview();
            }
        }

        private void TryOrderMove()
        {
            Unit unit = selection.SelectedUnit;
            if (unit == null || previewPath.Count < 2 || IsAnyUnitMoving() || !unit.TryGetComponent(out UnitMovement movement))
            {
                return;
            }

            if (movement.StartMove(previewPath))
            {
                // La zone et l'aperçu disparaissent pendant le trajet ; ils reviennent à l'arrivée.
                HideArea();
                areaDirty = true;
            }
        }

        private void ClearPreview()
        {
            if (previewPath.Count == 0)
            {
                return;
            }

            previewPath.Clear();
            PreviewChanged?.Invoke();
        }

        /// <summary>Case de la grille sous la souris (rayon depuis la caméra vers les calques du sol).</summary>
        private bool TryGetCellUnderPointer(out GridPosition cell)
        {
            cell = default;
            TacticalGrid grid = Grid;
            if (grid == null || pointerCamera == null)
            {
                return false;
            }

            Ray ray = pointerCamera.ScreenPointToRay(pointerPositionAction.ReadValue<Vector2>());
            if (!Physics.Raycast(ray, out RaycastHit hit, maxPointerDistance, groundLayers, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            cell = grid.WorldToGrid(hit.point - hit.normal * SurfacePushDistance);
            return grid.IsInside(cell);
        }

        private bool IsAnyUnitMoving()
        {
            for (int i = 0; i < movements.Count; i++)
            {
                if (movements[i] != null && movements[i].IsMoving)
                {
                    return true;
                }
            }
            return false;
        }

        private bool ResolveInputActions()
        {
            InputActionAsset actions = InputSystem.actions;
            InputActionMap map = actions != null ? actions.FindActionMap(ActionMapName) : null;
            if (map == null)
            {
                Debug.LogError(LogPrefix + $"Carte d'actions \"{ActionMapName}\" introuvable dans les actions du projet.", this);
                return false;
            }

            pointerPositionAction = map.FindAction("PointerPosition", true);
            moveOrderAction = map.FindAction("MoveOrder", true);
            return true;
        }
    }
}
