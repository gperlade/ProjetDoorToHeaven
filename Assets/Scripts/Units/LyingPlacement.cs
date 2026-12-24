using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Placement d'un corps couché (soldat à terre ou mort), logique pure et testable.
    /// L'animation de mort fait tomber le personnage vers l'avant : sans correction, le corps finit presque entièrement
    /// sur la case voisine, et dans le mur ou le rocher si le personnage faisait face à sa couverture.
    /// On choisit donc l'orientation du modèle (8 directions ; les diagonales gardent le corps sur sa case)
    /// et on le décale pour que le milieu du corps soit au centre de la case, au-dessus du sol.
    /// </summary>
    public static class LyingPlacement
    {
        /// <summary>Marge au-dessus du sol pour les points du corps (os : le milieu des membres), en mètres.</summary>
        public const float GroundClearance = 0.05f;

        /// <summary>Soulèvement maximal du corps (au-delà, il flotterait), en mètres.</summary>
        public const float MaxLift = 0.5f;

        /// <summary>Résultat : orientation du modèle (degrés autour de l'axe vertical) et décalage du modèle par rapport aux pieds du personnage.</summary>
        public readonly struct Result
        {
            public readonly float Yaw;
            public readonly Vector3 Offset;

            public Result(float yaw, Vector3 offset)
            {
                Yaw = yaw;
                Offset = offset;
            }
        }

        /// <summary>
        /// Choisit l'orientation et le décalage du corps couché.
        /// </summary>
        /// <param name="grid">Grille tactique (null : on garde l'orientation actuelle, corps centré).</param>
        /// <param name="feetPosition">Position du personnage (centre de sa case, sur le sol).</param>
        /// <param name="currentYaw">Orientation actuelle du modèle, en degrés.</param>
        /// <param name="lyingPoints">
        /// Points du corps à la fin de l'animation de mort, dans le repère du modèle : [0] tête, [1] milieu des pieds,
        /// puis d'autres points facultatifs (mains).
        /// </param>
        public static Result Choose(TacticalGrid grid, Vector3 feetPosition, float currentYaw, IReadOnlyList<Vector3> lyingPoints)
        {
            if (lyingPoints == null || lyingPoints.Count < 2)
            {
                return new Result(currentYaw, Vector3.zero);
            }

            Vector3 head = lyingPoints[0];
            Vector3 feet = lyingPoints[1];
            Vector3 center = (head + feet) * 0.5f;
            Vector3 axis = head - feet;
            axis.y = 0f;
            float axisAngle = axis.sqrMagnitude > 0.0001f ? Mathf.Atan2(axis.x, axis.z) * Mathf.Rad2Deg : 0f;

            if (grid == null)
            {
                return new Result(currentYaw, Centered(currentYaw, center));
            }

            float bestScore = float.MaxValue;
            float bestYaw = currentYaw;
            for (int i = 0; i < 8; i++)
            {
                float direction = 45f + i * 45f; // diagonales d'abord (45°, 135°…), puis les côtés
                float yaw = Mathf.Repeat(direction - axisAngle, 360f);
                float score = Score(grid, feetPosition, yaw, center, lyingPoints);
                // À score égal : le moins de rotation possible, pour une chute naturelle.
                score += Mathf.Abs(Mathf.DeltaAngle(currentYaw, yaw)) / 180f * 0.05f;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestYaw = yaw;
                }
            }

            Vector3 offset = Centered(bestYaw, center);
            offset.y = GetLift(grid, feetPosition, bestYaw, offset, lyingPoints);
            return new Result(bestYaw, offset);
        }

        /// <summary>Décalage horizontal qui amène le milieu du corps au-dessus des pieds (centre de la case).</summary>
        private static Vector3 Centered(float yaw, Vector3 center)
        {
            Vector3 rotated = Quaternion.Euler(0f, yaw, 0f) * new Vector3(center.x, 0f, center.z);
            return -rotated;
        }

        /// <summary>
        /// Coût d'une orientation : 0 pour un point sur la case du personnage, 0,1 sur une case voisine au même niveau,
        /// davantage sur une case plus haute ou plus basse, beaucoup sur un obstacle, une case sans sol ou un autre personnage.
        /// </summary>
        private static float Score(TacticalGrid grid, Vector3 feetPosition, float yaw, Vector3 center, IReadOnlyList<Vector3> points)
        {
            GridPosition own = grid.WorldToGrid(feetPosition);
            Vector3 modelPosition = feetPosition + Centered(yaw, center);
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            float score = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 world = modelPosition + rotation * points[i];
                GridPosition position = grid.WorldToGrid(world);
                if (position == own)
                {
                    continue;
                }
                if (!grid.TryGetCell(position, out GridCell cell) || !cell.HasGround)
                {
                    score += 2f;
                    continue;
                }
                if (cell.HasObstacle || cell.IsLiquid) // étape 40c : le corps ne s'allonge pas au-dessus de l'eau ou de la lave
                {
                    score += 1.5f;
                    continue;
                }
                score += 0.1f + Mathf.Abs(cell.SurfaceHeight - feetPosition.y);
                if (cell.IsOccupied)
                {
                    score += 0.3f;
                }
            }
            return score;
        }

        /// <summary>Soulèvement nécessaire pour qu'aucun point du corps ne soit sous le sol de sa case (plafonné à MaxLift).</summary>
        private static float GetLift(TacticalGrid grid, Vector3 feetPosition, float yaw, Vector3 offset, IReadOnlyList<Vector3> points)
        {
            Vector3 modelPosition = feetPosition + offset;
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            float lift = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 world = modelPosition + rotation * points[i];
                if (!grid.TryGetCell(grid.WorldToGrid(world), out GridCell cell) || !cell.HasGround || cell.HasObstacle)
                {
                    continue; // pas de hauteur de sol connue sous un obstacle
                }
                lift = Mathf.Max(lift, cell.SurfaceHeight + GroundClearance - world.y);
            }
            return Mathf.Min(lift, MaxLift);
        }
    }
}
