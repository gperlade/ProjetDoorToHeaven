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
        [Tooltip("Étape 99 : points de coque. Les soldats en vigilance à ciel ouvert lui tirent dessus quand il passe.")]
        [Range(1, 40)] public int hull = 8;
        [Tooltip("Points de coque à partir du niveau de menace 6.")]
        [Range(1, 40)] public int heavyHull = 12;
        [Tooltip("Malus de précision contre le planeur, en plus de celui d'un tir de réaction.")]
        [Range(0, 50)] public int aimPenalty = 5;
        [Tooltip("Matériaux tirés de l'épave : naquadah (x) et trinium (y), si la zone est sécurisée.")]
        public Vector2Int wreck = new Vector2Int(3, 4);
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
            if (settings == null || MissionTypeRules.IsEnemyAttack(type) // les vagues suffisent ; la base est sous terre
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

        /// <summary>Points de coque du planeur de cette mission (étape 99).</summary>
        public static int GetHull(GliderSettings settings, int level)
        {
            return EnemyForceRules.ClampLevel(level) >= ReinforcementRules.HeavyMinLevel ? settings.heavyHull : settings.hull;
        }

        /// <summary>Distance en cases entre une case et la bande que le planeur survole (0 : dedans).</summary>
        public static float GetDistance(RectInt strip, int x, int z)
        {
            int dx = Mathf.Max(strip.xMin - x, 0, x - strip.xMax + 1);
            int dz = Mathf.Max(strip.yMin - z, 0, z - strip.yMax + 1);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Chance de toucher le planeur en plein vol : ni couverture ni hauteur, seulement le tireur, son arme et la vitesse de la cible.</summary>
        public static int GetHitChance(int aim, int weaponModifier, int reactionPenalty, int aimPenalty, int otherPenalties)
        {
            return Mathf.Clamp(aim + weaponModifier - reactionPenalty - aimPenalty - otherPenalties, MinHitChance, MaxHitChance);
        }

        private const int MinHitChance = 5;
        private const int MaxHitChance = 95;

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

        /// <summary>
        /// Cases de la bande où l'on est exposé, toits plats compris : dans chaque colonne, la case la plus haute, si elle est au grand air.
        /// </summary>
        public static List<GridPosition> GetZone(RectInt strip, TacticalGrid grid, Predicate<GridPosition> isOutside)
        {
            var cells = new List<GridPosition>();
            foreach (Vector2Int column in strip.allPositionsWithin)
            {
                GridPosition top = GetTop(grid, new GridPosition(column.x, column.y));
                if (grid.IsInside(top) && isOutside(top))
                {
                    cells.Add(top);
                }
            }
            return cells;
        }

        /// <summary>Case la plus haute de cette colonne : le toit plat ou l'étage, sinon le sol.</summary>
        public static GridPosition GetTop(TacticalGrid grid, GridPosition cell) => cell.WithLevel(grid.HasUpperLevel(cell.X, cell.Z) ? 1 : 0);

        /// <summary>Carré de 3 × 3 cases touché par ce tir (0 à ShotCount − 1), dans le sens du vol.</summary>
        public static RectInt GetShot(RectInt strip, int shot)
        {
            return strip.width > strip.height
                ? new RectInt(strip.xMin + shot * ShotSize, strip.yMin, ShotSize, ShotSize)
                : new RectInt(strip.xMin, strip.yMin + shot * ShotSize, ShotSize, ShotSize);
        }
    }
}
