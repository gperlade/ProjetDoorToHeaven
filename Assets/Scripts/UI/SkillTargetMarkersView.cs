using System.Collections.Generic;
using DoorToHeaven.Grid;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Cercles verts posés au sol sous les alliés qu'on peut choisir pour une compétence (Soins, Coordination).
    /// Les cercles sont des copies d'un modèle (enfant désactivé), créées à la demande puis réutilisées.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SkillTargetMarkersView : MonoBehaviour
    {
        [Tooltip("Compétences actives à suivre. Si vide, celles de la scène sont recherchées.")]
        [SerializeField] private SkillController skills;
        [Tooltip("Modèle de cercle (objet désactivé), copié pour chaque allié possible.")]
        [SerializeField] private GameObject markerTemplate;
        [Tooltip("Hauteur au-dessus du sol, pour que le cercle ne soit pas caché par la surface.")]
        [SerializeField, Min(0f)] private float heightOffset = GroundOverlay.MarkerHeight;

        private readonly List<Transform> markers = new List<Transform>();
        private int activeCount;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(SkillController controller, GameObject template)
        {
            skills = controller;
            markerTemplate = template;
        }

        private void Awake()
        {
            if (skills == null)
            {
                skills = FindAnyObjectByType<SkillController>();
            }
            if (markerTemplate != null)
            {
                markerTemplate.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (skills != null)
            {
                skills.ChoiceStarted += Refresh;
                skills.ChoiceEnded += Refresh;
                skills.CandidatesChanged += Refresh;
            }
        }

        private void OnDisable()
        {
            if (skills != null)
            {
                skills.ChoiceStarted -= Refresh;
                skills.ChoiceEnded -= Refresh;
                skills.CandidatesChanged -= Refresh;
            }
        }

        /// <summary>Un cercle par allié possible, les autres sont cachés.</summary>
        private void Refresh()
        {
            int needed = skills != null ? skills.Candidates.Count : 0;
            while (markers.Count < needed && markerTemplate != null)
            {
                GameObject copy = Instantiate(markerTemplate, transform);
                copy.name = "SkillTargetMarker_" + (markers.Count + 1);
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
            if (activeCount == 0 || skills == null)
            {
                return;
            }

            IReadOnlyList<Unit> candidates = skills.Candidates;
            for (int i = 0; i < activeCount && i < candidates.Count; i++)
            {
                if (candidates[i] != null)
                {
                    markers[i].SetPositionAndRotation(candidates[i].transform.position + Vector3.up * heightOffset, Quaternion.identity);
                }
            }
        }
    }
}
