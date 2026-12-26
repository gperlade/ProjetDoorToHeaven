using System;
using System.Collections.Generic;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Visée de la grenade, placée sur "Squad". Déroulé (GameDesign, section « Arsenal ») :
    /// 1. Touche 5 (ou bouton "Grenade") : la zone d'explosion suit la souris ; les personnages qui seront touchés
    ///    et les rochers qui seront détruits sont signalés.
    /// 2. Clic gauche sur une case visible à portée : lancer (GrenadeThrower), 1 point d'action et la grenade dépensés.
    /// 3. Échap, clic droit ou touche 5 : abandon, sans rien dépenser.
    /// Les affichages (zone, marqueurs, panneau) écoutent les événements de ce script.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelectionController), typeof(TacticalModeState), typeof(GrenadeThrower))]
    public sealed class GrenadeController : MonoBehaviour
    {
        private const string LogPrefix = "[GrenadeController] ";
        private const string ActionMapName = "Tactical";

        [Tooltip("Grille de la scène. Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;
        [Tooltip("Gestionnaire des tours. Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Caméra utilisée pour savoir où pointe la souris. Si vide, la caméra principale.")]
        [SerializeField] private Camera pointerCamera;
        [Tooltip("Calques du sol (relief) visés par la souris.")]
        [SerializeField] private LayerMask groundLayers;
        [Tooltip("Calques qui arrêtent la ligne de vue : relief et obstacles.")]
        [SerializeField] private LayerMask sightBlockingLayers;
        [SerializeField, Min(1f)] private float maxPointerDistance = 200f;

        private readonly List<GridPosition> blastCells = new List<GridPosition>();
        private readonly List<Unit> previewUnits = new List<Unit>();
        private readonly List<DestructibleCover> previewCovers = new List<DestructibleCover>();
        private readonly List<Unit> protectedUnits = new List<Unit>();

        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private GrenadeThrower thrower;
        private InputAction grenadeAction;
        private InputAction cancelAction;
        private InputAction selectAction;
        private InputAction moveOrderAction;
        private InputAction pointerPositionAction;

        /// <summary>Prévient que la visée de la grenade commence.</summary>
        public event Action ChoiceStarted;

        /// <summary>Prévient que la visée se termine (grenade lancée ou abandon).</summary>
        public event Action ChoiceEnded;

        /// <summary>Prévient que la case visée a changé (zone, personnages et rochers signalés à jour).</summary>
        public event Action PreviewChanged;

        public bool IsChoosing { get; private set; }

        /// <summary>Soldat qui lance (null hors visée).</summary>
        public Unit Thrower { get; private set; }

        /// <summary>Objet du lanceur, ou celui du soldat sélectionné hors visée (jamais null).</summary>
        public GrenadeData Item
        {
            get
            {
                Unit unit = Thrower != null ? Thrower : selection != null ? selection.SelectedUnit : null;
                return unit != null && unit.TryGetComponent(out UnitGrenades grenades) ? grenades.Data : GrenadeData.Default;
            }
        }

        /// <summary>Vrai si la souris vise une case de la grille.</summary>
        public bool HasTarget { get; private set; }

        public GridPosition TargetCell { get; private set; }

        /// <summary>Lancer possible sur la case visée, ou raison du refus.</summary>
        public GrenadeTargetStatus TargetStatus { get; private set; } = GrenadeTargetStatus.NoGround;

        /// <summary>Cases de la zone d'explosion autour de la case visée.</summary>
        public IReadOnlyList<GridPosition> BlastCells => blastCells;

        /// <summary>Personnages qui seraient touchés (vide si le lancer est impossible).</summary>
        public IReadOnlyList<Unit> PreviewUnits => previewUnits;

        /// <summary>Personnages qui se trouveraient dans la fumée (étape 90 ; vide pour les autres objets).</summary>
        public IReadOnlyList<Unit> ProtectedUnits => protectedUnits;

        /// <summary>Rochers qui seraient détruits (vide si le lancer est impossible).</summary>
        public IReadOnlyList<DestructibleCover> PreviewCovers => previewCovers;

        /// <summary>Grille de la scène (null avant le scan).</summary>
        public TacticalGrid Grid => gridManager != null ? gridManager.Grid : null;

        /// <summary>
        /// Vrai si le soldat sélectionné peut viser avec une grenade : tour du joueur, mode déplacement,
        /// au moins 1 point d'action, une grenade, aucune grenade en vol, et aucun soldat en train de se déplacer.
        /// </summary>
        public bool CanStartGrenade
        {
            get
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                return !IsChoosing
                    && (turnManager == null || turnManager.IsPlayerTurn)
                    && modeState.Current == TacticalMode.Move
                    && unit != null && unit.Team == UnitTeam.Player && unit.IsPlacedOnGrid && !unit.IsCarrying
                    && thrower.CanThrow(unit)
                    && !(Item.IsWorn && UnitVeil.IsVeiled(unit)) // étape 118 : déjà voilé
                    && (Item.Deploys != FieldDeviceKind.Medkit || Patient != null) // étape 120 : personne à soigner
                    && !IsAnySquadMemberMoving();
            }
        }

        /// <summary>Soldat que la trousse de secours du soldat sélectionné soignerait (étape 120) ; null avec un autre objet, ou sans blessé à côté.</summary>
        public Unit Patient
        {
            get
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                return unit != null && Item.Deploys == FieldDeviceKind.Medkit ? MedkitRules.FindPatient(selection.Units, unit) : null;
            }
        }

        /// <summary>Grenades restantes du soldat sélectionné (0 s'il n'en a pas).</summary>
        public int SelectedUnitGrenades
        {
            get
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                return unit != null && unit.TryGetComponent(out UnitGrenades grenades) ? grenades.Remaining : 0;
            }
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GridManager grid, TurnManager turns, Camera cameraForPointer, LayerMask ground, LayerMask sightBlockers)
        {
            gridManager = grid;
            turnManager = turns;
            pointerCamera = cameraForPointer;
            groundLayers = ground;
            sightBlockingLayers = sightBlockers;
        }

        /// <summary>
        /// Commence la visée avec le soldat sélectionné. Retourne false si c'est impossible. Un voile (étape 118) s'allume tout de suite et
        /// une trousse de secours (étape 120) soigne tout de suite : il n'y a rien à viser.
        /// </summary>
        public bool TryStartGrenade()
        {
            if (!CanStartGrenade || Grid == null)
            {
                return false;
            }

            if (Item.IsWorn)
            {
                return thrower.TryRaiseVeil(selection.SelectedUnit);
            }
            if (Item.Deploys == FieldDeviceKind.Medkit)
            {
                return thrower.TryTreat(selection.SelectedUnit, Patient);
            }

            Thrower = selection.SelectedUnit;
            HasTarget = false;
            ClearPreview();
            IsChoosing = true;
            modeState.SetMode(TacticalMode.Grenade);
            ChoiceStarted?.Invoke();
            return true;
        }

        /// <summary>Abandonne la visée sans rien dépenser.</summary>
        public void CancelGrenade()
        {
            StopChoosing();
        }

        private void Awake()
        {
            selection = GetComponent<UnitSelectionController>();
            modeState = GetComponent<TacticalModeState>();
            thrower = GetComponent<GrenadeThrower>();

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
            grenadeAction?.actionMap.Enable();
            selection.SelectionChanged += OnSelectionChanged;
            if (turnManager != null)
            {
                turnManager.PhaseChanged += OnPhaseChanged;
            }
            if (gridManager != null)
            {
                gridManager.CellChanged += OnCellChanged;
            }
        }

        private static bool IsHiddenFromPlayer(Unit unit)
        {
            return !UnitVisibility.IsVisibleToPlayer(unit);
        }

        private void OnDisable()
        {
            selection.SelectionChanged -= OnSelectionChanged;
            if (turnManager != null)
            {
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
            if (gridManager != null)
            {
                gridManager.CellChanged -= OnCellChanged;
            }
            StopChoosing();
        }

        private void Update()
        {
            if (!IsChoosing)
            {
                // Si le mode vient de changer (vigilance annulée par une autre touche, par exemple), la touche a déjà servi.
                if (grenadeAction.WasPressedThisFrame() && !modeState.ChangedThisFrame)
                {
                    if (!TryStartGrenade() && selection.SelectedUnit != null && SelectedUnitGrenades == 0)
                    {
                        Debug.Log(LogPrefix + $"{selection.SelectedUnit.DisplayName} n'a plus de grenade.", this);
                    }
                }
                return;
            }

            if (Thrower == null || !TargetFinder.IsInPlay(Thrower))
            {
                StopChoosing();
                return;
            }

            bool pointerOverUi = UiPointerGuard.IsPointerOverUi();
            if (cancelAction.WasPressedThisFrame()
                || (grenadeAction.WasPressedThisFrame() && !modeState.ChangedThisFrame)
                || (moveOrderAction.WasPressedThisFrame() && !pointerOverUi))
            {
                UiEscape.Consume(); // Échap a servi : le menu pause ne s'ouvre pas
                StopChoosing();
                return;
            }

            if (!pointerOverUi)
            {
                UpdateTargetFromPointer();
            }

            if (selectAction.WasPressedThisFrame() && !pointerOverUi && !modeState.ChangedThisFrame)
            {
                ConfirmThrow();
            }
        }

        private void OnSelectionChanged(Unit unit)
        {
            StopChoosing();
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            StopChoosing();
        }

        private void OnCellChanged(GridPosition cell)
        {
            if (IsChoosing && HasTarget)
            {
                RefreshPreview();
            }
        }

        /// <summary>Case du sol visée par la souris ; l'aperçu n'est recalculé que si elle change.</summary>
        private void UpdateTargetFromPointer()
        {
            if (pointerCamera == null || Grid == null)
            {
                return;
            }

            Ray ray = pointerCamera.ScreenPointToRay(pointerPositionAction.ReadValue<Vector2>());
            if (!PointerRaycast.Raycast(ray, out RaycastHit hit, maxPointerDistance, groundLayers))
            {
                return; // souris hors du terrain : on garde la case précédente
            }

            GridPosition cell = Grid.WorldToGrid(hit.point);
            if (!Grid.IsInside(cell) || (HasTarget && cell == TargetCell))
            {
                return;
            }

            TargetCell = cell;
            HasTarget = true;
            RefreshPreview();
        }

        private void RefreshPreview()
        {
            TacticalGrid grid = Grid;
            GrenadeData data = Thrower.GetComponent<UnitGrenades>().Data;
            TargetStatus = GrenadeRules.CheckTarget(grid, Thrower.GridPosition, TargetCell, data, sightBlockingLayers);
            GrenadeRules.GetBlastCells(grid, TargetCell, data.BlastRadius, blastCells);

            protectedUnits.Clear();
            if (TargetStatus == GrenadeTargetStatus.Valid && data.IsDevice)
            {
                previewUnits.Clear(); // étape 90 : personne n'est touché
                previewCovers.Clear();
                if (data.Deploys == FieldDeviceKind.Smoke)
                {
                    thrower.CollectVictims(TargetCell, data.BlastRadius, protectedUnits);
                    protectedUnits.RemoveAll(IsHiddenFromPlayer);
                }
            }
            else if (TargetStatus == GrenadeTargetStatus.Valid)
            {
                previewUnits.Clear();
                previewCovers.Clear();
                if (data.DestroysCovers || data.LeavesFire)
                {
                    // Fûts compris (étape 69) ; le feu ne détruit qu'eux (étape 124).
                    thrower.PreviewChain(TargetCell, data.BlastRadius, data.Damage, blastCells, previewUnits, previewCovers, !data.DestroysCovers);
                }
                else
                {
                    thrower.CollectVictims(TargetCell, data.BlastRadius, previewUnits);
                }
                previewUnits.RemoveAll(IsHiddenFromPlayer); // brouillard de guerre : les gardes cachés ne sont pas annoncés
            }
            else
            {
                previewUnits.Clear();
                previewCovers.Clear();
            }
            PreviewChanged?.Invoke();
        }

        private void ConfirmThrow()
        {
            if (!HasTarget || TargetStatus != GrenadeTargetStatus.Valid)
            {
                if (HasTarget)
                {
                    Debug.Log(LogPrefix + $"Lancer impossible en {TargetCell} : {GrenadeRules.Describe(TargetStatus)}.", this);
                }
                return;
            }

            Unit soldier = Thrower;
            GridPosition target = TargetCell;
            StopChoosing();
            thrower.StartThrow(soldier, target);
        }

        private void StopChoosing()
        {
            if (!IsChoosing)
            {
                return;
            }

            IsChoosing = false;
            Thrower = null;
            HasTarget = false;
            ClearPreview();
            modeState.SetMode(TacticalMode.Move);
            ChoiceEnded?.Invoke();
        }

        private void ClearPreview()
        {
            TargetStatus = GrenadeTargetStatus.NoGround;
            blastCells.Clear();
            previewUnits.Clear();
            previewCovers.Clear();
            protectedUnits.Clear();
        }

        private bool IsAnySquadMemberMoving()
        {
            IReadOnlyList<Unit> squad = selection.Units;
            for (int i = 0; i < squad.Count; i++)
            {
                if (squad[i] != null && squad[i].TryGetComponent(out UnitMovement movement) && movement.IsMoving)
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

            grenadeAction = map.FindAction("Grenade", true);
            cancelAction = map.FindAction("Cancel", true);
            selectAction = map.FindAction("Select", true);
            moveOrderAction = map.FindAction("MoveOrder", true);
            pointerPositionAction = map.FindAction("PointerPosition", true);
            return true;
        }
    }
}
