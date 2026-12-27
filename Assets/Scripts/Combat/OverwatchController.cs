using System;
using System.Collections.Generic;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Mise en vigilance, placée sur "Squad". Déroulé (GameDesign, section « Vigilance ») :
    /// 1. Touche 2 (ou bouton "Vigilance") : choix de la direction, le cône suit la souris autour du soldat.
    /// 2. Clic gauche : vigilance activée dans cette direction ; tous les points d'action restants sont dépensés.
    /// 3. Échap, clic droit ou touche 2 : abandon, sans rien dépenser.
    /// Les affichages (cône, marqueurs des gardes surveillés, panneau d'aide) écoutent les événements de ce script.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelectionController), typeof(TacticalModeState))]
    public sealed class OverwatchController : MonoBehaviour
    {
        private const string LogPrefix = "[OverwatchController] ";
        private const string ActionMapName = "Tactical";

        /// <summary>Changement d'angle minimal (degrés) pour recalculer les gardes surveillés.</summary>
        private const float DirectionRefreshAngle = 0.5f;

        [Tooltip("Grille de la scène. Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;
        [Tooltip("Gestionnaire des tours. Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Caméra utilisée pour savoir où pointe la souris. Si vide, la caméra principale.")]
        [SerializeField] private Camera pointerCamera;
        [Tooltip("Calques du sol (relief) visés par la souris pour orienter le cône.")]
        [SerializeField] private LayerMask groundLayers;
        [Tooltip("Calques qui arrêtent la ligne de vue : relief et obstacles.")]
        [SerializeField] private LayerMask sightBlockingLayers;
        [Tooltip("Réglages de la vigilance (ouverture du cône). Si vide, valeurs par défaut.")]
        [SerializeField] private OverwatchSettings settings;
        [SerializeField, Min(1f)] private float maxPointerDistance = 200f;

        private readonly List<Unit> enemies = new List<Unit>();
        private readonly List<Unit> watchedEnemies = new List<Unit>();

        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private InputAction overwatchAction;
        private InputAction cancelAction;
        private InputAction selectAction;
        private InputAction moveOrderAction;
        private InputAction pointerPositionAction;
        private bool hasDirection;

        /// <summary>Prévient que le choix de la direction commence.</summary>
        public event Action ChoiceStarted;

        /// <summary>Prévient que le choix se termine (validé ou abandonné).</summary>
        public event Action ChoiceEnded;

        /// <summary>Prévient que la direction du cône a changé (WatchedEnemies est à jour).</summary>
        public event Action DirectionChanged;

        public bool IsChoosing { get; private set; }

        /// <summary>Soldat qui choisit sa direction (null hors du choix).</summary>
        public Unit Watcher { get; private set; }

        /// <summary>Direction proposée, à plat et normalisée (valable si IsChoosing).</summary>
        public Vector3 Direction { get; private set; }

        /// <summary>Réglages en vigueur (fichier de données, ou valeurs par défaut).</summary>
        public OverwatchSettings Settings => OverwatchSettings.OrDefault(settings);

        /// <summary>Ouverture du cône du soldat qui choisit sa vigilance (Observateur : plus large), en degrés.</summary>
        public float ConeAngleDegrees => GetConeAngle(Watcher);

        /// <summary>Ouverture du cône de vigilance d'un soldat : réglage commun, ou valeur de son passif Observateur.</summary>
        public float GetConeAngle(Unit watcher)
        {
            return PassiveRules.GetOverwatchConeAngle(watcher, Settings.ConeAngleDegrees);
        }

        /// <summary>Portée du cône en cases : celle de l'arme du soldat, sans dépasser sa vue (14 cases la nuit, étape 40c) ; 0 hors du choix.</summary>
        public float RangeInCells { get; private set; }

        /// <summary>Gardes qui seraient surveillés depuis la direction proposée (vide hors du choix).</summary>
        public IReadOnlyList<Unit> WatchedEnemies => watchedEnemies;

        /// <summary>
        /// Vrai si le soldat sélectionné peut se mettre en vigilance : tour du joueur, mode déplacement,
        /// de quoi payer un tir, une arme, au moins une munition, pas déjà en vigilance, et aucun soldat en train de se déplacer.
        /// </summary>
        public bool CanStartOverwatch => CanGiveOrder && CanWatch(selection != null ? selection.SelectedUnit : null);

        private bool CanGiveOrder => !IsChoosing && (turnManager == null || turnManager.IsPlayerTurn) && modeState.Current == TacticalMode.Move
            && !IsAnySquadMemberMoving();

        /// <summary>De quoi payer un tir, une arme, une munition, et pas déjà en vigilance.</summary>
        private static bool CanWatch(Unit unit)
        {
            return unit != null && unit.Team == UnitTeam.Player && unit.IsPlacedOnGrid && !unit.IsCarrying
                && unit.TryGetComponent(out Combatant combatant) && combatant.Weapon != null
                && unit.TryGetComponent(out UnitActionPoints points) && points.CanSpend(combatant.ShotCost)
                && unit.TryGetComponent(out UnitOverwatch overwatch) && !overwatch.IsActive
                && UnitAmmo.HasAmmo(unit);
        }

        /// <summary>Vrai si au moins un soldat peut se mettre en vigilance (étape 136).</summary>
        public bool CanWatchAll
        {
            get
            {
                if (!CanGiveOrder)
                {
                    return false;
                }
                foreach (Unit soldier in selection.Units)
                {
                    if (TargetFinder.IsInPlay(soldier) && CanWatch(soldier))
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        /// <summary>
        /// Met en vigilance tous ceux qui le peuvent (étape 136) : chacun vers l'ennemi vu le plus proche ou, si personne n'est en vue, vers
        /// l'avant de la caméra. Retourne leur nombre.
        /// </summary>
        public int WatchAll()
        {
            if (!CanWatchAll)
            {
                return 0;
            }
            int count = 0;
            foreach (Unit soldier in selection.Units)
            {
                if (TargetFinder.IsInPlay(soldier) && CanWatch(soldier))
                {
                    soldier.GetComponent<UnitActionPoints>().SpendAll();
                    soldier.GetComponent<UnitOverwatch>().Activate(GetWatchDirection(soldier));
                    count++;
                }
            }
            Debug.Log(LogPrefix + $"Vigilance pour tous : {count} soldat(s).", this);
            return count;
        }

        private Vector3 GetWatchDirection(Unit soldier)
        {
            Vector3 best = pointerCamera != null ? pointerCamera.transform.forward : Vector3.forward;
            float bestDistance = float.MaxValue;
            foreach (Unit enemy in enemies)
            {
                if (!TargetFinder.IsInPlay(enemy) || !UnitVisibility.IsVisibleToPlayer(enemy))
                {
                    continue;
                }
                Vector3 offset = enemy.transform.position - soldier.transform.position;
                if (offset.sqrMagnitude < bestDistance)
                {
                    bestDistance = offset.sqrMagnitude;
                    best = offset;
                }
            }
            best.y = 0f;
            return best.sqrMagnitude > 0.0001f ? best.normalized : Vector3.forward;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GridManager grid, TurnManager turns, Camera cameraForPointer, LayerMask ground, LayerMask sightBlockers,
            OverwatchSettings overwatchSettings = null)
        {
            settings = overwatchSettings;
            gridManager = grid;
            turnManager = turns;
            pointerCamera = cameraForPointer;
            groundLayers = ground;
            sightBlockingLayers = sightBlockers;
        }

        /// <summary>Commence le choix de la direction avec le soldat sélectionné. Retourne false si c'est impossible.</summary>
        public bool TryStartOverwatch()
        {
            if (!CanStartOverwatch || gridManager == null || gridManager.Grid == null)
            {
                return false;
            }

            Watcher = selection.SelectedUnit;
            RangeInCells = Watcher.GetComponent<Combatant>().WatchRangeInCells;
            hasDirection = false;
            watchedEnemies.Clear();

            // Direction de départ : vers l'avant de la caméra, en attendant que la souris donne la sienne.
            Vector3 initialDirection = pointerCamera != null ? pointerCamera.transform.forward : Vector3.forward;
            SetDirection(initialDirection);

            IsChoosing = true;
            modeState.SetMode(TacticalMode.Overwatch);
            ChoiceStarted?.Invoke();
            return true;
        }

        /// <summary>Abandonne le choix sans rien dépenser.</summary>
        public void CancelOverwatch()
        {
            StopChoosing();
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
            overwatchAction?.actionMap.Enable();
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
            StopChoosing();
        }

        private void Start()
        {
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
            if (!IsChoosing)
            {
                // Si le mode vient de changer (visée annulée par la même touche, par exemple), la touche a déjà servi.
                if (overwatchAction.WasPressedThisFrame() && !modeState.ChangedThisFrame)
                {
                    TryStartOverwatch();
                }
                return;
            }

            if (Watcher == null || !TargetFinder.IsInPlay(Watcher))
            {
                StopChoosing();
                return;
            }

            bool pointerOverUi = UiPointerGuard.IsPointerOverUi();
            if (cancelAction.WasPressedThisFrame()
                || (overwatchAction.WasPressedThisFrame() && !modeState.ChangedThisFrame)
                || (moveOrderAction.WasPressedThisFrame() && !pointerOverUi))
            {
                UiEscape.Consume(); // Échap a servi : le menu pause ne s'ouvre pas
                StopChoosing();
                return;
            }

            if (!pointerOverUi)
            {
                UpdateDirectionFromPointer();
            }

            if (selectAction.WasPressedThisFrame() && !pointerOverUi && !modeState.ChangedThisFrame)
            {
                ConfirmOverwatch();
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

        /// <summary>Oriente le cône vers le point du sol visé par la souris.</summary>
        private void UpdateDirectionFromPointer()
        {
            if (pointerCamera == null)
            {
                return;
            }

            Ray ray = pointerCamera.ScreenPointToRay(pointerPositionAction.ReadValue<Vector2>());
            Vector3 watcherPosition = Watcher.transform.position;
            Vector3 aimedPoint;
            if (PointerRaycast.Raycast(ray, out RaycastHit hit, maxPointerDistance, groundLayers))
            {
                aimedPoint = hit.point;
            }
            else
            {
                // Souris hors du terrain : on vise un plan horizontal à la hauteur du soldat.
                Plane plane = new Plane(Vector3.up, watcherPosition);
                if (!plane.Raycast(ray, out float distance))
                {
                    return;
                }
                aimedPoint = ray.GetPoint(distance);
            }

            Vector3 offset = aimedPoint - watcherPosition;
            offset.y = 0f;
            if (offset.sqrMagnitude < 0.04f)
            {
                return; // souris sur le soldat : direction indéfinie, on garde la précédente
            }

            SetDirection(offset);
        }

        private void SetDirection(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
            {
                direction = Vector3.forward;
            }
            direction.Normalize();

            if (hasDirection && Vector3.Angle(direction, Direction) < DirectionRefreshAngle)
            {
                return;
            }

            Direction = direction;
            hasDirection = true;
            RefreshWatchedEnemies();
            DirectionChanged?.Invoke();
        }

        /// <summary>Remplit watchedEnemies avec les gardes en jeu dans le cône et dans la ligne de vue du soldat.</summary>
        private void RefreshWatchedEnemies()
        {
            watchedEnemies.Clear();
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid == null || Watcher == null)
            {
                return;
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                Unit enemy = enemies[i];
                if (TargetFinder.IsInPlay(enemy) && UnitVisibility.IsVisibleToPlayer(enemy)
                    && OverwatchRules.IsCellWatched(grid, Watcher, Direction, ConeAngleDegrees, RangeInCells, enemy.GridPosition, sightBlockingLayers))
                {
                    watchedEnemies.Add(enemy);
                }
            }
        }

        private void ConfirmOverwatch()
        {
            if (!Watcher.TryGetComponent(out UnitOverwatch overwatch) || !Watcher.TryGetComponent(out UnitActionPoints points))
            {
                StopChoosing();
                return;
            }

            points.SpendAll();
            overwatch.Activate(Direction);
            Debug.Log(LogPrefix + $"{Watcher.DisplayName} se met en vigilance "
                + $"({watchedEnemies.Count} garde(s) actuellement dans la zone).", this);
            StopChoosing();
        }

        private void StopChoosing()
        {
            if (!IsChoosing)
            {
                return;
            }

            IsChoosing = false;
            Watcher = null;
            RangeInCells = 0f;
            hasDirection = false;
            watchedEnemies.Clear();
            modeState.SetMode(TacticalMode.Move);
            ChoiceEnded?.Invoke();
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

            overwatchAction = map.FindAction("Overwatch", true);
            cancelAction = map.FindAction("Cancel", true);
            selectAction = map.FindAction("Select", true);
            moveOrderAction = map.FindAction("MoveOrder", true);
            pointerPositionAction = map.FindAction("PointerPosition", true);
            return true;
        }
    }
}
