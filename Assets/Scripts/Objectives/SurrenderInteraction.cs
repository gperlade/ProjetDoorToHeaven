using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Sommer un ennemi de se rendre (étape 139), touche 0, 1 point d'action, à portée de voix. S'il accepte, il est capturé comme un ennemi
    /// assommé (étape 80). S'il refuse, il ne changera plus d'avis de toute la mission. Proposé en dernier, à défaut d'une autre action.
    /// </summary>
    public sealed class SurrenderInteraction : IMissionInteraction
    {
        public const string ActionLabel = "SOMMER L'ENNEMI";

        private readonly EnemyAwareness awareness;
        private readonly ShotController shots;
        private readonly MissionController mission;
        private readonly LayerMask sightBlockingLayers;

        public SurrenderInteraction(EnemyAwareness enemies, ShotController shotController, MissionController missionController, LayerMask sightBlockers)
        {
            awareness = enemies;
            shots = shotController;
            mission = missionController;
            sightBlockingLayers = sightBlockers;
        }

        /// <summary>Un ennemi vient de répondre à la sommation (soldat, ennemi, il se rend).</summary>
        public static event Action<Unit, Unit, bool> Answered;

        /// <summary>Ennemi que l'action proposée vise, et ses chances d'accepter (repère au-dessus de lui).</summary>
        public Unit Target { get; private set; }
        public int Chance { get; private set; }

        public string Label => $"{ActionLabel} ({Chance} %)";
        public int Priority => 98;

        public bool CanInteract(Unit unit)
        {
            Target = FindTarget(unit, out int chance);
            Chance = chance;
            return Target != null;
        }

        public void Interact(Unit unit)
        {
            Unit target = FindTarget(unit, out int chance);
            if (target == null)
            {
                return;
            }
            bool accepts = shots.RollPercent() < chance;
            Debug.Log($"[SurrenderInteraction] {unit.DisplayName} somme {target.DisplayName} de se rendre ({chance} %) : "
                + (accepts ? "accepté." : "refusé."), unit);
            if (!accepts)
            {
                target.RefuseSurrender();
            }
            Answered?.Invoke(unit, target, accepts);
            if (accepts)
            {
                CaptureInteraction.Take(unit, target, mission);
            }
        }

        /// <summary>Chances sur 100 que cet ennemi se rende à ce soldat, avec ce que le joueur en voit (0 : inutile d'essayer).</summary>
        internal int GetChance(Unit unit, Unit target)
        {
            EnemyTypeData type = UnitEnemyType.GetData(target);
            if (type == null || !type.CanSurrender || target.HasRefusedSurrender || !TargetFinder.IsInPlay(target)
                || !UnitVisibility.IsVisibleToPlayer(target) || !awareness.IsEnemyAlerted(target)
                || !UnitEnemyType.IsWithinRadius(unit.GridPosition, target.GridPosition, SurrenderRules.Range)
                || !target.TryGetComponent(out Health health))
            {
                return 0;
            }
            int chance = SurrenderRules.GetChance(IsLeaderFallen(), health.Current * 2 <= health.Max, IsAlone(target),
                target.TryGetComponent(out UnitMorale morale) && morale.IsActive, type.Loyalty, type.IsHuman ? 0 : UnitClass.GetPersuasion(unit));
            return chance > 0 && TargetFinder.CanSee(unit.Grid, unit, target, SurrenderRules.Range * 2f, sightBlockingLayers) ? chance : 0;
        }

        /// <summary>L'ennemi le plus près de se rendre ; à chances égales, le plus proche.</summary>
        private Unit FindTarget(Unit unit, out int bestChance)
        {
            bestChance = 0;
            if (awareness == null || shots == null || unit == null || unit.Team != UnitTeam.Player || unit.Grid == null || unit.IsCarrying)
            {
                return null;
            }
            Unit best = null;
            int bestDistance = int.MaxValue;
            IReadOnlyList<Unit> enemies = awareness.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                Unit enemy = enemies[i];
                int chance = GetChance(unit, enemy);
                int distance = chance > 0 ? HackRules.GetDistance(unit.GridPosition, enemy.GridPosition) : 0;
                if (chance > bestChance || (chance > 0 && chance == bestChance && distance < bestDistance))
                {
                    best = enemy;
                    bestChance = chance;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private bool IsLeaderFallen()
        {
            IReadOnlyList<Unit> enemies = awareness.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] != null && enemies[i].IsEliminated && SurrenderRules.IsLeader(UnitEnemyType.GetData(enemies[i])))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Vrai si aucun camarade n'est près de lui. Seuls ceux que l'escouade voit comptent : le pourcentage ne doit rien apprendre au joueur
        /// sur les ennemis cachés.
        /// </summary>
        private bool IsAlone(Unit target)
        {
            IReadOnlyList<Unit> enemies = awareness.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                Unit other = enemies[i];
                if (other != target && TargetFinder.IsInPlay(other) && UnitVisibility.IsVisibleToPlayer(other)
                    && UnitEnemyType.IsWithinRadius(other.GridPosition, target.GridPosition, SurrenderRules.AloneRadius))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
