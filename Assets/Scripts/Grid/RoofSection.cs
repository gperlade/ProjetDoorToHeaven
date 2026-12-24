using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Toit d'un bâtiment ou d'une tente (étape 40b). Il s'efface (il ne reste que son ombre) quand un soldat est
    /// à l'intérieur ou quand la souris survole le bâtiment : RoofVisibilityController décide, ce composant applique.
    /// Un toit effacé est transparent pour la souris (PointerRaycast) : on vise alors le sol de l'intérieur.
    /// Ses colliders restent en place : le toit praticable reste une case de la grille et arrête toujours la vue.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoofSection : MonoBehaviour
    {
        private static readonly List<RoofSection> activeRoofs = new List<RoofSection>();

        [Tooltip("Cases couvertes par le toit (coin sud-ouest, largeur, profondeur).")]
        [SerializeField] private RectInt footprint;

        private Renderer[] renderers;

        /// <summary>Toits présents dans la scène.</summary>
        public static IReadOnlyList<RoofSection> ActiveRoofs => activeRoofs;

        /// <summary>Prévient qu'un toit vient de s'effacer ou de réapparaître (les calques de cases se redessinent).</summary>
        public static event Action VisibilityChanged;

        public RectInt Footprint => footprint;

        public bool IsHidden { get; private set; }

        /// <summary>Réglage appliqué par le constructeur de cartes.</summary>
        public void Configure(RectInt cells)
        {
            footprint = cells;
        }

        /// <summary>Vrai si la colonne (x, z) est sous ce toit.</summary>
        public bool Covers(int x, int z)
        {
            return x >= footprint.xMin && x < footprint.xMax && z >= footprint.yMin && z < footprint.yMax;
        }

        /// <summary>
        /// Efface le toit (seule son ombre reste) ou le fait réapparaître. Retourne vrai s'il a changé :
        /// l'appelant prévient alors une seule fois, pour tous les toits, avec NotifyVisibilityChanged.
        /// </summary>
        public bool SetHidden(bool hidden)
        {
            if (hidden == IsHidden)
            {
                return false;
            }
            IsHidden = hidden;
            if (renderers == null)
            {
                renderers = GetComponentsInChildren<Renderer>(true);
            }
            foreach (Renderer roofRenderer in renderers)
            {
                if (roofRenderer != null)
                {
                    roofRenderer.shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
                }
            }
            return true;
        }

        /// <summary>Prévient les calques de cases qu'au moins un toit vient de s'effacer ou de réapparaître.</summary>
        public static void NotifyVisibilityChanged()
        {
            VisibilityChanged?.Invoke();
        }

        /// <summary>Vrai si la case est sur un toit effacé (les calques de cases ne la dessinent pas).</summary>
        public static bool IsCellHidden(GridPosition position)
        {
            if (position.Level == 0)
            {
                return false;
            }
            for (int i = 0; i < activeRoofs.Count; i++)
            {
                if (activeRoofs[i].IsHidden && activeRoofs[i].Covers(position.X, position.Z))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Vrai si le collider fait partie d'un toit effacé (la souris passe au travers).</summary>
        public static bool IsPartOfHiddenRoof(Collider collider)
        {
            if (collider == null)
            {
                return false;
            }
            RoofSection roof = collider.GetComponentInParent<RoofSection>();
            return roof != null && roof.IsHidden;
        }

        private void OnEnable()
        {
            activeRoofs.Add(this);
        }

        private void OnDisable()
        {
            activeRoofs.Remove(this);
            if (IsHidden)
            {
                IsHidden = false;
                VisibilityChanged?.Invoke();
            }
        }
    }
}
