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
    /// Agir sur un canon de défense goa'uld (étape 94), touche 0, 1 point d'action. Le Scientifique le pirate, à distance (avec un risque) ou
    /// au contact (à coup sûr) : le canon tire alors pour l'escouade. Un autre soldat, au contact, le met hors service.
    /// Deux actions sont inscrites : au contact, elle passe avant les autres ; à distance, elle n'est proposée qu'à défaut d'autre chose.
    /// </summary>
    public sealed class CannonInteraction : IMissionInteraction
    {
        public const string HackLabel = "PIRATER LE CANON";
        public const string SabotageLabel = "SABOTER LE CANON";

        private readonly bool remote;
        private readonly EnemyAwareness awareness;
        private readonly ShotController shots;
        private readonly MissionController mission;
        private readonly GridManager gridManager;
        private readonly LayerMask sightBlockingLayers;

        public CannonInteraction(bool isRemote, EnemyAwareness enemies, ShotController shotController, MissionController missionController,
            GridManager grid, LayerMask sightBlockers)
        {
            remote = isRemote;
            awareness = enemies;
            shots = shotController;
            mission = missionController;
            gridManager = grid;
            sightBlockingLayers = sightBlockers;
        }

        /// <summary>Un piratage vient d'être tenté (soldat, canon, réussi).</summary>
        public static event Action<Unit, Unit, bool> HackAttempted;

        public string Label { get; private set; } = HackLabel;
        public int Priority => remote ? 95 : 6;

        public bool CanInteract(Unit unit)
        {
            Unit cannon = FindCannon(unit);
            if (cannon == null)
            {
                return false;
            }
            int chance = GetChance(unit, cannon);
            Label = !UnitClass.CanHack(unit) ? SabotageLabel : chance >= 100 ? HackLabel : $"{HackLabel} ({chance} %)";
            return true;
        }

        public void Interact(Unit unit)
        {
            Unit cannon = FindCannon(unit);
            if (cannon == null)
            {
                return;
            }
            if (!UnitClass.CanHack(unit))
            {
                Sabotage(unit, cannon);
                return;
            }
            int chance = GetChance(unit, cannon);
            bool success = chance >= 100 || shots.RollPercent() < chance;
            Debug.Log($"[CannonInteraction] {unit.DisplayName} pirate {cannon.DisplayName} ({chance} %) : {(success ? "réussi" : "raté")}.", unit);
            if (success)
            {
                cannon.Hack(unit);
            }
            else
            {
                awareness.AlertGroupOf(cannon, $"{cannon.DisplayName} détecte le piratage de {unit.DisplayName}");
            }
            HackAttempted?.Invoke(unit, cannon, success);
            if (success && mission != null)
            {
                mission.Reevaluate(); // c'était peut-être le dernier
            }
        }

        /// <summary>Cristaux arrachés : le canon est détruit, et compte pour ce soldat.</summary>
        private static void Sabotage(Unit unit, Unit cannon)
        {
            int lethal = cannon.TryGetComponent(out Health health) ? Mathf.Max(1, health.Current) : 1;
            Debug.Log($"[CannonInteraction] {unit.DisplayName} met {cannon.DisplayName} hors service.", unit);
            DamageRules.ApplyDamage(cannon, lethal, false, true, unit, true);
        }

        private static int GetChance(Unit unit, Unit cannon)
        {
            return HackRules.GetChance(HackRules.GetDistance(unit.GridPosition, cannon.GridPosition));
        }

        /// <summary>Le canon le plus proche sur lequel ce soldat peut agir (null : aucun). Il doit être vu, et à distance, en ligne de vue.</summary>
        private Unit FindCannon(Unit unit)
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid == null || awareness == null || unit == null || unit.Team != UnitTeam.Player || unit.IsCarrying || (remote && !UnitClass.CanHack(unit)))
            {
                return null;
            }
            Unit best = null;
            int bestDistance = int.MaxValue;
            IReadOnlyList<Unit> enemies = awareness.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                Unit cannon = enemies[i];
                if (!UnitEnemyType.IsStationary(cannon) || !TargetFinder.IsInPlay(cannon) || !UnitVisibility.IsVisibleToPlayer(cannon))
                {
                    continue;
                }
                int distance = HackRules.GetDistance(unit.GridPosition, cannon.GridPosition);
                bool reachable = remote
                    ? HackRules.GetChance(distance) > 0 && TargetFinder.CanSee(grid, unit, cannon, HackRules.Range * 2f, sightBlockingLayers)
                    : InteractionRules.CanReach(grid, unit.GridPosition, cannon.GridPosition);
                if (reachable && distance < bestDistance)
                {
                    best = cannon;
                    bestDistance = distance;
                }
            }
            return best;
        }
    }
}
