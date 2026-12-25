using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Grid;
using DoorToHeaven.Combat;
using UnityEngine;
using DoorToHeaven.Vision;
using DoorToHeaven.Units;
using DoorToHeaven.Maps;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Silhouettes grises (GameDesign, section « Brouillard de guerre ») : quand un garde déjà vu sort du champ de vision,
    /// une silhouette reste à sa dernière position connue. Elle disparaît quand le garde réapparaît, quand un soldat
    /// revoit cette case (le garde n'y est plus) ou quand le garde est éliminé. Aucune silhouette au départ de la mission,
    /// sauf si une sonde est passée avant l'équipe (étape 51) : elle a repéré les ennemis qui étaient dehors.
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

        private MissionMapBuilder map;
        private bool probeRead;

        /// <summary>Ennemis dehors repérés par la sonde (étape 51), au début de la mission.</summary>
        public int ScoutedCount { get; private set; }

        /// <summary>La sonde a montré ce nombre d'ennemis (étape 51).</summary>
        public event System.Action<int> EnemiesScouted;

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
            map = FindAnyObjectByType<MissionMapBuilder>();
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
            TacticalGrid grid = vision != null ? vision.Grid : null;
            PlaceGhost(guard, grid != null ? grid.WorldToGrid(unitTransform.position) : guard.Visibility.Unit.GridPosition,
                unitTransform.position, unitTransform.rotation);
        }

        private void PlaceGhost(TrackedGuard guard, GridPosition cell, Vector3 position, Quaternion rotation)
        {
            if (guard.Ghost == null)
            {
                guard.Ghost = Instantiate(ghostTemplate, transform);
                guard.Ghost.name = "Ghost_" + guard.Visibility.Unit.DisplayName;
            }
            guard.Ghost.transform.SetPositionAndRotation(position, rotation);
            guard.GhostCell = cell;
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
            ShowScoutedEnemies();
        }

        /// <summary>Ce que le joueur a déjà vu de cet ennemi, pour la sauvegarde en mission (étape 55).</summary>
        internal void Capture(Unit enemy, UnitSnapshot saved)
        {
            TrackedGuard guard = enemy.TryGetComponent(out UnitVisibility visibility) ? Find(visibility) : null;
            if (guard == null)
            {
                return;
            }
            saved.seenBefore = guard.HasBeenSeen;
            saved.ghost = guard.Ghost != null && guard.Ghost.activeSelf;
            if (saved.ghost)
            {
                saved.ghostCell = new SavedCell(guard.GhostCell);
                saved.ghostYaw = guard.Ghost.transform.eulerAngles.y;
            }
        }

        /// <summary>Remet la silhouette là où l'ennemi avait été vu (et non là où il est). Le rapport de la sonde n'est plus annoncé.</summary>
        internal void RestoreState(Unit enemy, UnitSnapshot saved)
        {
            probeRead = true;
            TrackedGuard guard = enemy.TryGetComponent(out UnitVisibility visibility) ? Find(visibility) : null;
            if (guard == null)
            {
                return;
            }
            guard.HasBeenSeen = saved.seenBefore;
            TacticalGrid grid = vision != null ? vision.Grid : null;
            if (saved.ghost && ghostTemplate != null && grid != null)
            {
                GridPosition cell = saved.ghostCell.ToPosition();
                PlaceGhost(guard, cell, grid.GridToWorld(cell), Quaternion.Euler(0f, saved.ghostYaw, 0f));
            }
        }

        /// <summary>Une fois, au début : une silhouette pour chaque ennemi vu dehors par la sonde. À l'intérieur d'un bâtiment, elle n'a rien vu.</summary>
        private void ShowScoutedEnemies()
        {
            if (probeRead)
            {
                return;
            }
            probeRead = true;
            if (map == null || map.Plan == null || !map.Plan.probed || map.Layout == null || ghostTemplate == null)
            {
                return;
            }
            for (int i = 0; i < guards.Count; i++)
            {
                UnitVisibility visibility = guards[i].Visibility;
                if (visibility == null || !TargetFinder.IsInPlay(visibility.Unit) || !visibility.Unit.IsPlacedOnGrid
                    || map.Layout.IsUnderRoof(visibility.Unit.GridPosition.X, visibility.Unit.GridPosition.Z))
                {
                    continue;
                }
                ScoutedCount++;
                if (!visibility.IsVisible)
                {
                    ShowGhost(guards[i]);
                }
            }
            EnemiesScouted?.Invoke(ScoutedCount);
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
