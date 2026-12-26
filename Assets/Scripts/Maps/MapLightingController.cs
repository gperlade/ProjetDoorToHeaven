using UnityEngine;
using UnityEngine.Rendering;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Éclairage de la carte (étape 40c), appliqué par MissionMapBuilder au lancement de la mission : soleil ou lune
    /// (couleur, force, hauteur, direction selon le moment), lumière ambiante en trois couleurs, brume (plus épaisse sur une carte
    /// « brumeuse ») et ciel (copie du matériau de ciel, teintée). Les réglages viennent de l'environnement (MapEnvironmentData).
    /// Les réglages d'éclairage appartiennent à la scène : ils ne débordent pas sur la base ni sur le menu.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapLightingController : MonoBehaviour
    {
        private const string LogPrefix = "[MapLightingController] ";

        [Tooltip("Lumière directionnelle de la scène : le soleil, ou la lune la nuit.")]
        [SerializeField] private Light sun;
        [Tooltip("Matériau de ciel (Skybox/Procedural) copié puis teinté à chaque mission.")]
        [SerializeField] private Material skyTemplate;
        [Tooltip("Sur une carte « brumeuse » (marais brumeux…), la densité de la brume est multipliée par ce nombre.")]
        [SerializeField, Min(1f)] private float mistyFogMultiplier = 2f;
        [Tooltip("Densité la plus forte de cette brume : au-delà, la carte disparaît de la caméra tactique.")]
        [SerializeField, Min(0f)] private float maxMistyFogDensity = 0.02f;

        private Material skyInstance;

        /// <summary>Moment appliqué en dernier (jour avant le premier appel).</summary>
        public TimeOfDay AppliedTime { get; private set; }
        /// <summary>Vrai si la dernière carte éclairée est brumeuse.</summary>
        public bool AppliedMist { get; private set; }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique de la scène).</summary>
        public void Configure(Light sunLight, Material sky)
        {
            sun = sunLight;
            skyTemplate = sky;
        }

        /// <summary>Applique l'éclairage d'un environnement à un moment de la journée.</summary>
        public void Apply(MapLightingPreset preset, TimeOfDay time, bool misty)
        {
            if (preset == null)
            {
                Debug.LogWarning(LogPrefix + "Aucun réglage d'éclairage : éclairage de la scène gardé.", this);
                return;
            }
            AppliedTime = time;
            AppliedMist = misty;

            if (sun != null)
            {
                sun.color = preset.sunColor;
                sun.intensity = preset.sunIntensity;
                sun.shadowStrength = preset.shadowStrength;
                sun.transform.rotation = Quaternion.Euler(preset.sunPitch, SunYaw(time), 0f);
                RenderSettings.sun = sun;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = preset.skyAmbient;
            RenderSettings.ambientEquatorColor = preset.equatorAmbient;
            RenderSettings.ambientGroundColor = preset.groundAmbient;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = preset.reflectionIntensity;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = preset.fogColor;
            // Brume épaisse, mais jamais au point de cacher la carte (et jamais moins dense que sans brume).
            RenderSettings.fogDensity = misty
                ? Mathf.Min(preset.fogDensity * mistyFogMultiplier, Mathf.Max(preset.fogDensity, maxMistyFogDensity))
                : preset.fogDensity;

            ApplySky(preset, misty);
        }

        /// <summary>
        /// Météo de la mission (étape 93), par-dessus l'éclairage déjà appliqué : brume plus épaisse et de la couleur du sable ou de la neige,
        /// soleil voilé. Sans effet pour une condition qui n'est pas une météo.
        /// </summary>
        public void ApplyWeather(MissionCondition condition)
        {
            if (!MissionConditionRules.IsWeather(condition))
            {
                return;
            }
            Color veil = condition == MissionCondition.Sandstorm ? new Color(0.72f, 0.55f, 0.34f)
                : condition == MissionCondition.Blizzard ? new Color(0.80f, 0.85f, 0.90f)
                : condition == MissionCondition.Fog ? new Color(0.70f, 0.74f, 0.76f) : new Color(0.42f, 0.48f, 0.54f);
            // La nuit, le voile garde la même teinte mais reste sombre.
            float light = Mathf.Clamp(RenderSettings.fogColor.maxColorComponent * 1.15f, 0.12f, 1f);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, veil * light, 0.75f);
            float density = condition == MissionCondition.Rain ? 0.6f : condition == MissionCondition.Blizzard ? 0.9f : 1.1f;
            RenderSettings.fogDensity = Mathf.Max(RenderSettings.fogDensity, maxMistyFogDensity * density);
            if (sun != null)
            {
                sun.intensity *= condition == MissionCondition.Rain ? 0.6f : 0.7f;
                sun.shadowStrength *= 0.5f;
            }
            if (skyInstance != null)
            {
                SetColor("_SkyTint", RenderSettings.fogColor);
                SetColor("_GroundColor", RenderSettings.fogColor);
                SetFloat("_AtmosphereThickness", 0.6f);
            }
        }

        /// <summary>
        /// Direction du soleil autour de la verticale : celle de la scène d'origine le jour et la nuit, soleil bas d'un côté
        /// de la carte à l'aube et de l'autre au crépuscule.
        /// </summary>
        public static float SunYaw(TimeOfDay time)
        {
            switch (time)
            {
                case TimeOfDay.Dawn: return 75f;
                case TimeOfDay.Dusk: return -105f;
                case TimeOfDay.Night: return 150f;
                default: return -30f;
            }
        }

        private void ApplySky(MapLightingPreset preset, bool misty)
        {
            if (skyTemplate == null)
            {
                return;
            }
            if (skyInstance == null)
            {
                skyInstance = new Material(skyTemplate) { name = skyTemplate.name + " (carte)" };
            }
            // Le ciel n'est pas touché par la brume : sur une carte brumeuse, il prend la couleur de la brume.
            Color tint = misty ? Color.Lerp(preset.skyTint, preset.fogColor, 0.6f) : preset.skyTint;
            SetColor("_SkyTint", tint);
            SetColor("_GroundColor", misty ? Color.Lerp(preset.skyGround, preset.fogColor, 0.6f) : preset.skyGround);
            SetFloat("_Exposure", preset.skyExposure * (misty ? 0.85f : 1f));
            SetFloat("_AtmosphereThickness", preset.atmosphereThickness * (misty ? 1.4f : 1f));
            RenderSettings.skybox = skyInstance;
        }

        private void SetColor(string property, Color value)
        {
            if (skyInstance.HasProperty(property))
            {
                skyInstance.SetColor(property, value);
            }
        }

        private void SetFloat(string property, float value)
        {
            if (skyInstance.HasProperty(property))
            {
                skyInstance.SetFloat(property, value);
            }
        }

        private void OnDestroy()
        {
            if (skyInstance == null)
            {
                return;
            }
            if (Application.isPlaying)
            {
                Destroy(skyInstance);
            }
            else
            {
                DestroyImmediate(skyInstance);
            }
        }
    }
}
