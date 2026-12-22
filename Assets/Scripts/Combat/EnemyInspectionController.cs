using System;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Sélection d'un garde pour le consulter (GameDesign, « Fenêtre de détail »), placée sur "Squad".
    /// Clic gauche sur un garde visible, en mode déplacement : il devient le garde consulté (anneau rouge),
    /// et F1 affiche sa fiche. Le joueur ne le contrôle jamais : le soldat sélectionné reste sélectionné
    /// et garde toutes ses actions. Le garde n'est plus consulté quand on sélectionne un soldat (clic, Tab),
    /// quand il disparaît dans le brouillard de guerre, quand il est éliminé ou quand la phase change.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelectionController), typeof(TacticalModeState))]
    public sealed class EnemyInspectionController : MonoBehaviour
    {
        private const string ActionMapName = "Tactical";

        [Tooltip("Gestionnaire des tours. Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Caméra utilisée pour savoir quel garde est sous la souris. Si vide, la caméra principale.")]
        [SerializeField] private Camera pointerCamera;
        [Tooltip("Calques des personnages cliquables.")]
        [SerializeField] private LayerMask unitLayers;
        [SerializeField, Min(1f)] private float maxPointerDistance = 200f;

        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private InputAction selectAction;
        private InputAction pointerPositionAction;
        private UnitVisibility inspectedVisibility;

        /// <summary>Prévient que le garde consulté a changé (null : plus aucun).</summary>
        public event Action<Unit> InspectedEnemyChanged;

        /// <summary>Garde consulté, ou null.</summary>
        public Unit InspectedEnemy { get; private set; }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TurnManager turns, Camera cameraForPointer, LayerMask clickableUnits)
        {
            turnManager = turns;
            pointerCamera = cameraForPointer;
            unitLayers = clickableUnits;
        }

        /// <summary>Vrai si ce personnage peut être consulté : un ennemi en jeu et visible du joueur (public pour les tests).</summary>
        public static bool CanInspect(Unit unit)
        {
            return unit != null && unit.Team == UnitTeam.Enemy && TargetFinder.IsInPlay(unit) && UnitVisibility.IsVisibleToPlayer(unit);
        }

        /// <summary>Consulte ce garde (null : plus aucun). Refusé si le garde ne peut pas être consulté.</summary>
        public void Inspect(Unit enemy)
        {
            if (enemy != null && !CanInspect(enemy))
            {
                return;
            }
            if (enemy == InspectedEnemy)
            {
                return;
            }

            WatchEnemy(InspectedEnemy, false);
            InspectedEnemy = enemy;
            WatchEnemy(InspectedEnemy, true);
            InspectedEnemyChanged?.Invoke(InspectedEnemy);
        }

        /// <summary>Plus aucun garde consulté.</summary>
        public void Clear()
        {
            Inspect(null);
        }

        private void Awake()
        {
            selection = GetComponent<UnitSelectionController>();
            modeState = GetComponent<TacticalModeState>();
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
            if (pointerCamera == null)
            {
                pointerCamera = Camera.main;
            }

            InputActionAsset actions = InputSystem.actions;
            InputActionMap map = actions != null ? actions.FindActionMap(ActionMapName) : null;
            selectAction = map != null ? map.FindAction("Select") : null;
            pointerPositionAction = map != null ? map.FindAction("PointerPosition") : null;
            if (selectAction == null || pointerPositionAction == null)
            {
                Debug.LogError("[EnemyInspectionController] Actions \"Select\" ou \"PointerPosition\" introuvables : les gardes ne pourront pas être sélectionnés.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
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
            Clear();
        }

        private void Update()
        {
            // Seulement en mode déplacement : en visée, le clic sur un garde le prend pour cible (TargetingController).
            if (!selectAction.WasPressedThisFrame() || modeState.Current != TacticalMode.Move || modeState.ChangedThisFrame
                || UiPointerGuard.IsPointerOverUi() || pointerCamera == null)
            {
                return;
            }

            Ray ray = pointerCamera.ScreenPointToRay(pointerPositionAction.ReadValue<Vector2>());
            if (!Physics.Raycast(ray, out RaycastHit hit, maxPointerDistance, unitLayers, QueryTriggerInteraction.Ignore))
            {
                return; // clic dans le vide : le garde consulté est gardé, comme la sélection d'un soldat
            }

            Unit clicked = hit.collider.GetComponentInParent<Unit>();
            if (clicked != null && CanInspect(clicked))
            {
                Inspect(clicked);
            }
        }

        private void OnSelectionChanged(Unit unit)
        {
            Clear();
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            Clear();
        }

        private void OnEnemyGone(Unit unit)
        {
            Clear();
        }

        private void OnVisibilityChanged(UnitVisibility visibility)
        {
            if (!visibility.IsVisible)
            {
                Clear();
            }
        }

        private void WatchEnemy(Unit enemy, bool watch)
        {
            if (enemy == null)
            {
                return;
            }
            if (watch)
            {
                enemy.Eliminated += OnEnemyGone;
                if (enemy.TryGetComponent(out inspectedVisibility))
                {
                    inspectedVisibility.VisibilityChanged += OnVisibilityChanged;
                }
            }
            else
            {
                enemy.Eliminated -= OnEnemyGone;
                if (inspectedVisibility != null)
                {
                    inspectedVisibility.VisibilityChanged -= OnVisibilityChanged;
                    inspectedVisibility = null;
                }
            }
        }
    }
}
