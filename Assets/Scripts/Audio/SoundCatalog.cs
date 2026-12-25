using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoorToHeaven.Audio
{
    /// <summary>Un son du jeu : ses fichiers et la façon de les jouer.</summary>
    [Serializable]
    public sealed class SoundEntry
    {
        [SerializeField] private SoundId id;
        [SerializeField] private SoundChannel channel;
        [Tooltip("Fichiers du son. Plusieurs : un au hasard à chaque fois (ou tous ensemble, voir Layered).")]
        [SerializeField] private AudioClip[] clips = Array.Empty<AudioClip>();
        [SerializeField, Range(0f, 1f)] private float volume = 0.7f;
        [Tooltip("Hauteur du son : 1 normale, 0,5 plus grave et plus lent, 2 plus aigu et plus rapide.")]
        [SerializeField, Range(0.3f, 2f)] private float pitch = 1f;
        [Tooltip("Variation au hasard de la hauteur, pour que deux sons de suite ne soient pas identiques.")]
        [SerializeField, Range(0f, 0.3f)] private float pitchVariation = 0.05f;
        [Tooltip("Nombre de coups (rafale).")]
        [SerializeField, Range(1, 6)] private int repeat = 1;
        [Tooltip("Temps entre deux coups d'une rafale, en secondes.")]
        [SerializeField, Range(0.02f, 0.5f)] private float repeatDelay = 0.1f;
        [Tooltip("Coché : tous les fichiers sont joués ensemble, au lieu d'un seul au hasard.")]
        [SerializeField] private bool layered;
        [Tooltip("Temps minimal entre deux lectures de ce son, en secondes : évite dix explosions superposées.")]
        [SerializeField, Range(0f, 1f)] private float minimumInterval = 0.05f;

        public SoundEntry()
        {
        }

        public SoundEntry(SoundId soundId, SoundChannel soundChannel, AudioClip[] files, float soundVolume, float soundPitch = 1f,
            float variation = 0.05f, int shots = 1, float shotDelay = 0.1f, bool allTogether = false, float interval = 0.05f)
        {
            id = soundId;
            channel = soundChannel;
            clips = files ?? Array.Empty<AudioClip>();
            volume = Mathf.Clamp01(soundVolume);
            pitch = Mathf.Clamp(soundPitch, 0.3f, 2f);
            pitchVariation = Mathf.Clamp(variation, 0f, 0.3f);
            repeat = Mathf.Clamp(shots, 1, 6);
            repeatDelay = Mathf.Clamp(shotDelay, 0.02f, 0.5f);
            layered = allTogether;
            minimumInterval = Mathf.Clamp01(interval);
        }

        public SoundId Id => id;
        public SoundChannel Channel => channel;
        public IReadOnlyList<AudioClip> Clips => clips;
        public float Volume => volume;
        public float Pitch => pitch;
        public float PitchVariation => pitchVariation;
        public int Repeat => Mathf.Max(1, repeat);
        public float RepeatDelay => repeatDelay;
        public bool Layered => layered;
        public float MinimumInterval => minimumInterval;

        /// <summary>Vrai si au moins un fichier est renseigné.</summary>
        public bool HasClip => clips != null && Array.Exists(clips, clip => clip != null);
    }

    /// <summary>
    /// Catalogue des sons (étape 54), fichier Assets/Audio/Resources/SoundCatalog.asset : pour changer un son du jeu, glisser un autre
    /// fichier audio dans sa ligne. Un son sans fichier est simplement muet.
    /// </summary>
    [CreateAssetMenu(fileName = "SoundCatalog", menuName = "Door to Heaven/Sound Catalog")]
    public sealed class SoundCatalog : ScriptableObject
    {
        /// <summary>Nom du fichier dans un dossier Resources : le lecteur de sons le charge au lancement du jeu.</summary>
        public const string ResourceName = "SoundCatalog";

        [SerializeField] private List<SoundEntry> entries = new List<SoundEntry>();

        [NonSerialized] private Dictionary<SoundId, SoundEntry> lookup;

        public IReadOnlyList<SoundEntry> Entries => entries;

        /// <summary>Le son demandé, ou null s'il n'est pas dans le catalogue.</summary>
        public SoundEntry Find(SoundId id)
        {
            if (lookup == null)
            {
                lookup = new Dictionary<SoundId, SoundEntry>();
                foreach (SoundEntry entry in entries)
                {
                    if (entry != null && entry.Id != SoundId.None && !lookup.ContainsKey(entry.Id))
                    {
                        lookup.Add(entry.Id, entry);
                    }
                }
            }
            return lookup.TryGetValue(id, out SoundEntry found) ? found : null;
        }

        /// <summary>Ajoute un son absent (outils d'éditeur et tests). Un son déjà réglé est gardé tel quel.</summary>
        public bool AddIfMissing(SoundEntry entry)
        {
            if (entry == null || Find(entry.Id) != null)
            {
                return false;
            }
            entries.Add(entry);
            lookup = null;
            return true;
        }

        private void OnValidate()
        {
            lookup = null;
        }
    }
}
