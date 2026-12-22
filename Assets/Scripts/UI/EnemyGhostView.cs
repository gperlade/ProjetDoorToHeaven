using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Silhouettes grises (GameDesign, section « Brouillard de guerre ») : quand un garde déjà vu sort du champ de vision,
    /// une silhouette reste à sa dernière position connue. Elle disparaît quand le garde réapparaît, quand un soldat
    /// revoit cette case (le garde n'y est plus) ou quand le garde est éliminé. Aucune silhouette au départ de la mission.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyGhostView : MonoBehaviour
    {
        [Tooltip("Vision de l'escouade. Si vide, elle est recherchée.")]
        [SerializeField] private SquadVision vision;
        [Tooltip("Modèle de silhouette (objet désactivé), copié pour chaque garde.")]
        [SerializeField] private GameObject ghostTemplate;

        /// <summary>État d'un garde suivi : déjà vu par le joueur, et sa silhouette (créée à la demande).</summary>
        private sealed class TrackedGuard
        {
            public UnitVisibility Visibility;
            public bool HasBeenSeen;
            public GameObject Ghost;
            public GridPosition GhostCell;
        }

        private readonly List<TrackedGuard> guards = new List<TrackedGuard>();

        /// <summary>Nombre de silhouettes affichées (pour les tests et le débogage).</summary>
        public int ActiveGhostCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < guards.Count; i++)
                {
                    if (guards[i].Ghost != null && guards[i].Ghost.activeSelf)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(SquadVision squadVision, GameObject template)
        {
            vision = squadVision;
            ghostTemplate = template;
        }

        private void Awake()
        {
            if (vision == null)
            {
                vision = FindAnyObjectByType<SquadVision>();
            }
            if (ghostTemplate != null)
            {
                ghostTemplate.SetActive(false);
            }
        }

        private void Start()
        {
            foreach (UnitVisibility visibility in FindObjectsByType<UnitVisibility>())
            {
                guards.Add(new TrackedGuard { Visibility = visibility });
                visibility.VisibilityChanged += OnVisibilityChanged;
                visibility.Unit.Eliminated += OnGuardEliminated;
            }
            if (vision != null)
            {
                vision.SeenCellsChanged += OnSeenCellsChanged;
                vision.VisionChanged += OnVisionChanged;
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < guards.Count; i++)
            {
                UnitVisibility visibility = guards[i].Visibility;
                if (visibility != null)
                {
                    visibility.VisibilityChanged -= OnVisibilityChanged;
                    visibility.Unit.Eliminated -= OnGuardEliminated;
                }
            }
            if (vision != null)
            {
                vision.SeenCellsChanged -= OnSeenCellsChanged;
                vision.VisionChanged -= OnVisionChanged;
            }
        }

        private TrackedGuard Find(UnitVisibility visibility)
        {
            for (int i = 0; i < guards.Count; i++)
            {
                if (guards[i].Visibility == visibility)
                {
                    return guards[i];
                }
            }
            return null;
        }

        private void OnVisibilityChanged(UnitVisibility visibility)
        {
            TrackedGuard guard = Find(visibility);
            if (guard == null)
            {
                return;
            }

            if (visibility.IsVisible)
            {
                guard.HasBeenSeen = true;
                HideGhost(guard);
                return;
            }

            // Disparition au départ de la mission (jamais vu) : pas de silhouette.
            if (!guard.HasBeenSeen || !TargetFinder.IsInPlay(visibility.Unit) || ghostTemplate == null)
            {
                return;
            }
            ShowGhost(guard);
        }

        private void ShowGhost(TrackedGuard guard)
        {
            Transform unitTransform = guard.Visibility.transform;
            if (guard.Ghost == null)
            {
                guard.Ghost = Instantiate(ghostTemplate, transform);
                guard.Ghost.name = "Ghost_" + guard.Visibility.Unit.DisplayName;
            }
            guard.Ghost.transform.SetPositionAndRotation(unitTransform.position, unitTransform.rotation);
            TacticalGrid grid = vision != null ? vision.Grid : null;
            guard.GhostCell = grid != null ? grid.WorldToGrid(unitTransform.position) : guard.Visibility.Unit.GridPosition;
            guard.Ghost.SetActive(true);
        }

        private static void HideGhost(TrackedGuard guard)
        {
            if (guard.Ghost != null && guard.Ghost.activeSelf)
            {
                guard.Ghost.SetActive(false);
            }
        }

        /// <summary>Un soldat revoit la case d'une silhouette : le garde n'y est plus (sinon il serait montré).</summary>
        private void OnSeenCellsChanged()
        {
            for (int i = 0; i < guards.Count; i++)
            {
                TrackedGuard guard = guards[i];
                if (guard.Ghost != null && guard.Ghost.activeSelf && vision.IsCellSeen(guard.GhostCell))
                {
                    HideGhost(guard);
                }
            }
        }

        /// <summary>Retient les gardes vus (y compris ceux visibles dès le départ, qui n'ont pas changé d'état).</summary>
        private void OnVisionChanged()
        {
            for (int i = 0; i < guards.Count; i++)
            {
                if (guards[i].Visibility != null && guards[i].Visibility.IsVisible)
                {
                    guards[i].HasBeenSeen = true;
                }
            }
        }

        private void OnGuardEliminated(Unit unit)
        {
            for (int i = 0; i < guards.Count; i++)
            {
                if (guards[i].Visibility != null && guards[i].Visibility.Unit == unit)
                {
                    HideGhost(guards[i]);
                }
            }
        }
    }
}
