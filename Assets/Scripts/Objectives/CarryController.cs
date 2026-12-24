using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Porter un soldat à terre (étape 45), placé sur "Squad" : deux actions de la touche 0 (InteractController).
    /// - PORTER : 1 point d'action, à côté d'un soldat à terre. Le porteur avance moins vite (Unit.CarryMovementPenalty) et ne peut ni
    ///   tirer ni utiliser autre chose que la touche 0. Le compte à rebours du blessé continue.
    /// - POSER : gratuit, sur une case libre à côté.
    /// Le porteur qui passe la porte emmène le blessé. S'il tombe, le blessé tombe à côté de lui.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelectionController), typeof(InteractController))]
    public sealed class CarryController : MonoBehaviour
    {
        private const string LogPrefix = "[CarryController] ";
        /// <summary>Hauteur du corps au-dessus des pieds du porteur (sur ses épaules), en mètres.</summary>
        private const float ShoulderHeight = 1.35f;

        private UnitSelectionController selection;
        private readonly List<Unit> watched = new List<Unit>();

        private void Awake()
        {
            selection = GetComponent<UnitSelectionController>();
            var interactions = GetComponent<InteractController>();
            interactions.Register(new PickUpInteraction(this));
            interactions.Register(new PutDownInteraction(this));
        }

        private void Start()
        {
            foreach (Unit unit in selection.Units)
            {
                if (unit != null)
                {
                    watched.Add(unit);
                    unit.DownedChanged += OnCarrierChanged;
                    unit.Eliminated += OnCarrierChanged;
                }
            }
        }

        private void OnDestroy()
        {
            foreach (Unit unit in watched)
            {
                if (unit != null)
                {
                    unit.DownedChanged -= OnCarrierChanged;
                    unit.Eliminated -= OnCarrierChanged;
                }
            }
        }

        /// <summary>Le corps suit les épaules de son porteur.</summary>
        private void LateUpdate()
        {
            for (int i = 0; i < watched.Count; i++)
            {
                Unit carrier = watched[i];
                if (carrier != null && carrier.IsCarrying)
                {
                    carrier.Carried.transform.position = carrier.transform.position + Vector3.up * ShoulderHeight;
                }
            }
        }

        /// <summary>Soldat à terre à porter autour de ce soldat (celui à qui il reste le moins de tours), ou null.</summary>
        public Unit FindDownedNeighbor(Unit carrier)
        {
            TacticalGrid grid = carrier != null ? carrier.Grid : null;
            if (grid == null || carrier.IsCarrying)
            {
                return null;
            }
            Unit best = null;
            int bestTurns = int.MaxValue;
            for (int i = 0; i < watched.Count; i++)
            {
                Unit ally = watched[i];
                if (ally != null && ally != carrier && ally.IsPlacedOnGrid && ally.TryGetComponent(out UnitDowned downed) && downed.CanBeRescued
                    && downed.TurnsLeft < bestTurns && InteractionRules.CanReach(grid, carrier.GridPosition, ally.GridPosition))
                {
                    best = ally;
                    bestTurns = downed.TurnsLeft;
                }
            }
            return best;
        }

        private void OnCarrierChanged(Unit unit)
        {
            if (!unit.IsCarrying || (!unit.IsDowned && !unit.IsEliminated))
            {
                return;
            }
            Unit carried = unit.Carried;
            if (CarryRules.TryFindDropCell(unit.CarryGrid, unit.GridPosition, out GridPosition cell) && unit.PutDown(cell))
            {
                Debug.Log(LogPrefix + $"{unit.DisplayName} tombe : {carried.DisplayName} est à côté, en {cell}.", this);
            }
        }

        private sealed class PickUpInteraction : IMissionInteraction
        {
            private readonly CarryController owner;
            private Unit target;

            public PickUpInteraction(CarryController controller)
            {
                owner = controller;
            }

            public string Label => target != null ? "PORTER " + target.DisplayName.ToUpperInvariant() : "PORTER";
            public int Priority => 15; // après l'objectif et le DHD, avant « passer la porte »

            public bool CanInteract(Unit unit)
            {
                target = owner.FindDownedNeighbor(unit);
                return target != null;
            }

            public void Interact(Unit unit)
            {
                Unit downed = owner.FindDownedNeighbor(unit);
                if (downed != null && unit.PickUp(downed))
                {
                    Debug.Log(LogPrefix + $"{unit.DisplayName} porte {downed.DisplayName}.", owner);
                }
            }
        }

        private sealed class PutDownInteraction : IMissionInteraction
        {
            private readonly CarryController owner;

            public PutDownInteraction(CarryController controller)
            {
                owner = controller;
            }

            public string Label => "POSER LE BLESSÉ";
            public int Priority => 30;
            public int ActionCost => 0;

            public bool CanInteract(Unit unit)
            {
                return unit != null && unit.IsCarrying && CarryRules.TryFindPutDownCell(unit.CarryGrid, unit.GridPosition, out _);
            }

            public void Interact(Unit unit)
            {
                Unit carried = unit.Carried;
                if (CarryRules.TryFindPutDownCell(unit.CarryGrid, unit.GridPosition, out GridPosition cell) && unit.PutDown(cell))
                {
                    Debug.Log(LogPrefix + $"{unit.DisplayName} pose {carried.DisplayName} en {cell}.", owner);
                }
            }
        }
    }
}
