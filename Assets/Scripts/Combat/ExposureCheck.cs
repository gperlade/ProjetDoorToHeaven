using System.Collections.Generic;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// « À découvert » (étape 173) : quels ennemis déjà repérés pourraient tirer sur ce soldat sans qu'aucune couverture ne le protège d'eux,
    /// sur la case où il est ou sur celle où il irait. Mêmes règles que le tir (ligne de vue, portée de l'arme, CoverEvaluator).
    /// Les ennemis que le joueur ne voit pas ne sont jamais comptés : l'aide ne trahit personne.
    /// </summary>
    public static class ExposureCheck
    {
        /// <summary>Remplit results (vidée d'abord). Un véhicule n'a jamais de couverture : rien à signaler pour lui. Un soldat voilé n'est pas visé.</summary>
        public static void Collect(TacticalGrid grid, Unit soldier, GridPosition cell, IReadOnlyList<Unit> enemies, LayerMask sightBlockingLayers, List<Unit> results)
        {
            results.Clear();
            if (grid == null || soldier == null || soldier.IsVehicle || UnitVeil.IsVeiled(soldier))
            {
                return;
            }
            for (int i = 0; i < enemies.Count; i++)
            {
                Unit enemy = enemies[i];
                if (CanThreaten(enemy, out float range) && CoverEvaluator.GetCover(grid, cell, enemy.GridPosition) == CoverLevel.None
                    && TargetFinder.CanSeeFrom(grid, enemy.GridPosition, cell, range, sightBlockingLayers))
                {
                    results.Add(enemy);
                }
            }
        }

        /// <summary>Ennemi repéré, en état de se battre, avec une arme qui tire.</summary>
        internal static bool CanThreaten(Unit enemy, out float range)
        {
            range = 0f;
            if (!TargetFinder.IsInPlay(enemy) || enemy.IsHacked || UnitStun.IsStunned(enemy) || UnitCloak.IsHidden(enemy)
                || !UnitVisibility.IsVisibleToPlayer(enemy) || !enemy.TryGetComponent(out Combatant combatant))
            {
                return false;
            }
            range = combatant.ShotRangeInCells;
            return range > 0f;
        }
    }
}
