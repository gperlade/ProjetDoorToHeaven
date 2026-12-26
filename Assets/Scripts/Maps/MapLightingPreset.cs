using System;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Éclairage d'un environnement à un moment de la journée (étape 40c) : soleil (ou lune), lumière ambiante en trois couleurs
    /// (ciel, horizon, sol), brume, couleurs du ciel. Rangé dans MapEnvironmentData (jour, aube et crépuscule, nuit),
    /// appliqué par MapLightingController au lancement de la mission. Les valeurs se règlent dans l'Inspector de l'environnement.
    /// </summary>
    [Serializable]
    public sealed class MapLightingPreset
    {
        [Header("Soleil ou lune")]
        public Color sunColor = Color.white;
        [Min(0f)] public float sunIntensity = 2f;
        [Tooltip("Hauteur du soleil au-dessus de l'horizon, en degrés (90 : à la verticale).")]
        [Range(2f, 90f)] public float sunPitch = 50f;
        [Range(0f, 1f)] public float shadowStrength = 1f;

        [Header("Lumière ambiante")]
        [Tooltip("Lumière venue du haut (le ciel).")]
        public Color skyAmbient = new Color(0.45f, 0.52f, 0.62f);
        [Tooltip("Lumière venue de l'horizon.")]
        public Color equatorAmbient = new Color(0.36f, 0.38f, 0.38f);
        [Tooltip("Lumière renvoyée par le sol.")]
        public Color groundAmbient = new Color(0.16f, 0.15f, 0.13f);
        [Tooltip("Force des reflets du ciel sur les surfaces brillantes (métal, eau).")]
        [Range(0f, 1f)] public float reflectionIntensity = 1f;

        [Header("Brume")]
        public Color fogColor = new Color(0.66f, 0.74f, 0.80f);
        [Tooltip("Densité de la brume (0,006 : légère ; 0,02 : épaisse). Multipliée sur une carte « brumeuse ».")]
        [Min(0f)] public float fogDensity = 0.006f;

        [Header("Ciel")]
        public Color skyTint = new Color(0.5f, 0.5f, 0.5f);
        public Color skyGround = new Color(0.369f, 0.349f, 0.341f);
        [Range(0f, 8f)] public float skyExposure = 1.3f;
        [Range(0f, 5f)] public float atmosphereThickness = 1f;

        public MapLightingPreset Clone() => (MapLightingPreset)MemberwiseClone();

        private static MapLightingPreset Create(Color sun, float intensity, float pitch, float shadows, Color sky, Color equator, Color ground,
            float reflections, Color fog, float density, Color tint, Color skyGroundColor, float exposure, float thickness)
        {
            return new MapLightingPreset
            {
                sunColor = sun,
                sunIntensity = intensity,
                sunPitch = pitch,
                shadowStrength = shadows,
                skyAmbient = sky,
                equatorAmbient = equator,
                groundAmbient = ground,
                reflectionIntensity = reflections,
                fogColor = fog,
                fogDensity = density,
                skyTint = tint,
                skyGround = skyGroundColor,
                skyExposure = exposure,
                atmosphereThickness = thickness
            };
        }

        /// <summary>
        /// Réglages proposés pour un environnement (« forest », « desert », « snow ») et un moment : valeurs de départ des fichiers
        /// d'environnement, à retoucher dans l'Inspector. L'aube et le crépuscule partagent le même éclairage.
        /// </summary>
        public static MapLightingPreset CreateDefault(string environmentId, TimeOfDay time)
        {
            bool twilight = time == TimeOfDay.Dawn || time == TimeOfDay.Dusk;
            bool night = time == TimeOfDay.Night;
            switch (environmentId)
            {
                case EnvironmentChoice.Base:
                    // Étape 56 : néons au plafond d'une salle sans fenêtre, ciel noir autour ; la même lumière à toute heure.
                    return Create(new Color(0.93f, 0.96f, 1f), 1.25f, 72f, 0.65f, new Color(0.42f, 0.45f, 0.50f), new Color(0.34f, 0.35f, 0.38f),
                        new Color(0.17f, 0.17f, 0.18f), 0.35f, new Color(0.03f, 0.035f, 0.045f), 0f,
                        new Color(0.05f, 0.06f, 0.08f), new Color(0.03f, 0.03f, 0.035f), 0.05f, 0.2f);
                case EnvironmentChoice.Ship:
                    // Étape 84 : lumière chaude des braseros et des cristaux sur les murs dorés, le vide autour.
                    return Create(new Color(1f, 0.86f, 0.62f), 1.35f, 68f, 0.7f, new Color(0.46f, 0.38f, 0.28f), new Color(0.38f, 0.30f, 0.22f),
                        new Color(0.18f, 0.14f, 0.10f), 0.35f, new Color(0.02f, 0.02f, 0.03f), 0f,
                        new Color(0.04f, 0.04f, 0.07f), new Color(0.02f, 0.02f, 0.03f), 0.04f, 0.2f);
                case EnvironmentChoice.Desert:
                    if (night)
                    {
                        return Create(new Color(0.62f, 0.68f, 0.95f), 0.55f, 45f, 0.8f, new Color(0.10f, 0.11f, 0.18f), new Color(0.08f, 0.08f, 0.11f),
                            new Color(0.05f, 0.04f, 0.035f), 0.25f, new Color(0.08f, 0.08f, 0.12f), 0.010f,
                            new Color(0.22f, 0.24f, 0.38f), new Color(0.10f, 0.09f, 0.08f), 0.12f, 0.5f);
                    }
                    if (twilight)
                    {
                        return Create(new Color(1f, 0.58f, 0.32f), 1.5f, 13f, 1f, new Color(0.40f, 0.34f, 0.40f), new Color(0.50f, 0.34f, 0.24f),
                            new Color(0.17f, 0.12f, 0.08f), 0.7f, new Color(0.72f, 0.50f, 0.36f), 0.009f,
                            new Color(0.62f, 0.42f, 0.36f), new Color(0.40f, 0.30f, 0.24f), 0.9f, 1.8f);
                    }
                    return Create(new Color(1f, 0.93f, 0.80f), 2.2f, 58f, 1f, new Color(0.52f, 0.56f, 0.64f), new Color(0.50f, 0.45f, 0.38f),
                        new Color(0.30f, 0.24f, 0.17f), 1f, new Color(0.86f, 0.78f, 0.64f), 0.007f,
                        new Color(0.55f, 0.50f, 0.45f), new Color(0.48f, 0.40f, 0.32f), 1.4f, 0.8f);

                case EnvironmentChoice.Snow:
                    if (night)
                    {
                        return Create(new Color(0.62f, 0.74f, 1f), 0.55f, 40f, 0.8f, new Color(0.10f, 0.13f, 0.22f), new Color(0.09f, 0.11f, 0.17f),
                            new Color(0.07f, 0.08f, 0.11f), 0.25f, new Color(0.10f, 0.12f, 0.18f), 0.012f,
                            new Color(0.20f, 0.26f, 0.42f), new Color(0.12f, 0.13f, 0.16f), 0.12f, 0.6f);
                    }
                    if (twilight)
                    {
                        return Create(new Color(1f, 0.72f, 0.56f), 1.1f, 10f, 1f, new Color(0.38f, 0.40f, 0.55f), new Color(0.45f, 0.38f, 0.40f),
                            new Color(0.25f, 0.24f, 0.28f), 0.7f, new Color(0.62f, 0.55f, 0.60f), 0.011f,
                            new Color(0.50f, 0.42f, 0.50f), new Color(0.36f, 0.34f, 0.38f), 0.85f, 1.4f);
                    }
                    return Create(new Color(0.96f, 0.97f, 1f), 1.5f, 30f, 1f, new Color(0.50f, 0.58f, 0.72f), new Color(0.48f, 0.52f, 0.58f),
                        new Color(0.38f, 0.40f, 0.44f), 1f, new Color(0.80f, 0.85f, 0.90f), 0.010f,
                        new Color(0.45f, 0.50f, 0.60f), new Color(0.50f, 0.52f, 0.56f), 1.2f, 0.9f);

                default:
                    if (night)
                    {
                        return Create(new Color(0.56f, 0.66f, 1f), 0.6f, 40f, 0.8f, new Color(0.12f, 0.15f, 0.24f), new Color(0.08f, 0.10f, 0.15f),
                            new Color(0.05f, 0.05f, 0.06f), 0.25f, new Color(0.06f, 0.08f, 0.13f), 0.012f,
                            new Color(0.20f, 0.25f, 0.40f), new Color(0.08f, 0.08f, 0.09f), 0.12f, 0.6f);
                    }
                    if (twilight)
                    {
                        return Create(new Color(1f, 0.64f, 0.40f), 1.3f, 14f, 1f, new Color(0.36f, 0.36f, 0.48f), new Color(0.40f, 0.30f, 0.26f),
                            new Color(0.12f, 0.10f, 0.09f), 0.7f, new Color(0.62f, 0.48f, 0.42f), 0.009f,
                            new Color(0.55f, 0.42f, 0.42f), new Color(0.30f, 0.26f, 0.24f), 0.9f, 1.6f);
                    }
                    return Create(new Color(1f, 0.96f, 0.90f), 2f, 50f, 1f, new Color(0.45f, 0.52f, 0.62f), new Color(0.36f, 0.38f, 0.38f),
                        new Color(0.16f, 0.15f, 0.13f), 1f, new Color(0.66f, 0.74f, 0.80f), 0.006f,
                        new Color(0.5f, 0.5f, 0.5f), new Color(0.369f, 0.349f, 0.341f), 1.3f, 1f);
            }
        }
    }
}
