using System;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Capturer un ennemi assommé (étape 80, comme dans XCOM) : touche 0, 1 point d'action, à côté de lui. Il quitte le combat, vivant ;
    /// son interrogatoire a lieu à la base (CampaignInterrogation). Montu et les super-soldats ne peuvent pas être assommés, donc
    /// ni capturés. Proposé dans toutes les missions, avant les autres actions de la touche 0 : il se réveille au tour suivant.
    /// </summary>
    public sealed class CaptureInteraction : IMissionInteraction
    {
        public const string ActionLabel = "CAPTURER L'ENNEMI";

        /// <summary>Points de vie à partir desquels la cible de la mission (étape 81) ne résiste plus.</summary>
        public const int SurrenderHealth = 2;

        private readonly MissionController mission;

        public CaptureInteraction(MissionController missionController)
        {
            mission = missionController;
        }

        /// <summary>Un ennemi vient d'être capturé (soldat, prisonnier).</summary>
        public static event Action<Unit, Unit> Captured;

        public string Label => ActionLabel;
        public int Priority => 5; // avant l'objectif et le DHD : l'occasion ne dure qu'un tour

        public bool CanInteract(Unit unit) => FindTarget(unit) != null;

        public void Interact(Unit unit)
        {
            Unit target = FindTarget(unit);
            if (target != null)
            {
                Take(unit, target, mission);
            }
        }

        /// <summary>Cet ennemi est emmené par ce soldat : assommé, à bout de forces, ou parce qu'il se rend (étape 139).</summary>
        internal static void Take(Unit unit, Unit target, MissionController mission)
        {
            target.MarkDetained(unit);
            target.GetComponent<EliminationHandler>().Eliminate();
            Debug.Log($"[CaptureInteraction] {unit.DisplayName} capture {target.DisplayName}.", unit);
            Captured?.Invoke(unit, target);
            if (mission != null)
            {
                mission.Reevaluate(); // c'était peut-être le dernier
            }
        }

        /// <summary>
        /// Vrai si cet ennemi peut être capturé maintenant : en jeu, vu par l'escouade, et assommé. La cible d'une mission de capture
        /// (étape 81) peut aussi être prise quand il ne lui reste presque plus de points de vie.
        /// </summary>
        public static bool CanBeCaptured(Unit target)
        {
            return TargetFinder.IsInPlay(target) && target.Team == UnitTeam.Enemy && UnitVisibility.IsVisibleToPlayer(target)
                && (UnitStun.IsStunned(target) || IsExhausted(target)) && target.TryGetComponent(out EliminationHandler _);
        }

        private static bool IsExhausted(Unit target)
        {
            return target.IsPrimaryTarget && target.TryGetComponent(out Health health) && health.Current <= SurrenderHealth;
        }

        /// <summary>Ennemi à capturer sur une des 8 cases autour du soldat (null : aucun).</summary>
        private static Unit FindTarget(Unit unit)
        {
            TacticalGrid grid = unit != null && unit.Team == UnitTeam.Player && !unit.IsCarrying ? unit.Grid : null;
            if (grid == null)
            {
                return null;
            }
            GridPosition from = unit.GridPosition;
            for (int level = from.Level - 1; level <= from.Level + 1; level++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        var cell = new GridPosition(from.X + dx, from.Z + dz, level);
                        if (grid.TryGetCell(cell, out GridCell gridCell) && gridCell.Occupant is Unit target && CanBeCaptured(target)
                            && InteractionRules.CanReach(grid, from, cell))
                        {
                            return target;
                        }
                    }
                }
            }
            return null;
        }
    }
}
