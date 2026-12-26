using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Libérer un camarade du Nish'ta (étape 119), touche 0, 1 point d'action, à coup sûr : en le secouant quand on est à côté de lui, ou d'une
    /// décharge de zat'nik'tel à distance, en ligne de vue (elle dissipe le Nish'ta sans le blesser). Proposé avant les autres actions.
    /// </summary>
    public sealed class NishtaInteraction : IMissionInteraction
    {
        public const string ShakeLabel = "LIBÉRER DU NISH'TA";
        public const string ZatLabel = "NISH'TA : DÉCHARGE DE ZAT";

        private readonly IReadOnlyList<Unit> squad;
        private readonly LayerMask sightBlockingLayers;

        public NishtaInteraction(IReadOnlyList<Unit> soldiers, LayerMask sightBlockers)
        {
            squad = soldiers;
            sightBlockingLayers = sightBlockers;
        }

        public string Label { get; private set; } = ShakeLabel;
        public int Priority => 4;

        public bool CanInteract(Unit unit)
        {
            Unit victim = Find(unit, out bool isNear);
            if (victim != null)
            {
                Label = isNear ? ShakeLabel : ZatLabel;
            }
            return victim != null;
        }

        public void Interact(Unit unit)
        {
            Unit victim = Find(unit, out bool isNear);
            if (victim != null && victim.TryGetComponent(out UnitNishta state))
            {
                Debug.Log($"[NishtaInteraction] {unit.DisplayName} libère {victim.DisplayName}{(isNear ? string.Empty : " d'une décharge de zat'nik'tel")}.", unit);
                state.Release();
            }
        }

        /// <summary>Camarade sous contrôle que ce soldat peut libérer d'où il est (null : aucun).</summary>
        private Unit Find(Unit unit, out bool isNear)
        {
            isNear = false;
            TacticalGrid grid = unit != null && unit.Team == UnitTeam.Player && !unit.IsCarrying ? unit.Grid : null;
            for (int i = 0; grid != null && i < squad.Count; i++)
            {
                Unit victim = squad[i];
                if (victim == null || !victim.IsControlled || !victim.IsPlacedOnGrid)
                {
                    continue;
                }
                isNear = InteractionRules.CanReach(grid, unit.GridPosition, victim.GridPosition);
                if (isNear || (NishtaRules.HasZat(unit) && TargetFinder.CanSee(grid, unit, victim, NishtaRules.ZatRange, sightBlockingLayers)))
                {
                    return victim;
                }
            }
            return null;
        }
    }
}
