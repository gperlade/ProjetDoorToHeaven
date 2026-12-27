using System;
using System.Collections.Generic;
using DoorToHeaven.Objectives;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>Mission d'escorte (étape 154) : place des anneaux qui attendent l'émissaire.</summary>
    public static partial class MapGenerator
    {
        private sealed partial class Generation
        {
            /// <summary>
            /// Une place de 3 × 3 cases à ciel ouvert, plate et sans obstacle, au bout du chemin : dans le dernier cinquième des distances de marche
            /// possibles, à l'écart des ennemis postés. Rien n'est posé sur la grille : la plateforme est au ras du sol.
            /// </summary>
            private void PlaceEscortRings()
            {
                ComputeDistances();
                var options = new List<(Vector2Int cell, int distance)>();
                int farthest = 0;
                for (int pass = 0; pass < 3 && options.Count == 0; pass++) // ensuite même près d'un ennemi, puis (vaisseau) n'importe quelle case libre
                {
                    for (int z = 1; z < depth - 1; z++)
                    {
                        for (int x = 1; x < width - 1; x++)
                        {
                            var cell = new Vector2Int(x, z);
                            if (distances[x, z] > 0 && (pass < 2 ? IsRingPlace(x, z) : IsFreeCell(x, z)) && (pass > 0 || !IsNearEnemy(cell)))
                            {
                                options.Add((cell, distances[x, z]));
                                farthest = Math.Max(farthest, distances[x, z]);
                            }
                        }
                    }
                }
                if (options.Count == 0)
                {
                    throw new InvalidOperationException($"Aucune place pour les anneaux de l'escorte (graine {seed}).");
                }
                int nearest = Math.Max(Math.Min(EscortRules.MinDistance, farthest), Mathf.FloorToInt(farthest * EscortRules.FarShare));
                options.RemoveAll(option => option.distance < nearest);
                (Vector2Int chosen, int distance) = options[new MapRandom(unchecked(seed * 109 + 733)).Next(0, options.Count)];
                Layout.SetObjective(chosen.x, chosen.y, MapLayout.EmptySymbol, distance);
            }

            private bool IsFreeCell(int x, int z)
            {
                return IsWalkable(x, z) && !enemyCells[x, z] && Layout.GetObject(x, z) == MapLayout.EmptySymbol && !Layout.IsDeploymentCell(x, z);
            }

            private bool IsRingPlace(int centerX, int centerZ)
            {
                const int radius = RingPadRules.Radius;
                float height = Height(centerX, centerZ);
                for (int dz = -radius; dz <= radius; dz++)
                {
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        int x = centerX + dx, z = centerZ + dz;
                        if (!IsOpenGround(x, z, height) || Layout.GetObject(x, z) != MapLayout.EmptySymbol || Layout.IsDeploymentCell(x, z))
                        {
                            return false;
                        }
                    }
                }
                return true;
            }
        }
    }
}
