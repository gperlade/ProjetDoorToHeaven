using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Base commune des marqueurs qui flottent et tournent au-dessus de la tête des soldats dans un état donné
    /// (vigilance, à l'abri). Chaque classe dérivée dit seulement quels états suivre (CollectStatuses).
    /// Les marqueurs sont des copies d'un modèle (enfant désactivé), créées à la demande puis réutilisées ;
    /// la liste des soldats marqués n'est recalculée que lorsqu'un état commence ou se termine.
    /// </summary>
    public abstract class UnitStatusMarkersView : MonoBehaviour
    {
        [Tooltip("Modèle de marqueur (objet désactivé), copié pour chaque soldat concerné.")]
        [SerializeField] private GameObject markerTemplate;
        [Tooltip("Hauteur du marqueur au-dessus des pieds du soldat, en mètres.")]
        [SerializeField, Min(0f)] private float heightAboveFeet = 2.3f;
        [Tooltip("Amplitude du flottement vertical, en mètres.")]
        [SerializeField, Min(0f)] private float bobAmplitude = 0.08f;
        [Tooltip("Vitesse du flottement, en allers-retours par seconde.")]
        [SerializeField, Min(0f)] private float bobSpeed = 0.8f;
        [Tooltip("Vitesse de rotation, en degrés par seconde.")]
        [SerializeField] private float spinSpeed = 90f;

        private readonly List<IUnitStatus> statuses = new List<IUnitStatus>();
        private readonly List<IUnitStatus> activeStatuses = new List<IUnitStatus>();
        private readonly List<Transform> markers = new List<Transform>();
        private bool started;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GameObject template)
        {
            markerTemplate = template;
        }

        /// <summary>Ajoute à la liste les états à suivre (appelé une fois, au démarrage).</summary>
        protected abstract void CollectStatuses(List<IUnitStatus> results);

        private void Awake()
        {
            if (markerTemplate != null)
            {
                markerTemplate.SetActive(false);
            }
        }

        private void Start()
        {
            started = true;
            CollectStatuses(statuses);
            for (int i = 0; i < statuses.Count; i++)
            {
                statuses[i].StatusChanged += OnStatusChanged;
            }
            Refresh();
        }

        /// <summary>État apparu pendant la mission (bouclier donné à un soldat, étape 91) : suivi à partir de maintenant.</summary>
        protected void Track(IUnitStatus status)
        {
            // Avant le démarrage, CollectStatuses le trouvera avec les autres.
            if (started && !statuses.Contains(status))
            {
                statuses.Add(status);
                status.StatusChanged += OnStatusChanged;
                Refresh();
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < statuses.Count; i++)
            {
                if (statuses[i] != null)
                {
                    statuses[i].StatusChanged -= OnStatusChanged;
                }
            }
        }

        /// <summary>Vrai si le composant existe encore (une interface ne bénéficie pas du test « == null » spécial de Unity).</summary>
        private static bool IsAlive(IUnitStatus status)
        {
            return status is Object unityObject && unityObject != null;
        }

        private void OnStatusChanged(IUnitStatus status)
        {
            Refresh();
        }

        /// <summary>Un marqueur par soldat dont l'état est actif ; les autres sont cachés.</summary>
        private void Refresh()
        {
            activeStatuses.Clear();
            for (int i = 0; i < statuses.Count; i++)
            {
                if (IsAlive(statuses[i]) && statuses[i].IsActive)
                {
                    activeStatuses.Add(statuses[i]);
                }
            }

            while (markers.Count < activeStatuses.Count && markerTemplate != null)
            {
                GameObject copy = Instantiate(markerTemplate, transform);
                copy.name = markerTemplate.name.Replace("Template", "_") + (markers.Count + 1);
                markers.Add(copy.transform);
            }

            for (int i = 0; i < markers.Count; i++)
            {
                markers[i].gameObject.SetActive(i < activeStatuses.Count);
            }
            LateUpdate(); // placés tout de suite, sans attendre l'image suivante
        }

        private void LateUpdate()
        {
            int count = Mathf.Min(activeStatuses.Count, markers.Count);
            if (count == 0)
            {
                return;
            }

            float bob = Mathf.Sin(Time.time * bobSpeed * 2f * Mathf.PI) * bobAmplitude;
            Quaternion spin = Quaternion.Euler(0f, Time.time * spinSpeed, 0f);
            for (int i = 0; i < count; i++)
            {
                if (!IsAlive(activeStatuses[i]))
                {
                    continue;
                }
                Transform unitTransform = activeStatuses[i].transform;
                // Brouillard de guerre : pas de marqueur au-dessus d'un garde caché.
                bool visible = UnitVisibility.IsVisibleToPlayer(unitTransform);
                if (markers[i].gameObject.activeSelf != visible)
                {
                    markers[i].gameObject.SetActive(visible);
                }
                markers[i].SetPositionAndRotation(unitTransform.position + Vector3.up * (heightAboveFeet + bob), spin);
            }
        }
    }
}
