using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Ligne de vue entre deux personnages, testée par des rayons dans la scène.
    ///
    /// Pour imiter un soldat qui « se penche » hors de sa couverture, on lance jusqu'à 9 rayons :
    /// 3 points de départ au niveau des yeux du tireur (au centre, 40 cm à gauche, 40 cm à droite)
    /// vers 3 points sur la cible (au centre du corps, 40 cm à gauche, 40 cm à droite).
    /// La cible est visible si au moins un rayon n'est arrêté ni par le relief ni par un obstacle.
    /// Les personnages ne bloquent pas la vue (leur calque n'est pas dans blockingLayers).
    /// </summary>
    public static class LineOfSight
    {
        /// <summary>Hauteur des yeux au-dessus des pieds, en mètres.</summary>
        public const float EyeHeight = 1.6f;

        /// <summary>Hauteur visée sur la cible (milieu du corps), en mètres.</summary>
        public const float TargetHeight = 1.0f;

        /// <summary>Décalage latéral pour « se pencher », en mètres.</summary>
        public const float LeanOffset = 0.4f;

        private static readonly float[] LateralOffsets = { 0f, -LeanOffset, LeanOffset };

        /// <param name="shooterFeet">Position des pieds du tireur (centre de sa case, à la hauteur du sol).</param>
        /// <param name="targetFeet">Position des pieds de la cible.</param>
        /// <param name="blockingLayers">Calques qui arrêtent la vue : sol (relief) et obstacles.</param>
        public static bool HasLineOfSight(Vector3 shooterFeet, Vector3 targetFeet, LayerMask blockingLayers)
        {
            Vector3 flatDirection = targetFeet - shooterFeet;
            flatDirection.y = 0f;
            if (flatDirection.sqrMagnitude < 0.0001f)
            {
                // Même case ; ou l'un juste au-dessus de l'autre (étape 146) : le plancher les sépare.
                return Mathf.Abs(targetFeet.y - shooterFeet.y) < TargetHeight || !Physics.Linecast(shooterFeet + Vector3.up * EyeHeight,
                    targetFeet + Vector3.up * TargetHeight, blockingLayers, QueryTriggerInteraction.Ignore);
            }

            // Perpendiculaire horizontale à la direction du tir : la "gauche/droite" du tireur.
            Vector3 side = Vector3.Cross(Vector3.up, flatDirection.normalized);

            foreach (float shooterOffset in LateralOffsets)
            {
                Vector3 eye = shooterFeet + Vector3.up * EyeHeight + side * shooterOffset;
                foreach (float targetOffset in LateralOffsets)
                {
                    Vector3 aimPoint = targetFeet + Vector3.up * TargetHeight + side * targetOffset;
                    if (!Physics.Linecast(eye, aimPoint, blockingLayers, QueryTriggerInteraction.Ignore))
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
