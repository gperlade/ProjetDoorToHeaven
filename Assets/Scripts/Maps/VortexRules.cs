using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Vortex instable (étape 142) : quand une porte des étoiles s'ouvre, il jaillit devant l'anneau et emporte tout ce qui s'y trouve.
    /// Cases touchées, logique pure et testable.
    /// </summary>
    public static class VortexRules
    {
        /// <summary>Cases de chaque côté du milieu de l'anneau (largeur totale : 3).</summary>
        public const int HalfWidth = 1;
        /// <summary>Cases devant l'anneau.</summary>
        public const int Depth = 3;

        /// <summary>Cases du sol emportées par le vortex d'une porte posée en gate et tournée vers facing.</summary>
        public static List<Vector2Int> GetCells(Vector2Int gate, CardinalDirection facing)
        {
            (int dx, int dz) = MapLayout.GetOffset(facing);
            var cells = new List<Vector2Int>();
            for (int distance = 1; distance <= Depth; distance++)
            {
                for (int side = -HalfWidth; side <= HalfWidth; side++)
                {
                    cells.Add(gate + new Vector2Int(dx * distance + dz * side, dz * distance + dx * side));
                }
            }
            return cells;
        }
    }
}
