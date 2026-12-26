using DoorToHeaven.Audio;
using DoorToHeaven.Core;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Météo à l'écran (étape 93), provisoire et entièrement créée par le code : pluie, neige ou sable autour de ce que regarde la caméra, et bruit
    /// de la pluie. La brume et la lumière sont réglées par MapLightingController. Aucun effet sur les règles.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WeatherView : MonoBehaviour
    {
        /// <summary>Côté du carré où tombent les gouttes, et hauteur de départ, en mètres.</summary>
        private const float AreaSize = 46f;
        private const float AreaHeight = 13f;
        private const float RainVolume = 0.35f;
        private const int SampleRate = 22050;
        private const int RainSeconds = 5;
        private const int BlendSamples = 4000;

        private Transform focus;
        private Material material;
        private Texture2D softDot;
        private AudioSource rain;

        /// <summary>Particules de la météo en cours (null : une condition sans particules).</summary>
        public ParticleSystem Particles { get; private set; }

        /// <summary>Crée la météo d'une mission (null si la condition ne se voit pas). cameraRig : le point regardé par la caméra.</summary>
        public static WeatherView Create(MissionCondition condition, Transform cameraRig)
        {
            if (condition != MissionCondition.Rain && condition != MissionCondition.Sandstorm && condition != MissionCondition.Blizzard
                && condition != MissionCondition.LowGravity)
            {
                return null;
            }
            var view = new GameObject("Weather").AddComponent<WeatherView>();
            view.focus = cameraRig;
            view.Build(condition);
            view.Follow();
            return view;
        }

        private void Build(MissionCondition condition)
        {
            Particles = gameObject.AddComponent<ParticleSystem>();
            Particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = Particles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = true;
            main.loop = true;
            main.prewarm = true;
            main.gravityModifier = 0f;
            ParticleSystem.ShapeModule shape = Particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            var renderer = GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            switch (condition)
            {
                case MissionCondition.Rain:
                    Fall(main, 1400, 0.85f, 0.035f, new Color(0.72f, 0.8f, 0.9f, 0.32f), new Vector3(2f, -20f, 1f));
                    renderer.renderMode = ParticleSystemRenderMode.Stretch;
                    renderer.lengthScale = 1f;
                    renderer.velocityScale = 0.03f;
                    PlayRain();
                    break;
                case MissionCondition.Blizzard:
                    Fall(main, 1300, 2.2f, 0.09f, new Color(1f, 1f, 1f, 0.75f), new Vector3(9f, -6.5f, 3f));
                    break;
                case MissionCondition.Sandstorm:
                    Fall(main, 260, 2.4f, 2.6f, new Color(0.80f, 0.62f, 0.38f, 0.10f), new Vector3(13f, -1.5f, 4f));
                    break;
                default: // faible gravité : des poussières qui montent
                    Fall(main, 160, 7f, 0.05f, new Color(0.95f, 0.95f, 1f, 0.55f), new Vector3(0.2f, 0.6f, 0.1f));
                    break;
            }
            bool rises = condition == MissionCondition.LowGravity;
            bool flies = condition == MissionCondition.Sandstorm;
            shape.scale = new Vector3(AreaSize, rises || flies ? 5f : 1f, AreaSize);
            shape.position = new Vector3(0f, rises || flies ? 2.5f : AreaHeight, 0f);
            softDot = CreateSoftDot();
            material = new Material(Shader.Find("Sprites/Default")) { name = "Weather", mainTexture = softDot };
            renderer.sharedMaterial = material;
            Particles.Play();
        }

        /// <summary>Des particules qui vont toutes dans la même direction, avec un peu de désordre.</summary>
        private void Fall(ParticleSystem.MainModule main, int perSecond, float lifetime, float size, Color color, Vector3 velocity)
        {
            main.startLifetime = lifetime;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.4f);
            main.startColor = color;
            main.maxParticles = Mathf.CeilToInt(perSecond * lifetime) + 50;
            ParticleSystem.EmissionModule emission = Particles.emission;
            emission.rateOverTime = perSecond;
            ParticleSystem.VelocityOverLifetimeModule motion = Particles.velocityOverLifetime;
            motion.enabled = true;
            motion.space = ParticleSystemSimulationSpace.World;
            motion.x = new ParticleSystem.MinMaxCurve(velocity.x * 0.8f, velocity.x * 1.2f);
            motion.y = new ParticleSystem.MinMaxCurve(velocity.y * 0.9f, velocity.y * 1.1f);
            motion.z = new ParticleSystem.MinMaxCurve(velocity.z * 0.8f, velocity.z * 1.2f);
        }

        /// <summary>Petite tache ronde aux bords doux.</summary>
        private static Texture2D CreateSoftDot()
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "WeatherDot", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = new Vector2(x - (size - 1) / 2f, y - (size - 1) / 2f).magnitude / (size / 2f);
                    float alpha = Mathf.Clamp01(1f - distance);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * alpha * alpha * (3f - 2f * alpha)));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void PlayRain()
        {
            rain = gameObject.AddComponent<AudioSource>();
            rain.clip = AudioClip.Create("Rain", SampleRate * RainSeconds, 1, SampleRate, false);
            rain.clip.SetData(CreateRain(SampleRate * RainSeconds), 0);
            rain.loop = true;
            rain.spatialBlend = 0f;
            rain.volume = 0f;
            rain.Play();
        }

        /// <summary>Bruit de pluie : un souffle régulier aux aigus adoucis, dont la fin rejoint le début sans saut.</summary>
        internal static float[] CreateRain(int length)
        {
            var random = new System.Random(93);
            var raw = new float[length + BlendSamples];
            float smooth = 0f, low = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float white = (float)random.NextDouble() * 2f - 1f;
                smooth += (white - smooth) * 0.45f; // adoucit les aigus
                low += (smooth - low) * 0.02f; // retire le grondement
                raw[i] = (smooth - low) * 0.6f;
            }
            var samples = new float[length];
            for (int i = 0; i < length; i++)
            {
                float blend = i < BlendSamples ? i / (float)BlendSamples : 1f;
                samples[i] = i < BlendSamples ? raw[i] * Mathf.Sqrt(blend) + raw[length + i] * Mathf.Sqrt(1f - blend) : raw[i];
            }
            return samples;
        }

        private void LateUpdate()
        {
            Follow();
            if (rain != null)
            {
                float volume = RainVolume * SoundRules.GetChannelVolume(GameOptionsStore.Current, SoundChannel.Ambience);
                rain.volume = Mathf.MoveTowards(rain.volume, volume, Time.unscaledDeltaTime * 0.3f);
            }
        }

        private void Follow()
        {
            if (focus != null)
            {
                transform.position = focus.position;
            }
        }

        private void OnDestroy()
        {
            if (rain != null)
            {
                Destroy(rain.clip);
            }
            Destroy(material);
            Destroy(softDot);
        }
    }
}
