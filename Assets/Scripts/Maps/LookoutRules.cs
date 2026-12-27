using System.Collections.Generic;
using DoorToHeaven.Campaign;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Guetteur sur un toit (étape 103), logique pure testée : dans quelles missions il y en a un, lequel des gardes du site monte, et où.
    /// Ce n'est pas un ennemi de plus : un garde ordinaire prend de la hauteur (+10 de visée, rebord du toit comme couverture).
    /// </summary>
    public static class LookoutRules
    {
        public const int MinLevel = 2;
        /// <summary>Distance minimale, en cases, entre le guetteur et la zone d'arrivée : il ne voit pas l'escouade arriver.</summary>
        public const int MinArrivalDistance = 14;
        /// <summary>Groupe qui garde le site ; son premier membre est son chef, il reste en bas.</summary>
        private const int SiteGroup = 1;
        private const float DistanceWeight = 0.15f;
        private const float EdgeBonus = 2f;

        /// <summary>Types qui savent tenir un toit : armés à distance et ordinaires.</summary>
        private static readonly string[] LookoutKeys = { "jaffa", "zat", "elite" };

        /// <summary>Un guetteur dans cette mission ? D'après sa graine. Les mêmes missions que les canons : l'ennemi tient le terrain.</summary>
        public static bool Draw(MissionPlan plan, int chance)
        {
            if (!CannonRules.IsPossible(plan) || plan.threatLevel < MinLevel)
            {
                return false;
            }
            var random = new MapRandom(unchecked(plan.seed * 89 + 631)); // suite à part : la carte et les ennemis ne changent pas
            return random.Next(0, 100) < chance;
        }

        /// <summary>
        /// Fait monter un garde du site sur un toit plat qui a une échelle, du côté de l'arrivée. Faux, sans rien changer, si le site n'a pas de tel
        /// toit ou pas de garde qui convient.
        /// </summary>
        public static bool TryPlace(MapLayout layout, int seed)
        {
            if (layout == null || !TryChooseGuard(layout, out EnemyStart guard) || !TryChooseCell(layout, new MapRandom(unchecked(seed * 97 + 19)), out Vector2Int cell))
            {
                return false;
            }
            layout.MoveEnemy(guard.Letter, cell.x, cell.y, 1);
            return true;
        }

        /// <summary>Le tireur d'élite s'il y en a un (étape 137), sinon le dernier garde du site qui convient, jamais le premier (le chef).</summary>
        private static bool TryChooseGuard(MapLayout layout, out EnemyStart guard)
        {
            guard = default;
            bool found = false, first = true;
            foreach (EnemyStart start in layout.EnemyStarts)
            {
                if (layout.GetEnemyGroup(start.Letter) != SiteGroup)
                {
                    continue;
                }
                string key = layout.GetEnemyTypeKey(start.Letter);
                if (key == SniperRules.Key)
                {
                    guard = start;
                    return true;
                }
                if (!first && System.Array.IndexOf(LookoutKeys, key) >= 0)
                {
                    guard = start;
                    found = true;
                }
                first = false;
            }
            return found;
        }

        private static bool TryChooseCell(MapLayout layout, MapRandom random, out Vector2Int best)
        {
            best = default;
            float bestScore = float.MinValue;
            foreach (MapStructure structure in layout.Structures)
            {
                if (structure.Roof != RoofKind.Flat || !structure.HasLadder || structure.IsEnclosure)
                {
                    continue;
                }
                for (int z = structure.Area.yMin; z < structure.Area.yMax; z++)
                {
                    for (int x = structure.Area.xMin; x < structure.Area.xMax; x++)
                    {
                        var cell = new Vector2Int(x, z);
                        // À l'étage d'une maison (étape 146) : derrière une fenêtre, sinon il ne verrait rien.
                        if (structure.HasUpperFloor && (!structure.HasUpperCell(x, z) || structure.UpperCrates.Contains(cell) || cell == structure.HatchTop
                            || !UpperFloorRules.HasWindow(structure, cell)))
                        {
                            continue;
                        }
                        float distance = GetArrivalDistance(layout.DeploymentCells, cell);
                        float score = random.NextFloat() - distance * DistanceWeight + (IsOnEdge(structure.Area, cell) ? EdgeBonus : 0f);
                        if (cell != structure.LadderTop && distance >= MinArrivalDistance && score > bestScore) // l'arrivée de l'échelle reste libre
                        {
                            bestScore = score;
                            best = cell;
                        }
                    }
                }
            }
            return bestScore > float.MinValue;
        }

        private static bool IsOnEdge(RectInt area, Vector2Int cell)
        {
            return cell.x == area.xMin || cell.x == area.xMax - 1 || cell.y == area.yMin || cell.y == area.yMax - 1;
        }

        private static float GetArrivalDistance(IReadOnlyList<Vector2Int> arrival, Vector2Int cell)
        {
            float nearest = float.MaxValue;
            for (int i = 0; i < arrival.Count; i++)
            {
                nearest = Mathf.Min(nearest, Vector2Int.Distance(arrival[i], cell));
            }
            return nearest;
        }
    }
}
