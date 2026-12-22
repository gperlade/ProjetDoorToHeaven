using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Règles de la vigilance (logique pure, testée). GameDesign, section « Vigilance » :
    /// cône de 90° orienté par le joueur, jusqu'à la portée de l'arme ; tir de réaction avec un malus de 15.
    /// </summary>
    public static class OverwatchRules
    {
        /// <summary>Ouverture totale du cône surveillé par défaut, en degrés (réglable dans OverwatchSettings).</summary>
        public const float ConeAngleDegrees = 90f;

        /// <summary>Malus de chance de toucher d'un tir de réaction par défaut (réglable dans OverwatchSettings).</summary>
        public const int ReactionShotPenalty = 15;

        /// <summary>
        /// Vrai si le point est dans le cône : à plat (la hauteur est ignorée), à moins de range mètres de l'origine,
        /// et à au plus la moitié de l'ouverture de la direction surveillée. Un point confondu avec l'origine est dedans.
        /// </summary>
        public static bool IsInCone(Vector3 origin, Vector3 direction, float coneAngleDegrees, float range, Vector3 point)
        {
            Vector3 offset = point - origin;
            offset.y = 0f;
            float sqrDistance = offset.sqrMagnitude;
            if (sqrDistance > range * range)
            {
                return false;
            }
            if (sqrDistance < 0.0001f)
            {
                return true;
            }

            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
            {
                return false; // pas de direction : rien n'est surveillé
            }

            // Petite tolérance pour qu'un point exactement sur le bord compte comme dedans.
            return Vector3.Angle(direction, offset) <= coneAngleDegrees * 0.5f + 0.01f;
        }

        /// <summary>
        /// Vrai si un soldat surveillant dans cette direction voit la case : dans le cône, à portée,
        /// et en ligne de vue (des pieds du soldat aux pieds d'un personnage sur la case, comme pour un tir).
        /// </summary>
        public static bool IsCellWatched(TacticalGrid grid, Unit watcher, Vector3 direction, float coneAngleDegrees, float rangeInCells,
            GridPosition cell, LayerMask sightBlockingLayers)
        {
            if (grid == null || watcher == null)
            {
                return false;
            }

            Vector3 watcherFeet = grid.GridToWorld(watcher.GridPosition);
            Vector3 cellFeet = grid.GridToWorld(cell);
            return IsInCone(watcherFeet, direction, coneAngleDegrees, rangeInCells * grid.CellSize, cellFeet)
                && LineOfSight.HasLineOfSight(watcherFeet, cellFeet, sightBlockingLayers);
        }
    }
}
