using System;
using System.Collections.Generic;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Tir volontaire sur un fût ou un conteneur explosif (étape 87), à côté de TargetingController qui l'ajoute au lancement.
    /// En visée d'un tir normal, un clic sur une couverture explosive à portée et en vue la choisit : l'explosion est prévue, réactions en
    /// chaîne comprises. Un second clic (ou Entrée) tire. Elle ne bouge pas : le tir touche toujours.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ExplosiveTargeting : MonoBehaviour
    {
        private readonly List<ExplosiveCover> targets = new List<ExplosiveCover>();
        private readonly List<GridPosition> blastCells = new List<GridPosition>();
        private readonly List<Unit> victims = new List<Unit>();
        private readonly List<DestructibleCover> covers = new List<DestructibleCover>();
        private GrenadeThrower explosives;

        /// <summary>Prévient que les cibles, la cible choisie ou l'aperçu ont changé.</summary>
        public event Action Changed;

        /// <summary>Couvertures explosives à portée et en vue du tireur (vide hors de la visée d'un tir normal).</summary>
        public IReadOnlyList<ExplosiveCover> Targets => targets;

        /// <summary>Couverture explosive choisie (null : aucune).</summary>
        public ExplosiveCover Current { get; private set; }

        /// <summary>Cases, personnages et couvertures que l'explosion choisie touchera, réactions en chaîne comprises.</summary>
        public IReadOnlyList<GridPosition> BlastCells => blastCells;
        public IReadOnlyList<Unit> Victims => victims;

        /// <summary>Nombre de couvertures explosives qui sauteront (1 : pas de réaction en chaîne).</summary>
        public int ExplosionCount { get; private set; }

        /// <summary>Début de la visée : cherche les couvertures explosives que ce tireur peut toucher.</summary>
        internal void Begin(TacticalGrid grid, Unit shooter, float rangeInCells, LayerMask sightBlockers)
        {
            targets.Clear();
            Clear(false);
            foreach (ExplosiveCover cover in ExplosiveCover.Active)
            {
                if (CanHit(grid, shooter, cover, rangeInCells, sightBlockers))
                {
                    targets.Add(cover);
                }
            }
            Changed?.Invoke();
        }

        internal void End()
        {
            targets.Clear();
            Clear(false);
            Changed?.Invoke();
        }

        /// <summary>Oublie la couverture choisie (un ennemi vient d'être visé).</summary>
        internal void Clear(bool notify = true)
        {
            bool had = Current != null;
            Current = null;
            ExplosionCount = 0;
            blastCells.Clear();
            victims.Clear();
            covers.Clear();
            if (notify && had)
            {
                Changed?.Invoke();
            }
        }

        /// <summary>Choisit une couverture explosive de la liste et prévoit son explosion. Faux si elle n'est pas une cible possible.</summary>
        public bool Select(TacticalGrid grid, ExplosiveCover cover)
        {
            if (grid == null || cover == null || !targets.Contains(cover))
            {
                return false;
            }
            Clear(false);
            Current = cover;
            if (explosives == null)
            {
                explosives = FindAnyObjectByType<GrenadeThrower>();
            }
            if (explosives != null)
            {
                explosives.PreviewChain(cover.GetCell(grid), cover.BlastRadius, cover.Damage, blastCells, victims, covers);
                victims.RemoveAll(IsHiddenFromPlayer); // brouillard de guerre : les ennemis cachés ne sont pas annoncés
            }
            foreach (DestructibleCover destroyed in covers)
            {
                ExplosionCount += destroyed != null && destroyed.TryGetComponent(out ExplosiveCover _) ? 1 : 0;
            }
            ExplosionCount = Mathf.Max(1, ExplosionCount);
            Changed?.Invoke();
            return true;
        }

        private static bool IsHiddenFromPlayer(Unit unit) => !UnitVisibility.IsVisibleToPlayer(unit);

        /// <summary>Couverture explosive de la liste touchée par ce rayon de la souris (null : aucune).</summary>
        internal ExplosiveCover Find(TacticalGrid grid, Ray ray, float maxDistance, LayerMask layers)
        {
            if (targets.Count == 0 || !Physics.Raycast(ray, out RaycastHit hit, maxDistance, layers, QueryTriggerInteraction.Ignore))
            {
                return null;
            }
            ExplosiveCover cover = hit.collider.GetComponentInParent<ExplosiveCover>();
            if (cover == null && grid != null)
            {
                cover = ExplosiveCover.FindAt(grid, grid.WorldToGrid(hit.point + Vector3.up * 0.1f)); // clic sur le sol de sa case
            }
            return cover != null && targets.Contains(cover) ? cover : null;
        }

        /// <summary>
        /// Vrai si le tireur peut toucher cette couverture : à portée, et vue par au moins un des trois points d'où il se penche
        /// (comme LineOfSight). Elle ne se cache pas elle-même.
        /// </summary>
        public static bool CanHit(TacticalGrid grid, Unit shooter, ExplosiveCover cover, float rangeInCells, LayerMask sightBlockers)
        {
            if (grid == null || shooter == null || cover == null || !shooter.IsPlacedOnGrid)
            {
                return false;
            }
            Vector3 feet = grid.GridToWorld(shooter.GridPosition);
            Vector3 target = cover.transform.position + Vector3.up * AimHeight;
            Vector3 flat = target - feet;
            flat.y = 0f;
            if (flat.magnitude > rangeInCells * grid.CellSize || flat.sqrMagnitude < 0.0001f)
            {
                return false;
            }
            Vector3 side = Vector3.Cross(Vector3.up, flat.normalized) * LineOfSight.LeanOffset;
            for (int i = -1; i <= 1; i++)
            {
                Vector3 eye = feet + Vector3.up * LineOfSight.EyeHeight + side * i;
                if (!Physics.Linecast(eye, target, out RaycastHit hit, sightBlockers, QueryTriggerInteraction.Ignore)
                    || hit.collider.GetComponentInParent<ExplosiveCover>() == cover)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Hauteur visée sur un fût ou un conteneur (90 cm de haut), en mètres.</summary>
        public const float AimHeight = 0.6f;
    }
}
