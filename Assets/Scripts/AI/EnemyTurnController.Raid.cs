using System;
using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Suite d'EnemyTurnController : la rafle dans un village (étape 105). À la plupart des tours ennemis, l'un d'eux va chercher l'habitant
    /// le plus proche et l'emmène. Ceux qui n'ont pas encore vu l'escouade y vont d'abord ; ceux qui se battent n'y vont que si un habitant est à
    /// portée immédiate. Les autres jouent leur tour normal.
    /// </summary>
    public sealed partial class EnemyTurnController
    {
        /// <summary>Un ennemi en alerte n'est choisi qu'à défaut d'un autre : écart ajouté à sa distance, en cases.</summary>
        private const int AlertedRaiderPenalty = 1000;

        private EvacuationObjective raidObjective;
        private int raidLevel = 1;
        private readonly HashSet<Unit> raiders = new HashSet<Unit>();

        /// <summary>Prévient qu'un ennemi emmène un habitant, juste avant.</summary>
        public event Action<Unit> VillagerTakenAnnounced;

        /// <summary>Habitants à emmener et niveau de menace, donnés au lancement par MissionMapBuilder.</summary>
        public void SetRaid(EvacuationObjective objective, int threatLevel)
        {
            raidObjective = objective;
            raidLevel = threatLevel;
        }

        private IEnumerator PlayRaid()
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid == null)
            {
                yield break;
            }
            int count = EvacuationRules.GetTaken(raidLevel, turnManager.TurnNumber);
            raiders.Clear();
            for (int i = 0; i < count && raidObjective.Remaining > 0; i++)
            {
                if (!TryChooseRaider(grid, out Unit raider, out Villager villager))
                {
                    break;
                }
                raiders.Add(raider);
                yield return PlayRaider(grid, raider, villager);
                if (!IsEnemyPhase)
                {
                    yield break;
                }
            }
            if (raiders.Count > 0)
            {
                awareness.CheckForVisibleSoldiers(); // en chemin, ils ont pu voir l'escouade
            }
        }

        /// <summary>L'ennemi et l'habitant les plus proches l'un de l'autre, à pied.</summary>
        private bool TryChooseRaider(TacticalGrid grid, out Unit raider, out Villager villager)
        {
            raider = null;
            villager = null;
            int best = int.MaxValue;
            foreach (Unit enemy in awareness.Enemies)
            {
                if (raiders.Contains(enemy) || !CanRaid(enemy, out UnitMovement movement, out UnitActionPoints points))
                {
                    continue;
                }
                bool alerted = awareness.IsEnemyAlerted(enemy);
                int reach = points.Current >= 2 ? movement.MovementRange : 0; // un déplacement, puis l'enlèvement
                pathfinder.ComputeReachableArea(grid, enemy.GridPosition, alerted ? Mathf.Max(1, reach) : AssaultSearchSteps, 1, assaultArea);
                foreach (Villager candidate in raidObjective.Villagers)
                {
                    if (candidate.State != VillagerState.Waiting || candidate.Infiltrator != null || !TryFindContact(grid, enemy.GridPosition, candidate.Cell, out _, out int distance)
                        || (alerted && distance > reach))
                    {
                        continue;
                    }
                    int score = distance + (alerted ? AlertedRaiderPenalty : 0);
                    if (score < best)
                    {
                        best = score;
                        raider = enemy;
                        villager = candidate;
                    }
                }
            }
            return raider != null;
        }

        private bool CanRaid(Unit enemy, out UnitMovement movement, out UnitActionPoints points)
        {
            movement = null;
            points = null;
            EnemyTypeData type = UnitEnemyType.GetData(enemy);
            return TargetFinder.IsInPlay(enemy) && !UnitStun.IsStunned(enemy) && (type == null || !type.IsStationary) && !enemy.TryGetComponent(out UnitCloak _)
                && (reinforcements == null || !reinforcements.HasJustArrived(enemy)) && UnitSuppression.GetPenalty(enemy) <= 0
                && enemy.TryGetComponent(out movement) && enemy.TryGetComponent(out points) && points.Current > 0;
        }

        /// <summary>Case la plus proche (dans assaultArea, calculée depuis from) d'où l'on touche cette cible ; distance 0 : il y est déjà.</summary>
        private bool TryFindContact(TacticalGrid grid, GridPosition from, GridPosition target, out GridPosition contact, out int distance)
        {
            contact = from;
            distance = 0;
            if (InteractionRules.CanReach(grid, from, target))
            {
                return true;
            }
            distance = int.MaxValue;
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    var cell = new GridPosition(target.X + dx, target.Z + dz, target.Level);
                    int steps = assaultArea.GetDistance(cell);
                    if (steps > 0 && steps < distance && InteractionRules.CanReach(grid, cell, target))
                    {
                        distance = steps;
                        contact = cell;
                    }
                }
            }
            return distance < int.MaxValue;
        }

        private IEnumerator PlayRaider(TacticalGrid grid, Unit enemy, Villager villager)
        {
            enemy.TryGetComponent(out UnitMovement movement);
            enemy.TryGetComponent(out UnitActionPoints points);
            if (!InteractionRules.CanReach(grid, enemy.GridPosition, villager.Cell))
            {
                pathfinder.ComputeReachableArea(grid, enemy.GridPosition, AssaultSearchSteps, 1, assaultArea);
                if (!TryFindContact(grid, enemy.GridPosition, villager.Cell, out GridPosition contact, out _) || !assaultArea.TryGetPath(contact, assaultPath)
                    || !TryAdvanceAlong(grid, enemy, movement, points.Current, out GridPosition destination))
                {
                    yield break;
                }
                Debug.Log(LogPrefix + $"{enemy.DisplayName} court vers un villageois, en {destination}.", enemy);
                yield return MoveEnemy(enemy, movement, points, destination);
                if (!lastMoveSucceeded || !IsEnemyPhase || !TargetFinder.IsInPlay(enemy))
                {
                    yield break; // arrêté par un tir de réaction
                }
            }
            if (villager.State != VillagerState.Waiting || !InteractionRules.CanReach(grid, enemy.GridPosition, villager.Cell)
                || !points.CanSpend(MeleeRules.ActionCost))
            {
                yield break;
            }

            // Comme dans XCOM, la caméra montre chaque enlèvement, même loin de l'escouade.
            vision?.Reveal(enemy);
            cameraController?.FocusOn(villager.transform.position);
            VillagerTakenAnnounced?.Invoke(enemy);
            yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
            if (!IsEnemyPhase || !TargetFinder.IsInPlay(enemy) || !points.TrySpend(MeleeRules.ActionCost))
            {
                yield break;
            }
            raidObjective.Take(villager);
            yield return new WaitForSeconds(behavior.DelayAfterShot);
        }
    }
}
