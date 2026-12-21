using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Cercles rouges posés au sol sous les ennemis qu'on peut viser, en mode visée.
    /// La cible choisie a un cercle plus grand qui pulse.
    /// Les cercles sont des copies d'un modèle (enfant désactivé), créées à la demande puis réutilisées.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TargetMarkersView : MonoBehaviour
    {
        [Tooltip("Contrôleur de visée à suivre. Si vide, celui de la scène est recherché.")]
        [SerializeField] private TargetingController targeting;
        [Tooltip("Modèle de cercle (objet désactivé), copié pour chaque cible.")]
        [SerializeField] private GameObject markerTemplate;
        [Tooltip("Hauteur au-dessus du sol, pour que le cercle ne soit pas caché par la surface.")]
        [SerializeField, Min(0f)] private float heightOffset = GroundOverlay.MarkerHeight;
        [Tooltip("Agrandissement du cercle de la cible choisie.")]
        [SerializeField, Min(1f)] private float selectedScale = 1.35f;
        [SerializeField, Min(0f)] private float pulseSpeed = 2f;
        [SerializeField, Range(0f, 0.5f)] private float pulseAmplitude = 0.08f;

        private readonly List<Transform> markers = new List<Transform>();
        private int activeCount;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TargetingController targetingToFollow, GameObject template)
        {
            targeting = targetingToFollow;
            markerTemplate = template;
        }

        private void Awake()
        {
            if (targeting == null)
            {
                targeting = FindAnyObjectByType<TargetingController>();
            }
            if (markerTemplate != null)
            {
                markerTemplate.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (targeting != null)
            {
                targeting.AimStarted += Refresh;
                targeting.AimEnded += Refresh;
            }
        }

        private void OnDisable()
        {
            if (targeting != null)
            {
                targeting.AimStarted -= Refresh;
                targeting.AimEnded -= Refresh;
            }
        }

        /// <summary>Affiche un cercle par cible visible et cache les autres.</summary>
        private void Refresh()
        {
            int needed = targeting != null && targeting.IsAiming ? targeting.VisibleTargets.Count : 0;
            while (markers.Count < needed && markerTemplate != null)
            {
                GameObject copy = Instantiate(markerTemplate, transform);
                copy.name = "TargetMarker_" + (markers.Count + 1);
                markers.Add(copy.transform);
            }

            activeCount = Mathf.Min(needed, markers.Count);
            for (int i = 0; i < markers.Count; i++)
            {
                markers[i].gameObject.SetActive(i < activeCount);
            }
        }

        private void LateUpdate()
        {
            if (activeCount == 0)
            {
                return;
            }

            IReadOnlyList<Unit> targets = targeting.VisibleTargets;
            Vector3 baseScale = markerTemplate.transform.localScale;
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * pulseSpeed * 2f * Mathf.PI) * pulseAmplitude;

            for (int i = 0; i < activeCount && i < targets.Count; i++)
            {
                Unit target = targets[i];
                if (target == null)
                {
                    continue;
                }

                bool isSelected = target == targeting.CurrentTarget;
                markers[i].SetPositionAndRotation(target.transform.position + Vector3.up * heightOffset, Quaternion.identity);
                markers[i].localScale = isSelected ? baseScale * (selectedScale * pulse) : baseScale;
            }
        }
    }
}
