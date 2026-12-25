using System;
using System.Collections.Generic;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DoorToHeaven.Audio
{
    /// <summary>
    /// Lecteur des sons du jeu (étape 54). Un seul objet, créé tout seul au lancement et gardé d'une scène à l'autre : un clic qui
    /// change de scène n'est pas coupé, et les ambiances passent de l'une à l'autre en fondu.
    /// N'importe quel script d'affichage demande un son par son nom : SoundPlayer.Play (interface) ou SoundPlayer.PlayAt (dans la scène).
    /// Les fichiers et les volumes sont dans le catalogue (SoundCatalog).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SoundPlayer : MonoBehaviour
    {
        private const string LogPrefix = "[SoundPlayer] ";
        private const int VoiceCount = 24;
        private const float AmbienceFadeTime = 2f;

        private sealed class Voice
        {
            public AudioSource Source;
            /// <summary>Fin prévue du son, attente comprise (temps réel).</summary>
            public float BusyUntil;
        }

        private static SoundPlayer instance;

        private readonly List<Voice> voices = new List<Voice>();
        private readonly Dictionary<SoundId, float> lastPlayed = new Dictionary<SoundId, float>();
        private readonly AudioSource[] ambienceSources = new AudioSource[2];
        private readonly float[] ambienceLevels = new float[2];
        private SoundCatalog catalog;
        private SoundEntry ambienceEntry;
        private int ambienceIndex;
        private Camera viewCamera;

        /// <summary>Prévient qu'un son est joué (tests).</summary>
        internal static event Action<SoundId> Played;

        /// <summary>Ambiance en cours (None : silence).</summary>
        public static SoundId CurrentAmbience { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateAtLaunch()
        {
            if (instance != null)
            {
                return;
            }
            var catalog = Resources.Load<SoundCatalog>(SoundCatalog.ResourceName);
            if (catalog == null)
            {
                Debug.LogWarning(LogPrefix + $"Catalogue « {SoundCatalog.ResourceName} » introuvable dans un dossier Resources : le jeu sera muet.");
                return;
            }
            var player = new GameObject("GameAudio");
            DontDestroyOnLoad(player);
            instance = player.AddComponent<SoundPlayer>();
            instance.Initialize(catalog);
            player.AddComponent<UiSoundListener>();
        }

        /// <summary>Son sans position (interface, annonces).</summary>
        public static void Play(SoundId id)
        {
            if (instance != null)
            {
                instance.PlayEntry(id, 1f, 0f, 0f);
            }
        }

        /// <summary>Son produit à un endroit de la scène : plus faible au loin et hors de l'écran, à gauche ou à droite selon sa place.</summary>
        public static void PlayAt(SoundId id, Vector3 position, float delay = 0f)
        {
            if (instance == null)
            {
                return;
            }
            float volume = 1f;
            float pan = 0f;
            Camera view = instance.GetCamera();
            if (view != null)
            {
                SoundRules.GetMix(view.WorldToViewportPoint(position), out volume, out pan);
            }
            instance.PlayEntry(id, volume, pan, delay);
        }

        /// <summary>Change l'ambiance en fondu. None : silence.</summary>
        public static void SetAmbience(SoundId id)
        {
            if (instance == null || CurrentAmbience == id)
            {
                return;
            }
            CurrentAmbience = id;
            instance.StartAmbience(id);
        }

        private void Initialize(SoundCatalog soundCatalog)
        {
            catalog = soundCatalog;
            // Les sons n'ont pas de position 3D (le mélange est calculé d'après l'écran) : le micro peut rester ici.
            gameObject.AddComponent<AudioListener>();
            for (int i = 0; i < VoiceCount; i++)
            {
                voices.Add(new Voice { Source = CreateSource(false) });
            }
            for (int i = 0; i < ambienceSources.Length; i++)
            {
                ambienceSources[i] = CreateSource(true);
            }
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (instance == this)
            {
                instance = null;
                CurrentAmbience = SoundId.None;
            }
        }

        private AudioSource CreateSource(bool loop)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            return source;
        }

        /// <summary>Unity n'accepte qu'un micro à la fois : ceux des caméras des scènes sont coupés.</summary>
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (AudioListener listener in FindObjectsByType<AudioListener>())
            {
                if (listener.gameObject != gameObject)
                {
                    listener.enabled = false;
                }
            }
        }

        private Camera GetCamera()
        {
            if (viewCamera == null)
            {
                viewCamera = Camera.main;
            }
            return viewCamera;
        }

        private void PlayEntry(SoundId id, float volumeScale, float pan, float delay)
        {
            SoundEntry entry = catalog.Find(id);
            float now = Time.realtimeSinceStartup;
            if (entry == null || !entry.HasClip || (lastPlayed.TryGetValue(id, out float last) && now + delay - last < entry.MinimumInterval))
            {
                return;
            }
            lastPlayed[id] = now + delay;
            float volume = entry.Volume * volumeScale * SoundRules.GetChannelVolume(GameOptionsStore.Current, entry.Channel);
            for (int shot = 0; shot < entry.Repeat; shot++)
            {
                float start = delay + shot * entry.RepeatDelay;
                if (entry.Layered)
                {
                    foreach (AudioClip clip in entry.Clips)
                    {
                        PlayClip(clip, entry, volume, pan, start, now);
                    }
                }
                else
                {
                    PlayClip(entry.Clips[UnityEngine.Random.Range(0, entry.Clips.Count)], entry, volume, pan, start, now);
                }
            }
            Played?.Invoke(id);
        }

        private void PlayClip(AudioClip clip, SoundEntry entry, float volume, float pan, float delay, float now)
        {
            if (clip == null)
            {
                return;
            }
            Voice voice = voices[0];
            foreach (Voice candidate in voices)
            {
                if (candidate.BusyUntil < voice.BusyUntil)
                {
                    voice = candidate; // une voix libre, sinon celle qui finit le plus tôt
                }
            }
            AudioSource source = voice.Source;
            source.Stop();
            source.clip = clip;
            source.volume = volume;
            source.panStereo = pan;
            source.pitch = entry.Pitch * (1f + UnityEngine.Random.Range(-entry.PitchVariation, entry.PitchVariation));
            if (delay > 0f)
            {
                source.PlayDelayed(delay);
            }
            else
            {
                source.Play();
            }
            voice.BusyUntil = now + delay + clip.length / Mathf.Max(0.1f, source.pitch);
        }

        // ------------------------------------------------------------------
        // Ambiance
        // ------------------------------------------------------------------

        private void StartAmbience(SoundId id)
        {
            ambienceEntry = catalog.Find(id);
            ambienceIndex = 1 - ambienceIndex; // l'ancienne s'éteint pendant que la nouvelle monte
            AudioSource source = ambienceSources[ambienceIndex];
            source.Stop();
            source.clip = ambienceEntry != null && ambienceEntry.HasClip ? ambienceEntry.Clips[0] : null;
            ambienceLevels[ambienceIndex] = 0f;
            if (source.clip != null)
            {
                source.pitch = ambienceEntry.Pitch;
                source.volume = 0f;
                source.Play();
            }
        }

        private void Update()
        {
            float step = Mathf.Min(Time.unscaledDeltaTime, 0.1f) / AmbienceFadeTime;
            for (int i = 0; i < ambienceSources.Length; i++)
            {
                AudioSource source = ambienceSources[i];
                if (source.clip == null)
                {
                    continue;
                }
                bool current = i == ambienceIndex;
                if (current)
                {
                    ambienceLevels[i] = Mathf.MoveTowards(ambienceLevels[i], 1f, step);
                    source.volume = ambienceLevels[i] * ambienceEntry.Volume * SoundRules.GetChannelVolume(GameOptionsStore.Current, ambienceEntry.Channel);
                }
                else
                {
                    source.volume = Mathf.MoveTowards(source.volume, 0f, step);
                    if (source.volume <= 0f)
                    {
                        source.Stop();
                        source.clip = null;
                    }
                }
            }
        }
    }
}
