using System;
using System.Collections.Generic;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Deployment
{
    /// <summary>
    /// Phase de déploiement (GameDesign, section « Phase de déploiement »), placée sur "Squad" :
    /// avant le tour 1, le joueur sélectionne un soldat (clic gauche, comme d'habitude) puis clique sur une case
    /// de la zone verte (clic gauche sur une case libre, ou clic droit) ; une case occupée par un autre soldat
    /// échange les deux. Entrée ou le bouton « COMMENCER LA MISSION » lancent le tour 1.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelectionController))]
    public sealed class DeploymentController : MonoBehaviour
    {
        private const string LogPrefix = "[DeploymentController] ";
        private const string ActionMapName = "Tactical";
        private const float MaxClickDistance = 500f;

        [SerializeField] private GridManager gridManager;
        [SerializeField] private TurnManager turnManager;
        [SerializeField] private Camera pointerCamera;
        [Tooltip("Calques des personnages (un clic sur un soldat le sélectionne, un clic droit échange).")]
        [SerializeField] private LayerMask unitLayers;
        [Tooltip("Calques du sol (clic sur une case).")]
        [SerializeField] private LayerMask groundLayers;
        [Tooltip("Cases de la zone de déploiement (x, z), lues dans le plan de la carte (symbole D).")]
        [SerializeField] private List<Vector2Int> zoneCells = new List<Vector2Int>();
        [Tooltip("Vision de l'escouade (brouillard recalculé après chaque placement). Facultatif.")]
        [SerializeField] private SquadVision vision;

        private UnitSelectionController selection;
        private InputAction selectAction;
        private InputAction moveOrderAction;
        private InputAction pointerPositionAction;
        private InputAction startAction;

        /// <summary>Prévient qu'un soldat vient d'être placé (ou que deux soldats ont échangé leurs places).</summary>
        public event Action SoldierPlaced;

        /// <summary>Vrai pendant la phase de déploiement.</summary>
        public bool IsDeploying => turnManager != null && turnManager.IsDeployment;

        public IReadOnlyList<Vector2Int> ZoneCells => zoneCells;

        /// <summary>
        /// Zone devant la porte, par où l'escouade rentre : la zone de déploiement, sauf dans une défense (étape 49), où l'escouade se
        /// déploie autour de l'objectif.
        /// </summary>
        public IReadOnlyList<Vector2Int> ExitCells => exitCells ?? zoneCells;

        private List<Vector2Int> exitCells;

        public TacticalGrid Grid => gridManager != null ? gridManager.Grid : null;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GridManager grid, TurnManager turns, Camera cameraForPointer, LayerMask clickableUnits, LayerMask ground,
            IReadOnlyList<Vector2Int> zone, SquadVision squadVision)
        {
            gridManager = grid;
            turnManager = turns;
            pointerCamera = cameraForPointer;
            unitLayers = clickableUnits;
            groundLayers = ground;
            zoneCells = new List<Vector2Int>(zone);
            vision = squadVision;
        }

        /// <summary>Zone de la carte construite au lancement de la mission (étape 40).</summary>
        public void SetZone(IReadOnlyList<Vector2Int> zone, IReadOnlyList<Vector2Int> exit = null)
        {
            zoneCells = zone != null ? new List<Vector2Int>(zone) : new List<Vector2Int>();
            exitCells = exit != null ? new List<Vector2Int>(exit) : null;
        }

        /// <summary>Vrai si la case fait partie de la zone de déploiement.</summary>
        public bool IsZoneCell(GridPosition cell) => Contains(zoneCells, cell);

        /// <summary>Vrai si la case est devant la porte, dans la zone de retour.</summary>
        public bool IsExitCell(GridPosition cell) => Contains(ExitCells, cell);

        private static bool Contains(IReadOnlyList<Vector2Int> cells, GridPosition cell)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                if (cells[i].x == cell.X && cells[i].y == cell.Z)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Place le soldat sélectionné sur la case (ou l'échange avec le soldat qui s'y trouve). Retourne false si refusé.</summary>
        public bool TryPlaceSelected(GridPosition cell)
        {
            Unit unit = selection.SelectedUnit;
            TacticalGrid grid = Grid;
            if (!IsDeploying || unit == null || grid == null)
            {
                return false;
            }

            bool walkable = grid.TryGetCell(cell, out GridCell gridCell) && gridCell.IsWalkable;
            IGridOccupant occupant = walkable ? gridCell.Occupant : null;
            Unit occupantUnit = occupant as Unit;
            bool occupantIsSoldier = occupantUnit != null && occupantUnit.Team != UnitTeam.Enemy;

            DeploymentPlacement placement = DeploymentRules.GetPlacement(IsZoneCell(cell), walkable, occupant, occupantIsSoldier, unit);
            bool done;
            switch (placement)
            {
                case DeploymentPlacement.Move:
                    done = unit.PlaceAt(cell);
                    break;
                case DeploymentPlacement.Swap:
                    done = Unit.SwapPlaces(unit, occupantUnit);
                    break;
                default:
                    return false;
            }

            if (done)
            {
                if (vision != null)
                {
                    vision.Refresh(); // le brouillard suit le placement (aucun garde n'est révélé pendant le déploiement)
                }
                SoldierPlaced?.Invoke();
            }
            return done;
        }

        /// <summary>Termine le déploiement et commence le tour 1.</summary>
        public bool StartMission()
        {
            return turnManager != null && turnManager.StartMission();
        }

        private void Awake()
        {
            selection = GetComponent<UnitSelectionController>();
            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
            if (vision == null)
            {
                vision = FindAnyObjectByType<SquadVision>();
            }
            if (pointerCamera == null)
            {
                pointerCamera = Camera.main;
            }

            InputActionAsset actions = InputSystem.actions;
            InputActionMap map = actions != null ? actions.FindActionMap(ActionMapName) : null;
            if (map == null)
            {
                Debug.LogError(LogPrefix + $"Carte d'actions \"{ActionMapName}\" introuvable : le déploiement est désactivé.", this);
                enabled = false;
                return;
            }
            selectAction = map.FindAction("Select", true);
            moveOrderAction = map.FindAction("MoveOrder", true);
            pointerPositionAction = map.FindAction("PointerPosition", true);
            startAction = map.FindAction("EndTurn", true);
        }

        private void Update()
        {
            if (!IsDeploying)
            {
                return;
            }

            if (startAction.WasPressedThisFrame())
            {
                StartMission();
                return;
            }
            if (UiPointerGuard.IsPointerOverUi())
            {
                return;
            }

            // Clic gauche : sur un soldat, la sélection s'en charge ; sur une case libre, le soldat sélectionné s'y place.
            if (selectAction.WasPressedThisFrame() && !TryRaycast(unitLayers, out _) && TryGetClickedCell(groundLayers, out GridPosition freeCell))
            {
                TryPlaceSelected(freeCell);
            }
            // Clic droit : sur une case ou sur un autre soldat (échange).
            else if (moveOrderAction.WasPressedThisFrame() && TryGetClickedCell(unitLayers | groundLayers, out GridPosition cell))
            {
                TryPlaceSelected(cell);
            }
        }

        private bool TryRaycast(LayerMask layers, out RaycastHit hit)
        {
            hit = default;
            if (pointerCamera == null)
            {
                return false;
            }
            Ray ray = pointerCamera.ScreenPointToRay(pointerPositionAction.ReadValue<Vector2>());
            return PointerRaycast.Raycast(ray, out hit, MaxClickDistance, layers);
        }

        /// <summary>Case sous la souris : celle du personnage touché, sinon celle du sol touché.</summary>
        private bool TryGetClickedCell(LayerMask layers, out GridPosition cell)
        {
            cell = default;
            TacticalGrid grid = Grid;
            if (grid == null || !TryRaycast(layers, out RaycastHit hit))
            {
                return false;
            }
            Unit unit = hit.collider.GetComponentInParent<Unit>();
            cell = unit != null ? unit.GridPosition : grid.WorldToGrid(hit.point);
            return grid.IsInside(cell);
        }
    }
}
