using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Couverture qui explose (étape 69) : fûts de carburant des sites terriens, conteneurs de naquadah des sites goa'uld.
    /// Elle saute quand une explosion la détruit (une réaction en chaîne est possible), ou quand un tir raté la touche :
    /// se cacher derrière est dangereux. L'explosion elle-même est jouée par GrenadeThrower.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DestructibleCover))]
    public sealed class ExplosiveCover : MonoBehaviour
    {
        [Tooltip("Nom affiché au joueur.")]
        [SerializeField] private string displayName = "Fût de carburant";
        [Tooltip("Dégâts à tous les personnages de la zone, sans tenir compte des couvertures.")]
        [SerializeField, Range(1, 10)] private int damage = 3;
        [Tooltip("Rayon de l'explosion en cases (1 : 3 × 3 cases, 2 : 5 × 5 cases).")]
        [SerializeField, Range(1, 3)] private int blastRadius = 1;
        [Tooltip("Chance qu'un tir raté sur quelqu'un caché derrière la fasse exploser, en %.")]
        [SerializeField, Range(0, 100)] private int missChance = 50;

        private static readonly List<ExplosiveCover> ActiveCovers = new List<ExplosiveCover>();
        private bool isTriggered;

        /// <summary>Couvertures explosives encore debout dans la scène.</summary>
        public static IReadOnlyList<ExplosiveCover> Active => ActiveCovers;

        public string DisplayName => displayName;
        public int Damage => damage;
        public int BlastRadius => blastRadius;
        public int MissChance => missChance;

        /// <summary>Réglages appliqués par les outils d'éditeur (création des prefabs).</summary>
        public void Configure(string label, int blastDamage, int radius, int chanceOnMiss)
        {
            displayName = label;
            damage = blastDamage;
            blastRadius = radius;
            missChance = chanceOnMiss;
        }

        /// <summary>Déclenche l'explosion une seule fois : faux si elle est déjà partie (deux fûts voisins se touchent l'un l'autre).</summary>
        public bool TryTrigger()
        {
            if (isTriggered)
            {
                return false;
            }
            isTriggered = true;
            return true;
        }

        public GridPosition GetCell(TacticalGrid grid) => grid.WorldToGrid(transform.position + Vector3.up * 0.1f);

        /// <summary>Couverture explosive posée sur cette case (null : aucune).</summary>
        public static ExplosiveCover FindAt(TacticalGrid grid, GridPosition cell)
        {
            for (int i = 0; i < ActiveCovers.Count; i++)
            {
                if (!ActiveCovers[i].isTriggered && ActiveCovers[i].GetCell(grid) == cell)
                {
                    return ActiveCovers[i];
                }
            }
            return null;
        }

        /// <summary>Couverture explosive derrière laquelle la cible se cache de ce tireur (null : aucune).</summary>
        public static ExplosiveCover FindProtecting(TacticalGrid grid, GridPosition target, GridPosition shooter)
        {
            if (grid == null || ActiveCovers.Count == 0)
            {
                return null;
            }
            foreach (GridPosition direction in GridPosition.CardinalDirections)
            {
                if (CoverEvaluator.IsProtectingSide(target, direction, shooter))
                {
                    ExplosiveCover cover = FindAt(grid, target + direction);
                    if (cover != null)
                    {
                        return cover;
                    }
                }
            }
            return null;
        }

        /// <summary>Vrai si une couverture explosive touche cette case (les 8 cases voisines).</summary>
        public static bool IsNear(TacticalGrid grid, GridPosition cell)
        {
            for (int i = 0; i < ActiveCovers.Count; i++)
            {
                GridPosition other = ActiveCovers[i].GetCell(grid);
                if (other.Level == cell.Level && Mathf.Abs(other.X - cell.X) <= 1 && Mathf.Abs(other.Z - cell.Z) <= 1)
                {
                    return true;
                }
            }
            return false;
        }

        private void OnEnable() => ActiveCovers.Add(this);

        private void OnDisable() => ActiveCovers.Remove(this);
    }
}
