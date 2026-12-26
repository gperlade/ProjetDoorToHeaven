using System;
using UnityEngine;

namespace DoorToHeaven.CameraSystem
{
    /// <summary>Réglage « Caméra d'action » des options (étape 110). Valeurs sauvegardées : ne pas les renuméroter.</summary>
    public enum ActionCameraMode
    {
        Never = 0,
        /// <summary>Coup critique, ou cible mise hors de combat.</summary>
        Highlights = 1,
        Always = 2
    }

    /// <summary>
    /// Caméra d'action (étape 110), sans Unity à part les vecteurs : quand la montrer, et où la placer derrière l'épaule du tireur. La place est
    /// essayée de la plus proche à la plus haute ; la première d'où l'on voit le tireur et sa cible est gardée.
    /// </summary>
    public static class ActionCameraRules
    {
        /// <summary>Durée du plan, à la vitesse ×1.</summary>
        public const float Duration = 1.3f;
        /// <summary>Hauteur des épaules du tireur et du torse de la cible, au-dessus de leurs pieds.</summary>
        public const float ShoulderHeight = 1.5f;
        public const float ChestHeight = 1.1f;
        /// <summary>En dessous de cette distance, les deux personnages ne tiennent pas dans l'image.</summary>
        public const float MinDistance = 1.8f;

        /// <summary>Places essayées : côté (positif : à droite), hauteur au-dessus des pieds, recul.</summary>
        private static readonly Vector3[] Offsets =
        {
            new Vector3(0.9f, 2.1f, -2.3f), new Vector3(-0.9f, 2.1f, -2.3f),
            new Vector3(1.4f, 3.0f, -3.2f), new Vector3(-1.4f, 3.0f, -3.2f),
            new Vector3(0.6f, 4.6f, -4.2f)
        };

        /// <summary>Faut-il montrer ce tir ? isVisible : le joueur voit le tireur et la cible (un ennemi caché le reste).</summary>
        public static bool ShouldPlay(ActionCameraMode mode, bool isVisible, bool isCritical, bool isTargetOut)
        {
            return isVisible && (mode == ActionCameraMode.Always || (mode == ActionCameraMode.Highlights && (isCritical || isTargetOut)));
        }

        /// <summary>Cherche une place. isClear(a, b) : rien ne cache b depuis a. Faux si aucune ne convient.</summary>
        public static bool TryPlace(Vector3 shooterFeet, Vector3 targetFeet, Func<Vector3, Vector3, bool> isClear, out Vector3 position,
            out Quaternion rotation, out float fieldOfView)
        {
            position = default;
            rotation = Quaternion.identity;
            fieldOfView = 0f;
            Vector3 flat = targetFeet - shooterFeet;
            flat.y = 0f;
            float distance = flat.magnitude;
            if (distance < MinDistance)
            {
                return false;
            }
            Quaternion facing = Quaternion.LookRotation(flat);
            Vector3 shoulder = shooterFeet + Vector3.up * ShoulderHeight, chest = targetFeet + Vector3.up * ChestHeight;
            foreach (Vector3 offset in Offsets)
            {
                Vector3 candidate = shooterFeet + facing * offset;
                if (isClear(shoulder, candidate) && isClear(candidate, chest))
                {
                    position = candidate;
                    rotation = Quaternion.LookRotation(chest - candidate);
                    fieldOfView = Mathf.Lerp(50f, 28f, Mathf.InverseLerp(4f, 20f, distance)); // une cible lointaine reste lisible
                    return true;
                }
            }
            return false;
        }
    }
}
