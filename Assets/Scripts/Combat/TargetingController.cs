using System;
using System.Collections.Generic;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Mode visée, placé sur "Squad". Déroulé (GameDesign, section « Combat ») :
    /// 1. Touche 1 (ou bouton "Tirer") : mode visée. Les ennemis visibles et à portée deviennent des cibles.
    /// 2. Clic sur une cible : elle est choisie, la prévision du tir (ShotPrediction) est calculée.
    /// 3. Nouveau clic sur la cible, ou Entrée : tir confirmé (ShotConfirmed). Échap, clic droit ou touche 1 : annulation.
    ///
    /// Livraison 9b : la confirmation est seulement annoncée ; le tir lui-même arrive à la livraison 9c.
    /// Les affichages (marqueurs de cibles, panneau de visée) écoutent les événements de ce script.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelectionController), typeof(TacticalModeState))]
    public sealed class TargetingController : MonoBehaviour
    {
        private const string LogPrefix = "[TargetingController] ";
        private const string ActionMapName = "Tactical";

        [Tooltip("Grille de la scène. Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;
        [Tooltip("Gestionnaire des tours. Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Caméra utilisée pour savoir quel ennemi est sous la souris. Si vide, la caméra principale.")]
        [SerializeField] private Camera pointerCamera;
        [Tooltip("Calques des personnages cliquables.")]
        [SerializeField] private LayerMask unitLayers;
        [Tooltip("Calques qui arrêtent la ligne de vue : relief et obstacles.")]
        [SerializeField] private LayerMask sightBlockingLayers;
        [SerializeField, Min(1f)] private float maxPointerDistance = 200f;

        private readonly List<Unit> enemies = new List<Unit>();
        private readonly List<Unit> visibleTargets = new List<Unit>();
        private readonly ShotPrediction prediction = new ShotPrediction();

        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private InputAction aimModeAction;
        private InputAction cancelAction;
        private InputAction confirmAction;
        private InputAction selectAction;
        private InputAction moveOrderAction;
        private InputAction pointerPositionAction;

        /// <summary>Prévient que le mode visée commence (les cibles visibles sont prêtes).</summary>
        public event Action AimStarted;

        /// <summary>Prévient que le mode visée se termine (annulation ou tir confirmé).</summary>
        public event Action AimEnded;

        /// <summary>Prévient que la cible choisie a changé (Prediction est à jour).</summary>
        public event Action TargetChanged;

        /// <summary>Prévient qu'un tir est confirmé. Il est résolu par ShotController (tirage, dégâts).</summary>
        public event Action<ShotPrediction> ShotConfirmed;

        public bool IsAiming { get; private set; }
        public Unit Shooter { get; private set; }
        public Unit CurrentTarget { get; private set; }

        /// <summary>Ennemis visibles et à portée du tireur (vide hors du mode visée).</summary>
        public IReadOnlyList<Unit> VisibleTargets => visibleTargets;

        /// <summary>Prévision du tir sur la cible choisie, ou null si aucune cible n'est choisie.</summary>
        public ShotPrediction Prediction => CurrentTarget != null ? prediction : null;

        /// <summary>Portée de l'arme du tireur, en cases (0 hors du mode visée).</summary>
        public float WeaponRange { get; private set; }

        /// <summary>
        /// Vrai si le soldat sélectionné peut passer en mode visée : tour du joueur, mode déplacement,
        /// au moins 1 point d'action, une arme, et aucun soldat en train de se déplacer.
        /// </summary>
        public bool CanStartAiming
        {
            get
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                return !IsAiming
                    && (turnManager == null || turnManager.IsPlayerTurn)
                    && modeState.Current == TacticalMode.Move
                    && unit != null && unit.Team == UnitTeam.Player && unit.IsPlacedOnGrid
                    && unit.TryGetComponent(out Combatant combatant) && combatant.Weapon != null
                    && unit.TryGetComponent(out UnitActionPoints points) && points.CanSpend(1)
                    && !IsAnySquadMemberMoving();
            }
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GridManager grid, TurnManager turns, Camera cameraForPointer, LayerMask clickableUnits, LayerMask sightBlockers)
        {
            gridManager = grid;
            turnManager = turns;
            pointerCamera = cameraForPointer;
            unitLayers = clickableUnits;
            sightBlockingLayers = sightBlockers;
        }

        /// <summary>Passe en mode visée avec le soldat sélectionné. Retourne false si c'est impossible.</summary>
        public bool TryStartAiming()
        {
            if (!CanStartAiming || gridManager == null || gridManager.Grid == null)
            {
                return false;
            }

            Shooter = selection.SelectedUnit;
            Combatant combatant = Shooter.GetComponent<Combatant>();
            WeaponRange = combatant.Weapon.Range;
            CurrentTarget = null;
            FindVisibleTargets(combatant.Weapon.Range);

            IsAiming = true;
            modeState.SetMode(TacticalMode.Aim);
            AimStarted?.Invoke();
            return true;
        }

        /// <summary>Quitte le mode visée sans tirer.</summary>
        public void CancelAiming()
        {
            StopAiming();
        }

        private void Awake()
        {
            selection = GetComponent<UnitSelectionController>();
            modeState = GetComponent<TacticalModeState>();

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
            aimModeAction?.actionMap.Enable();
            selection.SelectionChanged += OnSelectionChanged;
            if (turnManager != null)
            {
                turnManager.PhaseChanged += OnPhaseChanged;
            }
        }

        private void OnDisable()
        {
            selection.SelectionChanged -= OnSelectionChanged;
            if (turnManager != null)
            {
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
            StopAiming();
        }

        private void Start()
        {
            // Tous les personnages du camp ennemi présents dans la scène.
            foreach (Unit unit in FindObjectsByType<Unit>())
            {
                if (unit.Team == UnitTeam.Enemy)
                {
                    enemies.Add(unit);
                }
            }
        }

        private void Update()
        {
            if (!IsAiming)
            {
                if (aimModeAction.WasPressedThisFrame())
                {
                    TryStartAiming();
                }
                return;
            }

            bool pointerOverUi = UiPointerGuard.IsPointerOverUi();

            if (cancelAction.WasPressedThisFrame() || aimModeAction.WasPressedThisFrame()
                || (moveOrderAction.WasPressedThisFrame() && !pointerOverUi))
            {
                StopAiming();
                return;
            }

            if (selectAction.WasPressedThisFrame() && !pointerOverUi)
            {
                HandleClick();
            }
            // Si le mode vient de changer, la touche Entrée a déjà servi (par exemple à autre chose).
            else if (confirmAction.WasPressedThisFrame() && !modeState.ChangedThisFrame)
            {
                ConfirmShot();
            }
        }

        private void OnSelectionChanged(Unit unit)
        {
            // Changer de soldat (Tab, clic) annule la visée.
            StopAiming();
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            StopAiming();
        }

        /// <summary>Clic gauche : choisit une cible visible, ou tire si on reclique sur la cible déjà choisie.</summary>
        private void HandleClick()
        {
            if (pointerCamera == null)
            {
                return;
            }

            Ray ray = pointerCamera.ScreenPointToRay(pointerPositionAction.ReadValue<Vector2>());
            if (!Physics.Raycast(ray, out RaycastHit hit, maxPointerDistance, unitLayers, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            Unit clicked = hit.collider.GetComponentInParent<Unit>();
            if (clicked == null || !visibleTargets.Contains(clicked))
            {
                return; // pas une cible possible (allié, ennemi hors de vue ou hors de portée)
            }

            if (clicked == CurrentTarget)
            {
                ConfirmShot();
            }
            else
            {
                SetTarget(clicked);
            }
        }

        private void SetTarget(Unit target)
        {
            CurrentTarget = target;
            prediction.Compute(gridManager.Grid, Shooter, Shooter.GetComponent<Combatant>(), target);
            TargetChanged?.Invoke();
        }

        private void ConfirmShot()
        {
            if (CurrentTarget == null)
            {
                return;
            }

            Debug.Log(LogPrefix + $"Tir confirmé : {Shooter.DisplayName} sur {CurrentTarget.DisplayName} "
                + $"({prediction.HitChance} %, dégâts {prediction.MinDamage} à {prediction.MaxDamage}).", this);
            ShotConfirmed?.Invoke(prediction);
            StopAiming();
        }

        private void StopAiming()
        {
            if (!IsAiming)
            {
                return;
            }

            IsAiming = false;
            CurrentTarget = null;
            Shooter = null;
            WeaponRange = 0f;
            visibleTargets.Clear();
            modeState.SetMode(TacticalMode.Move);
            AimEnded?.Invoke();
        }

        /// <summary>Remplit visibleTargets avec les ennemis en vie, à portée et en ligne de vue du tireur.</summary>
        private void FindVisibleTargets(float rangeInCells)
        {
            visibleTargets.Clear();
            TacticalGrid grid = gridManager.Grid;
            Vector3 shooterFeet = grid.GridToWorld(Shooter.GridPosition);
            float maxDistance = rangeInCells * grid.CellSize;

            foreach (Unit enemy in enemies)
            {
                if (enemy == null || !enemy.isActiveAndEnabled || !enemy.IsPlacedOnGrid)
                {
                    continue;
                }
                if (enemy.TryGetComponent(out Health health) && health.IsDead)
                {
                    continue;
                }

                Vector3 targetFeet = grid.GridToWorld(enemy.GridPosition);
                Vector3 flatOffset = targetFeet - shooterFeet;
                flatOffset.y = 0f;
                if (flatOffset.sqrMagnitude > maxDistance * maxDistance)
                {
                    continue;
                }

                if (LineOfSight.HasLineOfSight(shooterFeet, targetFeet, sightBlockingLayers))
                {
                    visibleTargets.Add(enemy);
                }
            }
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

            aimModeAction = map.FindAction("AimMode", true);
            cancelAction = map.FindAction("Cancel", true);
            confirmAction = map.FindAction("Confirm", true);
            selectAction = map.FindAction("Select", true);
            moveOrderAction = map.FindAction("MoveOrder", true);
            pointerPositionAction = map.FindAction("PointerPosition", true);
            return true;
        }
    }
}
