using System;
using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.AI
{
    /// <summary>Où en est l'appui aérien de la mission. Les nombres sont sauvegardés : ne jamais les changer.</summary>
    public enum AirSupportPhase
    {
        Ready = 0,
        /// <summary>Bande désignée : le F-302 passera à la fin du tour.</summary>
        Called = 1,
        Done = 2
    }

    /// <summary>
    /// Appui aérien d'un F-302 (étape 140), une fois par mission, ajouté à "Squad" par MissionMapBuilder quand la base a un appareil prêt :
    /// 1. touche B (ou bouton) : une bande de 12 × 3 cases suit la souris ; B à nouveau la tourne ;
    /// 2. clic gauche : le soldat sélectionné la désigne, pour 1 point d'action. Il doit en voir le milieu ;
    /// 3. FIN DE TOUR : le F-302 mitraille la bande avant que l'ennemi ne joue. Tous ceux qui s'y trouvent sont touchés, les nôtres aussi ;
    ///    un toit protège.
    /// Échap ou clic droit : abandon, sans rien dépenser. La bande et les missions possibles sont dans AirSupportRules, l'image dans GliderView.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelectionController), typeof(TacticalModeState))]
    public sealed class AirSupportController : MonoBehaviour
    {
        private const string LogPrefix = "[AirSupportController] ";
        private const string ActionMapName = "Tactical";
        private const float MaxPointerDistance = 200f;

        private readonly HashSet<Vector2Int> zone = new HashSet<Vector2Int>();
        private List<Vector2Int> zoneCells = new List<Vector2Int>();
        private readonly List<GridPosition> targetedCells = new List<GridPosition>();
        private GridManager gridManager;
        private TurnManager turnManager;
        private GrenadeThrower explosives;
        private GliderView view;
        private int damage;
        private LayerMask groundLayers;
        private LayerMask sightBlockingLayers;
        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private CameraController cameraController;
        private Camera pointerCamera;
        private InputAction supportAction;
        private InputAction cancelAction;
        private InputAction selectAction;
        private InputAction moveOrderAction;
        private InputAction pointerPositionAction;
        private Unit caller;
        private GridPosition center;
        private bool hasCenter;
        private bool isAlongX = true;

        /// <summary>L'état, la visée ou la bande ont changé (bouton, texte d'aide).</summary>
        public event Action Changed;

        /// <summary>La bande vient d'être désignée (vrai), ou le F-302 ouvre le feu (faux).</summary>
        public event Action<bool> Announced;

        /// <summary>Un tir touche le sol à cet endroit.</summary>
        public event Action<Vector3> ShotLanded;

        public AirSupportPhase Phase { get; private set; }
        public bool IsAiming { get; private set; }

        /// <summary>Bande visée ou désignée.</summary>
        public RectInt Strip { get; private set; }

        /// <summary>Vrai si le soldat voit le milieu de la bande visée : le clic la désignera.</summary>
        public bool IsTargetSeen { get; private set; }

        /// <summary>Vrai si la souris a déjà désigné un endroit.</summary>
        public bool HasTarget => hasCenter;

        /// <summary>Vrai une fois le F-302 demandé : il part en révision au retour.</summary>
        public bool IsUsed => Phase != AirSupportPhase.Ready;

        /// <summary>Ennemis en vue et soldats qui se trouvent dans la bande en ce moment.</summary>
        public int EnemiesInZone { get; private set; }
        public int SoldiersInZone { get; private set; }

        private TacticalGrid Grid => gridManager != null ? gridManager.Grid : null;

        public static AirSupportController Create(GameObject squad, GridManager grid, TurnManager turns, GrenadeThrower thrower, GliderView model, int passDamage)
        {
            var support = squad.AddComponent<AirSupportController>();
            support.gridManager = grid;
            support.turnManager = turns;
            support.explosives = thrower;
            support.view = model != null ? GliderView.CreateFriendly(model) : null;
            support.damage = passDamage;
            turns.PhaseChanged += support.OnPhaseChanged;
            return support;
        }

        /// <summary>Vrai si le soldat sélectionné peut demander l'appui maintenant.</summary>
        public bool CanCall
        {
            get
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                return Phase == AirSupportPhase.Ready && !IsAiming && turnManager.IsPlayerTurn && modeState.Current == TacticalMode.Move
                    && TargetFinder.IsInPlay(unit) && !unit.IsCarrying && unit.TryGetComponent(out UnitActionPoints points)
                    && points.CanSpend(AirSupportRules.ActionCost) && !IsAnyoneMoving();
            }
        }

        public bool TryStartAiming()
        {
            if (!CanCall || Grid == null)
            {
                return false;
            }
            IsAiming = true;
            hasCenter = false;
            IsTargetSeen = false;
            modeState.SetMode(TacticalMode.AirSupport);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Tourne la bande d'un quart de tour.</summary>
        public void Rotate()
        {
            isAlongX = !isAlongX;
            if (IsAiming && hasCenter)
            {
                AimAt(center);
            }
        }

        public void StopAiming()
        {
            if (!IsAiming)
            {
                return;
            }
            IsAiming = false;
            if (Phase != AirSupportPhase.Called)
            {
                ClearZone();
            }
            modeState.SetMode(TacticalMode.Move);
            Changed?.Invoke();
        }

        /// <summary>Cases que les tirs atteindront, sans celles qu'un toit protège.</summary>
        public IReadOnlyList<GridPosition> TargetedCells => targetedCells;

        /// <summary>Montre la bande autour de cette case.</summary>
        internal void AimAt(GridPosition cell)
        {
            TacticalGrid grid = Grid;
            Unit unit = selection.SelectedUnit;
            if (!IsAiming || grid == null || unit == null)
            {
                return;
            }
            center = cell;
            hasCenter = true;
            IsTargetSeen = TargetFinder.CanSeeFrom(grid, unit.GridPosition, cell, AirSupportRules.DesignationRange, sightBlockingLayers);
            Mark(AirSupportRules.GetStrip(cell, isAlongX, grid.Width, grid.Depth));
            CountVictims();
            Changed?.Invoke();
        }

        /// <summary>Le soldat sélectionné désigne la bande visée : 1 point d'action, et le F-302 est en route.</summary>
        internal bool TryConfirm()
        {
            Unit unit = selection.SelectedUnit;
            if (!IsAiming || !hasCenter || !IsTargetSeen || zone.Count == 0 || unit == null
                || !unit.TryGetComponent(out UnitActionPoints points) || !points.TrySpend(AirSupportRules.ActionCost))
            {
                return false;
            }
            caller = unit;
            Phase = AirSupportPhase.Called;
            StopAiming();
            Debug.Log(LogPrefix + $"{unit.DisplayName} désigne la bande {Strip} : {EnemiesInZone} ennemi(s) en vue, {SoldiersInZone} soldat(s).", this);
            Announced?.Invoke(true);
            return true;
        }

        /// <summary>Début de la phase ennemie : le F-302 passe, s'il a été demandé. À utiliser avec « yield return ».</summary>
        public IEnumerator PlayPhaseStart(EnemyBehaviorData behavior)
        {
            TacticalGrid grid = Grid;
            if (Phase != AirSupportPhase.Called || grid == null)
            {
                yield break;
            }
            Phase = AirSupportPhase.Done;
            cameraController?.FocusOn(GliderController.GetCenter(grid, Strip));
            Announced?.Invoke(false);
            yield return new WaitForSeconds(behavior.DelayAfterFocus);
            var impacts = new List<Vector3>();
            for (int shot = 0; shot < GliderRules.ShotCount; shot++)
            {
                impacts.Add(GliderController.GetCenter(grid, GliderRules.GetShot(Strip, shot)));
            }
            if (view != null)
            {
                yield return view.PlayPass(impacts, _ => false, Hit, null);
            }
            else
            {
                for (int shot = 0; shot < impacts.Count; shot++)
                {
                    Hit(shot, impacts[shot]);
                }
            }
            ClearZone();
            Changed?.Invoke();
            yield return new WaitForSeconds(behavior.DelayAfterShot);
        }

        internal AirSupportSnapshot Capture()
        {
            return new AirSupportSnapshot { phase = Phase, strip = Strip, caller = caller != null ? caller.name : string.Empty };
        }

        internal void RestoreState(AirSupportSnapshot saved, Func<string, Unit> findUnit)
        {
            if (saved == null)
            {
                return;
            }
            Phase = saved.phase;
            caller = findUnit(saved.caller);
            if (Phase == AirSupportPhase.Called)
            {
                Mark(saved.strip);
            }
            Changed?.Invoke();
        }

        private void Hit(int shot, Vector3 position)
        {
            RectInt square = GliderRules.GetShot(Strip, shot);
            ShotLanded?.Invoke(position);
            bool isExposed = false;
            foreach (Vector2Int cell in square.allPositionsWithin)
            {
                isExposed |= zone.Contains(cell);
            }
            if (isExposed && explosives != null) // sinon, le tir s'écrase sur un toit
            {
                explosives.Strafe(new GridPosition(square.xMin + 1, square.yMin + 1), damage, 1,
                    cell => zone.Contains(new Vector2Int(cell.X, cell.Z)), source: caller);
            }
        }

        private void Mark(RectInt strip)
        {
            TacticalGrid grid = Grid;
            Strip = strip;
            zoneCells = GliderRules.GetZone(strip, grid, (x, z) => GliderController.IsCovered(grid, x, z));
            zone.Clear();
            zone.UnionWith(zoneCells);
            targetedCells.Clear();
            foreach (Vector2Int column in zoneCells)
            {
                targetedCells.Add(new GridPosition(column.x, column.y));
            }
            view?.ShowZone(grid, zoneCells);
        }

        private void ClearZone()
        {
            zone.Clear();
            zoneCells.Clear();
            targetedCells.Clear();
            hasCenter = false;
            view?.HideZone();
        }

        private void CountVictims()
        {
            EnemiesInZone = 0;
            SoldiersInZone = 0;
            foreach (Vector2Int column in zoneCells)
            {
                if (Grid.TryGetCell(new GridPosition(column.x, column.y), out GridCell cell) && cell.Occupant is Unit unit && TargetFinder.IsInPlay(unit))
                {
                    if (unit.Team == UnitTeam.Player)
                    {
                        SoldiersInZone++;
                    }
                    else if (UnitVisibility.IsVisibleToPlayer(unit)) // brouillard de guerre : les gardes cachés ne sont pas annoncés
                    {
                        EnemiesInZone++;
                    }
                }
            }
        }

        private void Awake()
        {
            selection = GetComponent<UnitSelectionController>();
            modeState = GetComponent<TacticalModeState>();
            cameraController = FindAnyObjectByType<CameraController>();
            groundLayers = LayerMask.GetMask("Ground");
            sightBlockingLayers = LayerMask.GetMask("Ground", "Obstacle");
            selection.SelectionChanged += OnSelectionChanged;
            InputActionMap map = InputSystem.actions != null ? InputSystem.actions.FindActionMap(ActionMapName) : null;
            supportAction = map?.FindAction("AirSupport");
            cancelAction = map?.FindAction("Cancel");
            selectAction = map?.FindAction("Select");
            moveOrderAction = map?.FindAction("MoveOrder");
            pointerPositionAction = map?.FindAction("PointerPosition");
            if (supportAction == null || cancelAction == null || selectAction == null || moveOrderAction == null || pointerPositionAction == null)
            {
                Debug.LogError(LogPrefix + $"Il manque une action dans la carte \"{ActionMapName}\" : la touche de l'appui aérien ne marchera pas.", this);
                enabled = false;
            }
        }

        private void OnDestroy()
        {
            if (selection != null)
            {
                selection.SelectionChanged -= OnSelectionChanged;
            }
            if (turnManager != null)
            {
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
        }

        private void OnSelectionChanged(Unit unit) => StopAiming();

        private void OnPhaseChanged(TurnPhase phase) => StopAiming();

        private void Update()
        {
            bool isPressed = supportAction.WasPressedThisFrame() && !modeState.ChangedThisFrame;
            if (!IsAiming)
            {
                if (isPressed)
                {
                    TryStartAiming();
                }
                return;
            }
            bool isPointerOverUi = UiPointerGuard.IsPointerOverUi();
            if (!TargetFinder.IsInPlay(selection.SelectedUnit) || cancelAction.WasPressedThisFrame()
                || (moveOrderAction.WasPressedThisFrame() && !isPointerOverUi))
            {
                UiEscape.Consume(); // Échap a servi : le menu pause ne s'ouvre pas
                StopAiming();
                return;
            }
            if (isPressed)
            {
                Rotate();
            }
            if (isPointerOverUi)
            {
                return;
            }
            UpdateTargetFromPointer();
            if (selectAction.WasPressedThisFrame() && !modeState.ChangedThisFrame)
            {
                TryConfirm();
            }
        }

        private void UpdateTargetFromPointer()
        {
            if (pointerCamera == null)
            {
                pointerCamera = Camera.main;
            }
            if (pointerCamera == null || Grid == null
                || !PointerRaycast.Raycast(pointerCamera.ScreenPointToRay(pointerPositionAction.ReadValue<Vector2>()), out RaycastHit hit, MaxPointerDistance, groundLayers))
            {
                return; // souris hors du terrain : on garde la bande précédente
            }
            GridPosition cell = Grid.WorldToGrid(hit.point);
            if (Grid.IsInside(cell) && (!hasCenter || cell != center))
            {
                AimAt(cell);
            }
        }

        private bool IsAnyoneMoving()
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
    }
}
