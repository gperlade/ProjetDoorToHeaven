using System;
using System.Collections.Generic;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Chef d'orchestre des déplacements, placé sur "Squad" à côté de UnitSelectionController.
    /// - Calcule la zone accessible du soldat sélectionné selon ses points d'action restants
    ///   (2 points : bleu et jaune ; 1 point : bleu seulement ; 0 point : aucune zone).
    /// - Suit la case sous la souris et prépare l'aperçu du trajet.
    /// - Maj + clic droit : pose un point de passage (étape 130), le trajet passera par là ; Échap les retire.
    /// - Au clic droit sur une case accessible, ordonne le déplacement (UnitMovement)
    ///   puis dépense les points correspondants (1 pour le bleu, 2 pour le jaune).
    /// - Empêche la fin du tour tant qu'un soldat se déplace.
    /// - Ne montre aucune zone et n'accepte aucun ordre pendant la phase ennemie, ni en mode visée.
    ///
    /// Les affichages (MovementRangeView, PathPreview) écoutent AreaChanged et PreviewChanged.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelectionController))]
    public sealed class UnitMoveController : MonoBehaviour, ITurnEndBlocker
    {
        private const string LogPrefix = "[UnitMoveController] ";
        private const string ActionMapName = "Tactical";

        // Nombre maximal d'actions de déplacement dans un tour (zone bleue + zone jaune).
        private const int MaxMovementActions = 2;

        // Le point touché par la souris est repoussé de cette distance à l'intérieur de la surface :
        // sur le flanc d'une falaise, on désigne ainsi le bloc touché et non la case voisine.
        private const float SurfacePushDistance = 0.01f;

        // Comme le scan de la grille : un peu au-dessus du sol, pour trouver le bon étage.
        private const float LadderProbeHeight = 0.1f;

        [Tooltip("Grille de la scène. Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;
        [Tooltip("Gestionnaire des tours. Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Caméra utilisée pour savoir quelle case est sous la souris. Si vide, la caméra principale.")]
        [SerializeField] private Camera pointerCamera;
        [Tooltip("Calques du sol (terrain, blocs, rampes) visés par la souris.")]
        [SerializeField] private LayerMask groundLayers;
        [SerializeField, Min(1f)] private float maxPointerDistance = 200f;

        private readonly GridPathfinder pathfinder = new GridPathfinder();
        private readonly ReachableArea area = new ReachableArea();
        private readonly MovementRoute route = new MovementRoute();
        private readonly List<GridPosition> previewPath = new List<GridPosition>();
        private readonly List<UnitMovement> movements = new List<UnitMovement>();
        private readonly List<UnitActionPoints> actionPoints = new List<UnitActionPoints>();
        private readonly List<Combat.UnitSuppression> suppressions = new List<Combat.UnitSuppression>();

        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private InputAction pointerPositionAction;
        private InputAction moveOrderAction;
        private InputAction waypointAction;
        private int movementActions;
        private bool hasDestination;
        private bool hoverDirty;
        private bool hasArea;
        private bool areaDirty;
        private bool hasHoveredCell;
        private GridPosition hoveredCell;

        /// <summary>Prévient que la zone accessible a changé (ou a disparu : CurrentArea vaut alors null).</summary>
        public event Action AreaChanged;

        /// <summary>Prévient que l'aperçu du trajet a changé (PreviewPath vide = pas d'aperçu).</summary>
        public event Action PreviewChanged;

        /// <summary>
        /// Prévient qu'un déplacement d'Assaut éclair vient de commencer (mode AssaultMove) : il ne coûte aucun point ici,
        /// la compétence (SkillController) paie son coût et ouvre la visée à l'arrivée.
        /// </summary>
        public event Action<Unit> AssaultMoveStarted;

        /// <summary>
        /// Prévient qu'un déplacement de compétence vient de commencer (mode SkillTarget, par exemple se rapprocher d'un blessé
        /// avant les Soins) : il coûte 1 point comme un déplacement normal.
        /// </summary>
        public event Action<Unit> SkillMoveStarted;

        /// <summary>Zone accessible du soldat sélectionné, ou null si elle n'est pas affichée.</summary>
        public ReachableArea CurrentArea => hasArea ? area : null;

        /// <summary>
        /// Trajet vers la case survolée, départ inclus ; vide s'il n'y a pas d'aperçu. Avec des points de passage et la souris ailleurs :
        /// le trajet déjà choisi.
        /// </summary>
        public IReadOnlyList<GridPosition> PreviewPath => previewPath;

        /// <summary>Points de passage posés par le joueur (étape 130).</summary>
        public IReadOnlyList<GridPosition> Waypoints => route.Points;

        public TacticalGrid Grid => gridManager != null ? gridManager.Grid : null;

        /// <summary>Vrai en mode Assaut éclair : zone bleue seulement, déplacement payé par la compétence.</summary>
        internal bool IsAssaultMove => modeState != null && modeState.Current == TacticalMode.AssaultMove;

        // Déplacement de groupe (étape 136) : SquadMoveController prend le clic droit, la zone de ce soldat disparaît.
        private bool isGroupMove;

        /// <summary>Laisse (vrai) ou reprend (faux) le clic droit au déplacement de groupe.</summary>
        internal void SetGroupMove(bool value)
        {
            if (isGroupMove != value)
            {
                isGroupMove = value;
                areaDirty = true;
            }
        }

        // Déplacement permis pendant le choix d'un allié (Soins) : zone bleue seulement, réglé par la compétence.
        private bool skillMoveAllowed;
        private bool IsSkillMove => skillMoveAllowed && modeState != null && modeState.Current == TacticalMode.SkillTarget;

        /// <summary>Autorise (ou non) un déplacement dans la zone bleue pendant le choix d'un allié (Soins).</summary>
        public void SetSkillMoveAllowed(bool allowed)
        {
            if (skillMoveAllowed != allowed)
            {
                skillMoveAllowed = allowed;
                areaDirty = true;
            }
        }

        /// <summary>Vrai pendant qu'un soldat de l'escouade se déplace.</summary>
        public bool IsAnyUnitMoving
        {
            get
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
        }

        bool ITurnEndBlocker.IsBlockingTurnEnd => IsAnyUnitMoving;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GridManager grid, TurnManager turns, Camera cameraForPointer, LayerMask ground)
        {
            gridManager = grid;
            turnManager = turns;
            pointerCamera = cameraForPointer;
            groundLayers = ground;
        }

        private void Awake()
        {
            selection = GetComponent<UnitSelectionController>();
            modeState = GetComponent<TacticalModeState>(); // optionnel : sans lui, toujours en mode déplacement

            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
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
            if (modeState != null)
            {
                modeState.ModeChanged += OnModeChanged;
            }
            if (turnManager != null)
            {
                turnManager.RegisterBlocker(this);
                turnManager.PhaseChanged += OnPhaseChanged;
            }
            if (gridManager != null)
            {
                gridManager.BurningChanged += OnBurningChanged; // étape 124
            }
        }

        private void OnDisable()
        {
            selection.SelectionChanged -= OnSelectionChanged;
            if (modeState != null)
            {
                modeState.ModeChanged -= OnModeChanged;
            }
            if (turnManager != null)
            {
                turnManager.UnregisterBlocker(this);
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
            if (gridManager != null)
            {
                gridManager.BurningChanged -= OnBurningChanged;
            }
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
                if (unit.TryGetComponent(out UnitActionPoints points))
                {
                    actionPoints.Add(points);
                    points.Changed += OnActionPointsChanged;
                }
                if (unit.TryGetComponent(out Combat.UnitSuppression suppression))
                {
                    suppressions.Add(suppression);
                    suppression.Changed += OnSuppressionChanged;
                }
                unit.CarryChanged += OnCarryChanged; // étape 45 : un porteur avance moins loin
            }
            areaDirty = true;
        }

        private void OnDestroy()
        {
            foreach (Unit unit in selection.Units)
            {
                if (unit != null)
                {
                    unit.CarryChanged -= OnCarryChanged;
                }
            }
            foreach (UnitMovement movement in movements)
            {
                if (movement != null)
                {
                    movement.MovementFinished -= OnMovementFinished;
                }
            }
            foreach (UnitActionPoints points in actionPoints)
            {
                if (points != null)
                {
                    points.Changed -= OnActionPointsChanged;
                }
            }
            foreach (Combat.UnitSuppression suppression in suppressions)
            {
                if (suppression != null)
                {
                    suppression.Changed -= OnSuppressionChanged;
                }
            }
        }

        private void Update()
        {
            if (areaDirty && !IsAnyUnitMoving)
            {
                RefreshArea();
            }

            if (!hasArea)
            {
                return;
            }

            UpdateHoveredCell();

            // Un clic droit sur l'interface ne doit pas déplacer le soldat situé "derrière".
            // Si le mode vient de changer (ex. clic droit qui annule la visée), ce clic a déjà servi.
            bool modeJustChanged = modeState != null && modeState.ChangedThisFrame;
            if (moveOrderAction.WasPressedThisFrame() && !modeJustChanged && !UiPointerGuard.IsPointerOverUi())
            {
                if (waypointAction != null && waypointAction.IsPressed())
                {
                    ToggleWaypoint();
                }
                else
                {
                    TryOrderMove();
                }
            }
            else if (!route.IsEmpty && !UiEscape.ConsumedThisFrame && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                UiEscape.Consume();
                route.Clear();
                ComputeArea(selection.SelectedUnit);
            }
        }

        /// <summary>
        /// Pose un point de passage sur la case survolée, ou retire le dernier s'il est déjà là. La zone accessible repart alors de ce point,
        /// avec les pas qui restent.
        /// </summary>
        private void ToggleWaypoint()
        {
            if (!hasHoveredCell || IsAnyUnitMoving)
            {
                return;
            }
            bool changed = !route.IsEmpty && route.End == hoveredCell ? route.RemoveLast() : route.TryAdd(area, hoveredCell);
            if (changed)
            {
                ComputeArea(selection.SelectedUnit);
            }
        }

        private void OnSelectionChanged(Unit unit)
        {
            areaDirty = true;
        }

        private void OnModeChanged(TacticalMode mode)
        {
            areaDirty = true;
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            areaDirty = true;
        }

        private void OnBurningChanged()
        {
            areaDirty = true;
        }

        private void OnMovementFinished(UnitMovement movement)
        {
            areaDirty = true;
        }

        private void OnCarryChanged(Unit unit)
        {
            areaDirty = true;
        }

        private void OnSuppressionChanged(Combat.UnitSuppression suppression)
        {
            areaDirty = true;
        }

        private void OnActionPointsChanged(UnitActionPoints points)
        {
            // Seuls les points du soldat sélectionné changent la zone affichée.
            if (points.Unit == selection.SelectedUnit)
            {
                areaDirty = true;
            }
        }

        /// <summary>Recalcule la zone accessible du soldat sélectionné, selon ses points restants.</summary>
        private void RefreshArea()
        {
            Unit unit = selection.SelectedUnit;
            TacticalGrid grid = Grid;

            // Le soldat se place sur la grille dans son Start : on réessaiera à l'image suivante.
            if (unit == null || grid == null || !unit.IsPlacedOnGrid)
            {
                if (unit == null)
                {
                    areaDirty = false;
                }
                HideArea();
                return;
            }

            areaDirty = false;

            // Pendant la phase ennemie ou en mode visée, pas de zone de déplacement.
            // Assaut éclair : zone bleue seulement (une action de déplacement).
            bool canGiveOrders = (turnManager == null || turnManager.IsPlayerTurn)
                && (modeState == null || modeState.Current == TacticalMode.Move || IsAssaultMove || IsSkillMove);
            canGiveOrders &= !isGroupMove;
            // Étape 42 : un soldat sous suppression (garde d'élite) ne peut pas se déplacer, comme un garde.
            canGiveOrders &= Combat.UnitSuppression.GetPenalty(unit) <= 0;
            movementActions = canGiveOrders ? (IsAssaultMove || IsSkillMove ? 1 : GetAvailableMovementActions(unit)) : 0;
            if (movementActions <= 0 || !unit.TryGetComponent(out UnitMovement _))
            {
                HideArea(); // plus de points : le soldat reste sélectionnable, mais ne peut plus bouger
                return;
            }

            route.Clear(); // le soldat, ses points ou le terrain ont changé : le trajet est à refaire
            ComputeArea(unit);
        }

        /// <summary>Zone accessible depuis le soldat, ou depuis le dernier point de passage avec les pas qui restent.</summary>
        private void ComputeArea(Unit unit)
        {
            if (unit == null || Grid == null || !unit.TryGetComponent(out UnitMovement movement))
            {
                return;
            }
            pathfinder.ComputeReachableArea(Grid, route.IsEmpty ? unit.GridPosition : route.End, movement.MovementRange, movementActions, area,
                unit.IsVehicle, route.Steps); // étape 106 : pas d'échelle pour un véhicule
            hoverDirty = true; // l'aperçu est à refaire, même si la souris n'a pas bougé
            hasArea = true;
            hasHoveredCell = false;
            ClearPreview();
            AreaChanged?.Invoke();
        }

        /// <summary>Nombre d'actions de déplacement possibles : les points restants, au plus 2.</summary>
        private static int GetAvailableMovementActions(Unit unit)
        {
            if (!unit.TryGetComponent(out UnitActionPoints points))
            {
                return 0;
            }
            return Mathf.Min(points.Current, MaxMovementActions);
        }

        private void HideArea()
        {
            if (!hasArea)
            {
                return;
            }

            hasArea = false;
            route.Clear();
            hasHoveredCell = false;
            ClearPreview();
            AreaChanged?.Invoke();
        }

        /// <summary>Met à jour l'aperçu quand la souris passe sur une autre case.</summary>
        private void UpdateHoveredCell()
        {
            // Souris sur l'interface : pas d'aperçu de trajet.
            bool hasCell = TryGetCellUnderPointer(out GridPosition cell) && !UiPointerGuard.IsPointerOverUi();
            if (!hoverDirty && hasCell == hasHoveredCell && (!hasCell || cell == hoveredCell))
            {
                return; // même case qu'à l'image précédente : rien à recalculer
            }

            hoverDirty = false;
            hasHoveredCell = hasCell;
            hoveredCell = cell;

            hasDestination = route.TryGetPath(area, hasCell ? cell : new GridPosition(-1, -1), previewPath);
            PreviewChanged?.Invoke();
        }

        private void TryOrderMove()
        {
            Unit unit = selection.SelectedUnit;
            if (unit == null || !hasDestination || previewPath.Count < 2 || IsAnyUnitMoving
                || !unit.TryGetComponent(out UnitMovement movement)
                || !unit.TryGetComponent(out UnitActionPoints points))
            {
                return;
            }

            // Coût : 1 point pour une case bleue, 2 points pour une case jaune (Assaut éclair : payé par la compétence).
            bool assault = IsAssaultMove;
            bool skillMove = IsSkillMove;
            int cost = area.GetActionCost(previewPath[previewPath.Count - 1]);
            if (!assault && !points.CanSpend(cost))
            {
                return;
            }

            // Les points ne sont dépensés que si le déplacement a bien commencé.
            if (movement.StartMove(previewPath, assault || cost >= 2))
            {
                if (assault)
                {
                    AssaultMoveStarted?.Invoke(unit);
                }
                else
                {
                    points.TrySpend(cost);
                    if (skillMove)
                    {
                        SkillMoveStarted?.Invoke(unit);
                    }
                }

                // La zone et l'aperçu disparaissent pendant le trajet ; ils reviennent à l'arrivée.
                HideArea();
                areaDirty = true;
            }
        }

        private void ClearPreview()
        {
            hasDestination = false;
            if (previewPath.Count == 0)
            {
                return;
            }

            previewPath.Clear();
            PreviewChanged?.Invoke();
        }

        /// <summary>Case désignée par la souris ; faux si elle est hors du terrain ou sur l'interface (déplacement de groupe).</summary>
        internal bool TryGetPointedCell(out GridPosition cell)
        {
            cell = default;
            return !UiPointerGuard.IsPointerOverUi() && TryGetCellUnderPointer(out cell);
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
            bool hasGround = PointerRaycast.Raycast(ray, out RaycastHit hit, maxPointerDistance, groundLayers);
            if (!isGroupMove && GridLadder.TryPick(ray, hasGround ? hit.distance : maxPointerDistance, out GridLadder ladder)
                && TryGetLadderEnd(grid, ladder, out cell))
            {
                return true;
            }
            if (!hasGround)
            {
                return false;
            }

            cell = grid.WorldToGrid(hit.point - hit.normal * SurfacePushDistance);
            return grid.IsInside(cell);
        }

        /// <summary>
        /// Clic sur une échelle (étape 77) : le soldat va à l'autre bout. En haut s'il est au sol, en bas s'il est sur ce toit.
        /// Retourne false si cette case est hors d'atteinte ce tour : on vise alors le sol, comme sans échelle.
        /// </summary>
        private bool TryGetLadderEnd(TacticalGrid grid, GridLadder ladder, out GridPosition cell)
        {
            GridPosition top = grid.WorldToGrid(ladder.TopPoint + Vector3.up * LadderProbeHeight);
            GridPosition bottom = grid.WorldToGrid(ladder.BottomPoint + Vector3.up * LadderProbeHeight);
            // Vu du toit, le haut de l'échelle est plus près que son pied ; vu du sol, c'est l'inverse.
            int toTop = area.GetDistance(top), toBottom = area.GetDistance(bottom);
            cell = toTop < 0 || (toBottom >= 0 && toTop < toBottom) ? bottom : top;
            return grid.IsInside(cell) && area.IsReachable(cell);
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
            waypointAction = map.FindAction("Waypoint");
            return true;
        }
    }
}
