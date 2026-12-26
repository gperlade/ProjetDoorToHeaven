using System.Collections.Generic;
using DoorToHeaven.Core;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Action « Stabiliser » (étape 33, validé le 2026-12-23), placée sur "Squad" : touche 7 (ou bouton STABILISER).
    /// Coûte 1 point d'action : le soldat sélectionné relève un soldat à terre sur l'une des 8 cases autour de lui,
    /// avec 1 point de vie ; le soldat relevé reprend le combat au tour suivant.
    /// S'il y a plusieurs soldats à terre autour, celui à qui il reste le moins de tours est relevé en premier.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelectionController), typeof(TacticalModeState))]
    public sealed class StabilizeController : MonoBehaviour
    {
        private const string LogPrefix = "[StabilizeController] ";
        private const string ActionMapName = "Tactical";

        /// <summary>Coût de l'action en points d'action.</summary>
        public const int StabilizeActionCost = 1;

        /// <summary>Points de vie du soldat relevé.</summary>
        public const int StabilizedHealth = 1;

        [Tooltip("Gestionnaire des tours. Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;

        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private InputAction stabilizeAction;

        /// <summary>Vrai si un soldat de l'escouade est à terre et peut encore être secouru (le bouton est alors affiché).</summary>
        public bool AnySoldierDown
        {
            get
            {
                IReadOnlyList<Unit> squad = selection != null ? selection.Units : null;
                if (squad == null)
                {
                    return false;
                }
                for (int i = 0; i < squad.Count; i++)
                {
                    if (squad[i] != null && squad[i].TryGetComponent(out UnitDowned downed) && downed.CanBeRescued)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        /// <summary>Vrai si le soldat sélectionné peut stabiliser : tour du joueur, mode déplacement, 1 point, un soldat à terre à côté.</summary>
        public bool CanStabilize
        {
            get
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                return (turnManager == null || turnManager.IsPlayerTurn)
                    && modeState.Current == TacticalMode.Move
                    && unit != null && unit.Team == UnitTeam.Player && unit.IsPlacedOnGrid && !unit.IsDowned && !unit.IsCarrying && !unit.IsVehicle
                    && unit.TryGetComponent(out UnitActionPoints points) && points.CanSpend(StabilizeActionCost)
                    && FindTarget(unit) != null
                    && !IsAnySquadMemberMoving();
            }
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TurnManager turns)
        {
            turnManager = turns;
        }

        /// <summary>Le soldat sélectionné relève le soldat à terre voisin. Retourne false si c'est impossible.</summary>
        public bool TryStabilize()
        {
            if (!CanStabilize)
            {
                return false;
            }

            Unit rescuer = selection.SelectedUnit;
            UnitDowned target = FindTarget(rescuer);
            if (!rescuer.GetComponent<UnitActionPoints>().TrySpend(StabilizeActionCost))
            {
                return false;
            }
            return target.Rescue(StabilizedHealth, rescuer);
        }

        /// <summary>Soldat à terre à secourir autour de ce soldat (celui à qui il reste le moins de tours), ou null.</summary>
        public UnitDowned FindTarget(Unit rescuer)
        {
            IReadOnlyList<Unit> squad = selection != null ? selection.Units : null;
            if (rescuer == null || squad == null)
            {
                return null;
            }
            UnitDowned best = null;
            for (int i = 0; i < squad.Count; i++)
            {
                Unit ally = squad[i];
                if (ally == null || ally == rescuer || !ally.TryGetComponent(out UnitDowned downed) || !downed.CanBeRescued
                    || !SkillRules.IsHealNeighbor(rescuer.GridPosition, ally.GridPosition))
                {
                    continue;
                }
                if (best == null || downed.TurnsLeft < best.TurnsLeft)
                {
                    best = downed;
                }
            }
            return best;
        }

        private void Awake()
        {
            selection = GetComponent<UnitSelectionController>();
            modeState = GetComponent<TacticalModeState>();

            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }

            InputActionAsset actions = InputSystem.actions;
            InputActionMap map = actions != null ? actions.FindActionMap(ActionMapName) : null;
            stabilizeAction = map?.FindAction("Stabilize");
            if (stabilizeAction == null)
            {
                Debug.LogError(LogPrefix + $"Action \"{ActionMapName}/Stabilize\" introuvable dans les actions du projet.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            stabilizeAction?.actionMap.Enable();
        }

        private void Update()
        {
            if (stabilizeAction.WasPressedThisFrame() && !modeState.ChangedThisFrame)
            {
                TryStabilize();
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
