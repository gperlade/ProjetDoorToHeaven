using UnityEngine;

namespace DoorToHeaven.Skills
{
    /// <summary>
    /// Réglages de l'animation du tir de suppression (traits orange répétés vers le garde, sans dégâts),
    /// enregistrés dans Assets/Data/Skills/SuppressionFireSettings.asset et modifiables dans l'Inspector :
    /// ils ne sont plus perdus quand la scène est recréée.
    /// </summary>
    [CreateAssetMenu(fileName = "SuppressionFireSettings", menuName = "Door to Heaven/Suppression Fire Settings")]
    public sealed class SuppressionFireSettings : ScriptableObject
    {
        private static SuppressionFireSettings defaultSettings;

        [Tooltip("Temps moyen entre deux tirs d'un même tireur, en secondes.")]
        [SerializeField, Min(0.2f)] private float interval = 1.1f;
        [Tooltip("Variation aléatoire de l'intervalle, en secondes (plus ou moins).")]
        [SerializeField, Min(0f)] private float intervalJitter = 0.35f;
        [Tooltip("Durée d'affichage d'un trait, en secondes.")]
        [SerializeField, Min(0.01f)] private float boltDuration = 0.25f;
        [Tooltip("Écart du trait par rapport à la cible, en mètres : il passe à côté (tir d'intimidation).")]
        [SerializeField, Min(0f)] private float missOffset = 0.7f;

        public float Interval => interval;
        public float IntervalJitter => intervalJitter;
        public float BoltDuration => boltDuration;
        public float MissOffset => missOffset;

        /// <summary>Réglages par défaut, partagés par les scripts qui n'ont pas de fichier. Créés une seule fois, jamais enregistrés.</summary>
        public static SuppressionFireSettings Default
        {
            get
            {
                if (defaultSettings == null)
                {
                    defaultSettings = CreateInstance<SuppressionFireSettings>();
                    defaultSettings.name = "SuppressionFireSettings_Default";
                    defaultSettings.hideFlags = HideFlags.DontSave;
                }
                return defaultSettings;
            }
        }

        /// <summary>Les réglages donnés, ou les réglages par défaut s'il n'y en a pas.</summary>
        public static SuppressionFireSettings OrDefault(SuppressionFireSettings settings)
        {
            return settings != null ? settings : Default;
        }
    }
}
