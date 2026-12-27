using System.Collections.Generic;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using System;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>Ce qui empêche de lancer une grenade sur une case.</summary>
    public enum GrenadeTargetStatus
    {
        /// <summary>Lancer possible.</summary>
        Valid,

        /// <summary>Case hors de la grille ou sans sol.</summary>
        NoGround,

        /// <summary>Case trop loin (au-delà de la portée du lancer).</summary>
        OutOfRange,

        /// <summary>Le lanceur ne voit pas la case (pas de lancer par-dessus un mur).</summary>
        NotVisible,

        /// <summary>Un personnage ou un obstacle occupe la case, et l'objet a besoin d'une case libre (leurre, étape 90).</summary>
        Occupied
    }

    /// <summary>
    /// Règles de la grenade (logique pure, testée automatiquement). GameDesign, section « Arsenal » :
    /// lancer sur une case visible à portée, explosion en carré autour du point d'impact, au même étage : ni un plancher
    /// ni un toit ne la laissent passer.
    /// </summary>
    public static class GrenadeRules
    {
        /// <summary>Petite marge pour les arrondis : une case à exactement 10 cases est à portée.</summary>
        private const float RangeTolerance = 0.01f;

        /// <summary>Vrai si la case fait partie du carré d'explosion (rayon 1 : 3 × 3 cases), à l'étage où elle a lieu.</summary>
        public static bool IsInBlast(GridPosition center, int radius, GridPosition cell) => cell.Level == center.Level && IsInSquare(center, radius, cell);

        /// <summary>Même carré, à n'importe quel étage (balise de détection, tir venu du ciel).</summary>
        public static bool IsInSquare(GridPosition center, int radius, GridPosition cell)
        {
            return Mathf.Abs(cell.X - center.X) <= radius && Mathf.Abs(cell.Z - center.Z) <= radius;
        }

        /// <summary>
        /// Remplit results (vidée d'abord) avec les cases de la grille comprises dans l'explosion. isCellHit (tir venu du ciel) : tous les étages, mais
        /// seulement les cases qu'il accepte.
        /// </summary>
        public static void GetBlastCells(TacticalGrid grid, GridPosition center, int radius, List<GridPosition> results, Predicate<GridPosition> isCellHit = null)
        {
            results.Clear();
            radius = Mathf.Max(0, radius);
            for (int dz = -radius; dz <= radius; dz++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    for (int level = 0; level < TacticalGrid.LevelCount; level++)
                    {
                        var cell = new GridPosition(center.X + dx, center.Z + dz, level);
                        if (grid.IsInside(cell) && (isCellHit != null ? isCellHit(cell) : level == center.Level))
                        {
                            results.Add(cell);
                        }
                    }
                }
            }
        }

        /// <summary>Vrai si la case est à portée de lancer (distance à vol d'oiseau entre les centres des cases).</summary>
        public static bool IsInThrowRange(TacticalGrid grid, GridPosition from, GridPosition to, float rangeInCells)
        {
            Vector3 offset = grid.GetFlatCellCenter(to) - grid.GetFlatCellCenter(from);
            offset.y = 0f;
            float maxDistance = rangeInCells * grid.CellSize + RangeTolerance;
            return offset.sqrMagnitude <= maxDistance * maxDistance;
        }

        /// <summary>Peut-on lancer depuis la case "from" sur la case "target" ? Sinon, pourquoi.</summary>
        public static GrenadeTargetStatus CheckTarget(TacticalGrid grid, GridPosition from, GridPosition target, float rangeInCells,
            LayerMask sightBlockingLayers)
        {
            if (!grid.TryGetCell(target, out GridCell cell) || !cell.HasGround)
            {
                return GrenadeTargetStatus.NoGround;
            }
            if (!IsInThrowRange(grid, from, target, rangeInCells + MissionConditionRules.GetThrowBonus(MissionConditions.Current))) // étape 93
            {
                return GrenadeTargetStatus.OutOfRange;
            }
            if (target != from && !LineOfSight.HasLineOfSight(grid.GridToWorld(from), grid.GridToWorld(target), sightBlockingLayers))
            {
                return GrenadeTargetStatus.NotVisible;
            }
            return GrenadeTargetStatus.Valid;
        }

        /// <summary>Même question pour l'objet du lanceur : un leurre demande en plus une case libre (étape 90).</summary>
        public static GrenadeTargetStatus CheckTarget(TacticalGrid grid, GridPosition from, GridPosition target, GrenadeData data, LayerMask sightBlockingLayers)
        {
            GrenadeTargetStatus status = CheckTarget(grid, from, target, data.ThrowRange, sightBlockingLayers);
            if (status == GrenadeTargetStatus.Valid && FieldDeviceRules.NeedsFreeCell(data.Deploys)
                && (grid.IsOccupied(target) || grid.GetCell(target).HasObstacle))
            {
                return GrenadeTargetStatus.Occupied;
            }
            return status;
        }

        /// <summary>Texte affiché quand le lancer est impossible (vide si le lancer est possible).</summary>
        public static string Describe(GrenadeTargetStatus status)
        {
            switch (status)
            {
                case GrenadeTargetStatus.NoGround: return "Case impossible";
                case GrenadeTargetStatus.OutOfRange: return "Hors de portée";
                case GrenadeTargetStatus.NotVisible: return "Case non visible";
                case GrenadeTargetStatus.Occupied: return "Case occupée";
                default: return string.Empty;
            }
        }
    }
}
