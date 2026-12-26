using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Vision
{
    /// <summary>
    /// Règles du brouillard de guerre (GameDesign, section « Brouillard de guerre »), sans dépendance à la scène :
    /// un personnage est vu par l'escouade si au moins un soldat le voit (ligne de vue, distance de vue de 20 cases).
    /// </summary>
    public static class VisionRules
    {
        /// <summary>Distance de vue des soldats, en cases (validée : 20, comme la portée des fusils).</summary>
        public const float DefaultVisionRangeInCells = 20f;

        /// <summary>
        /// Case depuis laquelle le personnage voit et est vu : celle où se trouve son modèle.
        /// Pendant un déplacement, c'est la dernière case atteinte (Unit.GridPosition est déjà la destination).
        /// </summary>
        public static GridPosition GetVisionCell(TacticalGrid grid, Unit unit)
        {
            return grid.WorldToGrid(unit.transform.position);
        }

        /// <summary>Vrai si au moins un des observateurs voit la case cible.</summary>
        public static bool IsCellSeenByAny(TacticalGrid grid, IReadOnlyList<GridPosition> observerCells, GridPosition targetCell,
            float rangeInCells, LayerMask sightBlockingLayers)
        {
            for (int i = 0; i < observerCells.Count; i++)
            {
                if (TargetFinder.CanSeeFrom(grid, observerCells[i], targetCell, rangeInCells, sightBlockingLayers))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Index d'une case dans un tableau de cases vues (seenCells) : numéro de la case dans la grille, étages compris.</summary>
        public static int GetCellIndex(TacticalGrid grid, GridPosition cell)
        {
            return grid.GetCellIndex(cell);
        }

        /// <summary>
        /// Remplit seenCells (taille grid.CellIndexCount, index GetCellIndex) : vrai pour chaque case avec un sol qu'au moins
        /// un observateur voit (un personnage qui s'y tiendrait serait vu). Seules les cases à portée sont testées.
        /// Les cases montrées par une balise de détection (étape 90) s'y ajoutent, même derrière un mur.
        /// Retourne true si le résultat diffère du contenu précédent du tableau.
        /// </summary>
        public static bool ComputeSeenCells(TacticalGrid grid, IReadOnlyList<GridPosition> observerCells, float rangeInCells,
            LayerMask sightBlockingLayers, bool[] seenCells, bool[] scratch, IReadOnlyList<FieldDevice> devices = null)
        {
            System.Array.Clear(scratch, 0, scratch.Length);
            int reach = Mathf.CeilToInt(rangeInCells);
            for (int o = 0; o < observerCells.Count; o++)
            {
                GridPosition observer = observerCells[o];
                int minX = Mathf.Max(0, observer.X - reach), maxX = Mathf.Min(grid.Width - 1, observer.X + reach);
                int minZ = Mathf.Max(0, observer.Z - reach), maxZ = Mathf.Min(grid.Depth - 1, observer.Z + reach);
                for (int z = minZ; z <= maxZ; z++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        // Le sol, et le toit au-dessus s'il y en a un (étape 40b).
                        for (int level = 0; level < TacticalGrid.LevelCount; level++)
                        {
                            var cell = new GridPosition(x, z, level);
                            if (!grid.TryGetCell(cell, out GridCell gridCell) || !gridCell.HasGround)
                            {
                                continue; // pas de toit, ou sans sol
                            }
                            int index = GetCellIndex(grid, cell);
                            if (!scratch[index])
                            {
                                scratch[index] = TargetFinder.CanSeeFrom(grid, observer, cell, rangeInCells, sightBlockingLayers);
                            }
                        }
                    }
                }
            }

            AddScannedCells(grid, devices, scratch);

            bool changed = false;
            for (int i = 0; i < seenCells.Length; i++)
            {
                if (seenCells[i] != scratch[i])
                {
                    seenCells[i] = scratch[i];
                    changed = true;
                }
            }
            return changed;
        }

        private static void AddScannedCells(TacticalGrid grid, IReadOnlyList<FieldDevice> devices, bool[] seenCells)
        {
            for (int d = 0; devices != null && d < devices.Count; d++)
            {
                FieldDevice device = devices[d];
                if (device.Kind != FieldDeviceKind.Scanner)
                {
                    continue;
                }
                for (int z = Mathf.Max(0, device.Cell.Z - device.Radius); z <= Mathf.Min(grid.Depth - 1, device.Cell.Z + device.Radius); z++)
                {
                    for (int x = Mathf.Max(0, device.Cell.X - device.Radius); x <= Mathf.Min(grid.Width - 1, device.Cell.X + device.Radius); x++)
                    {
                        for (int level = 0; level < TacticalGrid.LevelCount; level++)
                        {
                            var cell = new GridPosition(x, z, level);
                            if (grid.TryGetCell(cell, out GridCell gridCell) && gridCell.HasGround)
                            {
                                seenCells[GetCellIndex(grid, cell)] = true;
                            }
                        }
                    }
                }
            }
        }
    }
}
