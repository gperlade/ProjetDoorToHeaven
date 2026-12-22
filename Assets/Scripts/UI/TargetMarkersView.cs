using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Cercles rouges posés au sol sous les ennemis :
    /// - en mode visée, sous les ennemis qu'on peut viser (la cible choisie a un cercle plus grand qui pulse) ;
    /// - pendant le choix de la vigilance, sous les gardes qui seraient surveillés depuis la direction proposée.
    /// - pendant la visée de la grenade, sous tous les personnages qui seraient touchés (soldats compris).
    /// Les cercles sont des copies d'un modèle (enfant désactivé), créées à la demande puis réutilisées.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TargetMarkersView : MonoBehaviour
    {
        [Tooltip("Contrôleur de visée à suivre. Si vide, celui de la scène est recherché.")]
        [SerializeField] private TargetingController targeting;
        [Tooltip("Contrôleur de vigilance à suivre (facultatif). Si vide, celui de la scène est recherché.")]
        [SerializeField] private OverwatchController overwatch;
        [Tooltip("Visée de la grenade à suivre (facultatif). Si vide, celle de la scène est recherchée.")]
        [SerializeField] private GrenadeController grenade;
        [Tooltip("Modèle de cercle (objet désactivé), copié pour chaque cible.")]
        [SerializeField] private GameObject markerTemplate;
        [Tooltip("Hauteur au-dessus du sol, pour que le cercle ne soit pas caché par la surface.")]
        [SerializeField, Min(0f)] private float heightOffset = GroundOverlay.MarkerHeight;
        [Tooltip("Agrandissement du cercle de la cible choisie.")]
        [SerializeField, Min(1f)] private float selectedScale = 1.35f;
        [SerializeField, Min(0f)] private float pulseSpeed = 2f;
        [SerializeField, Range(0f, 0.5f)] private float pulseAmplitude = 0.08f;

        private static readonly List<Unit> NoUnits = new List<Unit>();

        private readonly List<Transform> markers = new List<Transform>();
        private int activeCount;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TargetingController targetingToFollow, GameObject template, OverwatchController overwatchToFollow = null,
            GrenadeController grenadeToFollow = null)
        {
            targeting = targetingToFollow;
            markerTemplate = template;
            overwatch = overwatchToFollow;
            grenade = grenadeToFollow;
        }

        private void Awake()
        {
            if (targeting == null)
            {
                targeting = FindAnyObjectByType<TargetingController>();
            }
            if (overwatch == null)
            {
                overwatch = FindAnyObjectByType<OverwatchController>();
            }
            if (grenade == null)
            {
                grenade = FindAnyObjectByType<GrenadeController>();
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
            if (overwatch != null)
            {
                overwatch.ChoiceStarted += Refresh;
                overwatch.ChoiceEnded += Refresh;
                overwatch.DirectionChanged += Refresh;
            }
            if (grenade != null)
            {
                grenade.ChoiceStarted += Refresh;
                grenade.ChoiceEnded += Refresh;
                grenade.PreviewChanged += Refresh;
            }
        }

        private void OnDisable()
        {
            if (targeting != null)
            {
                targeting.AimStarted -= Refresh;
                targeting.AimEnded -= Refresh;
            }
            if (overwatch != null)
            {
                overwatch.ChoiceStarted -= Refresh;
                overwatch.ChoiceEnded -= Refresh;
                overwatch.DirectionChanged -= Refresh;
            }
            if (grenade != null)
            {
                grenade.ChoiceStarted -= Refresh;
                grenade.ChoiceEnded -= Refresh;
                grenade.PreviewChanged -= Refresh;
            }
        }

        /// <summary>Personnages à entourer en ce moment (liste vide hors visée, choix de vigilance et visée de grenade).</summary>
        private IReadOnlyList<Unit> CurrentTargets
        {
            get
            {
                if (targeting != null && targeting.IsAiming)
                {
                    return targeting.VisibleTargets;
                }
                if (overwatch != null && overwatch.IsChoosing)
                {
                    return overwatch.WatchedEnemies;
                }
                if (grenade != null && grenade.IsChoosing)
                {
                    return grenade.PreviewUnits;
                }
                return NoUnits;
            }
        }

        /// <summary>Affiche un cercle par cible et cache les autres.</summary>
        private void Refresh()
        {
            int needed = CurrentTargets.Count;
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

            IReadOnlyList<Unit> targets = CurrentTargets;
            Unit selectedTarget = targeting != null && targeting.IsAiming ? targeting.CurrentTarget : null;
            Vector3 baseScale = markerTemplate.transform.localScale;
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * pulseSpeed * 2f * Mathf.PI) * pulseAmplitude;

            for (int i = 0; i < activeCount && i < targets.Count; i++)
            {
                Unit target = targets[i];
                if (target == null)
                {
                    continue;
                }

                bool isSelected = target == selectedTarget;
                markers[i].SetPositionAndRotation(target.transform.position + Vector3.up * heightOffset, Quaternion.identity);
                markers[i].localScale = isSelected ? baseScale * (selectedScale * pulse) : baseScale;
            }
        }
    }
}
