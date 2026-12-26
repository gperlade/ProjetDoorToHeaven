using System.Collections.Generic;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Action « Se mettre à l'abri », placée sur "Squad" (GameDesign, section « Couverture avancée ») :
    /// touche 3 (ou bouton "Abri") ; il faut au moins 1 point d'action et une couverture sur un côté de la case.
    /// L'action est immédiate (pas de choix) : tous les points restants sont dépensés.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelectionController), typeof(TacticalModeState))]
    public sealed class HunkerController : MonoBehaviour
    {
        private const string LogPrefix = "[HunkerController] ";
        private const string ActionMapName = "Tactical";

        [Tooltip("Grille de la scène (couvertures). Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;
        [Tooltip("Gestionnaire des tours. Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;

        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private InputAction hunkerAction;

        /// <summary>
        /// Vrai si le soldat sélectionné peut se mettre à l'abri : tour du joueur, mode déplacement, au moins 1 point,
        /// pas déjà à l'abri, une couverture sur un côté de sa case, et aucun soldat en train de se déplacer.
        /// </summary>
        public bool CanHunker
        {
            get
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                return (turnManager == null || turnManager.IsPlayerTurn)
                    && modeState.Current == TacticalMode.Move
                    && unit != null && unit.Team == UnitTeam.Player && unit.IsPlacedOnGrid && !unit.IsCarrying && !unit.IsVehicle
                    && unit.TryGetComponent(out UnitActionPoints points) && points.CanSpend(1)
                    && unit.TryGetComponent(out UnitHunker hunker) && !hunker.IsActive
                    && gridManager != null && CoverEvaluator.HasAnyCover(gridManager.Grid, unit.GridPosition)
                    && !IsAnySquadMemberMoving();
            }
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GridManager grid, TurnManager turns)
        {
            gridManager = grid;
            turnManager = turns;
        }

        /// <summary>Met le soldat sélectionné à l'abri. Retourne false si c'est impossible.</summary>
        public bool TryHunker()
        {
            if (!CanHunker)
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                if (unit != null && gridManager != null && unit.IsPlacedOnGrid
                    && !CoverEvaluator.HasAnyCover(gridManager.Grid, unit.GridPosition))
                {
                    Debug.Log(LogPrefix + $"{unit.DisplayName} n'a aucune couverture à côté de lui : impossible de se mettre à l'abri.", this);
                }
                return false;
            }

            Unit soldier = selection.SelectedUnit;
            soldier.GetComponent<UnitActionPoints>().SpendAll();
            soldier.GetComponent<UnitHunker>().Activate();
            Debug.Log(LogPrefix + $"{soldier.DisplayName} se met à l'abri.", this);
            return true;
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

            InputActionAsset actions = InputSystem.actions;
            InputActionMap map = actions != null ? actions.FindActionMap(ActionMapName) : null;
            hunkerAction = map?.FindAction("HunkerDown");
            if (hunkerAction == null)
            {
                Debug.LogError(LogPrefix + $"Action \"{ActionMapName}/HunkerDown\" introuvable dans les actions du projet.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            hunkerAction?.actionMap.Enable();
        }

        private void Update()
        {
            if (hunkerAction.WasPressedThisFrame() && !modeState.ChangedThisFrame)
            {
                TryHunker();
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
    }
}
