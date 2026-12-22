using System.Collections.Generic;
using DoorToHeaven.Combat;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Losange lumineux qui flotte et tourne au-dessus de la tête de chaque soldat en vigilance
    /// (GameDesign, section « Vigilance », Présentation).
    /// Les losanges sont des copies d'un modèle (enfant désactivé), créées à la demande puis réutilisées ;
    /// la liste des soldats concernés n'est recalculée que lorsqu'une vigilance commence ou se termine.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OverwatchMarkersView : MonoBehaviour
    {
        [Tooltip("Modèle de losange (objet désactivé), copié pour chaque soldat en vigilance.")]
        [SerializeField] private GameObject markerTemplate;
        [Tooltip("Hauteur du losange au-dessus des pieds du soldat, en mètres.")]
        [SerializeField, Min(0f)] private float heightAboveFeet = 2.3f;
        [Tooltip("Amplitude du flottement vertical, en mètres.")]
        [SerializeField, Min(0f)] private float bobAmplitude = 0.08f;
        [Tooltip("Vitesse du flottement, en allers-retours par seconde.")]
        [SerializeField, Min(0f)] private float bobSpeed = 0.8f;
        [Tooltip("Vitesse de rotation, en degrés par seconde.")]
        [SerializeField] private float spinSpeed = 90f;

        private readonly List<UnitOverwatch> watchers = new List<UnitOverwatch>();
        private readonly List<UnitOverwatch> activeWatchers = new List<UnitOverwatch>();
        private readonly List<Transform> markers = new List<Transform>();

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GameObject template)
        {
            markerTemplate = template;
        }

        private void Awake()
        {
            if (markerTemplate != null)
            {
                markerTemplate.SetActive(false);
            }
        }

        private void Start()
        {
            foreach (UnitOverwatch watcher in FindObjectsByType<UnitOverwatch>())
            {
                watchers.Add(watcher);
                watcher.Changed += OnOverwatchChanged;
            }
            Refresh();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < watchers.Count; i++)
            {
                if (watchers[i] != null)
                {
                    watchers[i].Changed -= OnOverwatchChanged;
                }
            }
        }

        private void OnOverwatchChanged(UnitOverwatch watcher)
        {
            Refresh();
        }

        /// <summary>Un losange par soldat en vigilance ; les autres sont cachés.</summary>
        private void Refresh()
        {
            activeWatchers.Clear();
            for (int i = 0; i < watchers.Count; i++)
            {
                if (watchers[i] != null && watchers[i].IsActive)
                {
                    activeWatchers.Add(watchers[i]);
                }
            }

            while (markers.Count < activeWatchers.Count && markerTemplate != null)
            {
                GameObject copy = Instantiate(markerTemplate, transform);
                copy.name = "OverwatchMarker_" + (markers.Count + 1);
                markers.Add(copy.transform);
            }

            for (int i = 0; i < markers.Count; i++)
            {
                markers[i].gameObject.SetActive(i < activeWatchers.Count);
            }
            LateUpdate(); // placés tout de suite, sans attendre l'image suivante
        }

        private void LateUpdate()
        {
            int count = Mathf.Min(activeWatchers.Count, markers.Count);
            if (count == 0)
            {
                return;
            }

            float bob = Mathf.Sin(Time.time * bobSpeed * 2f * Mathf.PI) * bobAmplitude;
            Quaternion spin = Quaternion.Euler(0f, Time.time * spinSpeed, 0f);
            for (int i = 0; i < count; i++)
            {
                UnitOverwatch watcher = activeWatchers[i];
                if (watcher == null)
                {
                    continue;
                }
                Vector3 position = watcher.transform.position + Vector3.up * (heightAboveFeet + bob);
                markers[i].SetPositionAndRotation(position, spin);
            }
        }
    }
}
