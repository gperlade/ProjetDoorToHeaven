using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Réglages de la vigilance, enregistrés dans un fichier de données (Assets/Data/Soldiers/OverwatchSettings.asset).
    /// Modifiable dans l'Inspector, même pendant le jeu : les nouvelles valeurs servent dès le calcul suivant.
    /// Création d'un nouveau fichier : clic droit dans la fenêtre Project > Create > Door to Heaven > Overwatch Settings.
    /// </summary>
    [CreateAssetMenu(fileName = "OverwatchSettings", menuName = "Door to Heaven/Overwatch Settings")]
    public sealed class OverwatchSettings : ScriptableObject
    {
        private static OverwatchSettings defaultSettings;

        [Header("Règles")]
        [Tooltip("Ouverture totale du cône surveillé, en degrés.")]
        [SerializeField, Range(10f, 180f)] private float coneAngleDegrees = OverwatchRules.ConeAngleDegrees;
        [Tooltip("Malus de chance de toucher d'un tir de réaction, en points.")]
        [SerializeField, Range(0, 100)] private int reactionShotPenalty = OverwatchRules.ReactionShotPenalty;

        [Header("Rythme du tir de réaction (secondes)")]
        [Tooltip("Pause après le recentrage de la caméra sur le garde, avant l'annonce.")]
        [SerializeField, Min(0f)] private float delayAfterFocus = 0.4f;
        [Tooltip("Durée d'affichage de l'annonce « Bravo : tir de réaction sur Garde A (40 %) » avant le tir.")]
        [SerializeField, Min(0f)] private float delayAfterAnnouncement = 0.8f;
        [Tooltip("Pause après chaque tir de réaction (trait lumineux, texte flottant, chute éventuelle).")]
        [SerializeField, Min(0f)] private float delayAfterShot = 1f;

        public float ConeAngleDegrees => coneAngleDegrees;
        public int ReactionShotPenalty => reactionShotPenalty;
        public float DelayAfterFocus => delayAfterFocus;
        public float DelayAfterAnnouncement => delayAfterAnnouncement;
        public float DelayAfterShot => delayAfterShot;

        /// <summary>
        /// Réglages par défaut (valeurs validées), partagés par les scripts qui n'ont pas de fichier de réglages.
        /// Créés une seule fois, jamais enregistrés.
        /// </summary>
        public static OverwatchSettings Default
        {
            get
            {
                if (defaultSettings == null)
                {
                    defaultSettings = CreateInstance<OverwatchSettings>();
                    defaultSettings.name = "OverwatchSettings_Default";
                    defaultSettings.hideFlags = HideFlags.DontSave;
                }
                return defaultSettings;
            }
        }

        /// <summary>Les réglages donnés, ou les réglages par défaut s'il n'y en a pas.</summary>
        public static OverwatchSettings OrDefault(OverwatchSettings settings)
        {
            return settings != null ? settings : Default;
        }
    }
}
