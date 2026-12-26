using System;
using System.Collections.Generic;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>Réglages du planeur de la mort (étape 68), dans EnemyForces.asset.</summary>
    [Serializable]
    public sealed class GliderSettings
    {
        [Tooltip("Premier niveau de menace où un planeur peut patrouiller (1 : début de campagne, 8 : fin).")]
        [Range(EnemyForceRules.MinLevel, EnemyForceRules.MaxLevel)] public int minLevel = 3;
        [Tooltip("Chance qu'une mission ait un planeur, en % (0 : jamais).")]
        [Range(0, 100)] public int chance = 30;
        [Tooltip("Passages au plus dans une mission.")]
        [Range(1, 6)] public int passes = 3;
        [Tooltip("Dégâts d'un passage.")]
        [Range(1, 10)] public int damage = 3;
        [Tooltip("Dégâts d'un passage à partir du niveau de menace 6.")]
        [Range(1, 10)] public int heavyDamage = 4;
        [Tooltip("Tours de répit entre deux passages.")]
        [Range(0, 5)] public int restTurns = 2;
    }

    /// <summary>
    /// Planeur de la mort (étape 68), logique pure testée : dans quelles missions, quelle bande de terrain il mitraille.
    /// Le déroulé est dans GliderController.
    /// </summary>
    public static class GliderRules
    {
        /// <summary>Tirs d'un passage : chacun couvre 3 × 3 cases, l'un après l'autre (une bande de 12 × 3 cases).</summary>
        public const int ShotCount = 4;
        public const int ShotSize = 3;
        public const int StripLength = ShotCount * ShotSize;

        /// <summary>Passages prévus dans cette mission (0 : pas de planeur). Toujours le même résultat pour la même carte.</summary>
        public static int GetPassCount(GliderSettings settings, MissionType type, int level, int seed)
        {
            if (settings == null || type == MissionType.Defense || type == MissionType.BaseDefense // les vagues suffisent ; la base est sous terre
                || EnemyForceRules.ClampLevel(level) < settings.minLevel)
            {
                return 0;
            }
            return new MapRandom(unchecked(seed * 67 + 401)).Next(0, 100) < settings.chance ? settings.passes : 0;
        }

        public static int GetDamage(GliderSettings settings, int level)
        {
            return EnemyForceRules.ClampLevel(level) >= ReinforcementRules.HeavyMinLevel ? settings.heavyDamage : settings.damage;
        }

        /// <summary>
        /// Bande mitraillée : celle qui touche le plus de soldats exposés, dans la longueur ou dans la largeur de la carte.
        /// Retourne false si aucun soldat n'est exposé (tous à l'abri d'un toit) : le planeur ne passe pas.
        /// </summary>
        public static bool TryChooseStrip(IReadOnlyList<Vector2Int> exposedSoldiers, int width, int depth, MapRandom random, out RectInt strip)
        {
            strip = default;
            float bestScore = 0f;
            foreach (Vector2Int soldier in exposedSoldiers)
            {
                for (int side = 0; side < ShotSize; side++)
                {
                    for (int shot = 0; shot < ShotCount; shot++)
                    {
                        int back = shot * ShotSize + 1;
                        Consider(Clamp(soldier.x - back, soldier.y - side, StripLength, ShotSize, width, depth), exposedSoldiers, random, ref bestScore, ref strip);
                        Consider(Clamp(soldier.x - side, soldier.y - back, ShotSize, StripLength, width, depth), exposedSoldiers, random, ref bestScore, ref strip);
                    }
                }
            }
            return bestScore > 0f;
        }

        private static RectInt Clamp(int x, int z, int sizeX, int sizeZ, int width, int depth)
        {
            return new RectInt(Mathf.Clamp(x, 0, Mathf.Max(0, width - sizeX)), Mathf.Clamp(z, 0, Mathf.Max(0, depth - sizeZ)), sizeX, sizeZ);
        }

        private static void Consider(RectInt candidate, IReadOnlyList<Vector2Int> soldiers, MapRandom random, ref float bestScore, ref RectInt best)
        {
            float score = 0.5f * random.NextFloat(); // au hasard entre deux bandes qui touchent autant de soldats
            int hit = 0;
            for (int i = 0; i < soldiers.Count; i++)
            {
                hit += candidate.Contains(soldiers[i]) ? 1 : 0;
            }
            if (hit > 0 && hit + score > bestScore)
            {
                bestScore = hit + score;
                best = candidate;
            }
        }

        /// <summary>Cases de la bande où l'on est exposé : les bâtiments et leurs toits protègent. covered : vrai pour une colonne couverte.</summary>
        public static List<Vector2Int> GetZone(RectInt strip, TacticalGrid grid, Func<int, int, bool> covered)
        {
            var cells = new List<Vector2Int>();
            foreach (Vector2Int cell in strip.allPositionsWithin)
            {
                if (grid.IsInsideColumn(cell.x, cell.y) && !covered(cell.x, cell.y))
                {
                    cells.Add(cell);
                }
            }
            return cells;
        }

        /// <summary>Carré de 3 × 3 cases touché par ce tir (0 à ShotCount − 1), dans le sens du vol.</summary>
        public static RectInt GetShot(RectInt strip, int shot)
        {
            return strip.width > strip.height
                ? new RectInt(strip.xMin + shot * ShotSize, strip.yMin, ShotSize, ShotSize)
                : new RectInt(strip.xMin, strip.yMin + shot * ShotSize, ShotSize, ShotSize);
        }
    }
}
