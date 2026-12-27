using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DoorToHeaven.Grid
{
    /// <summary>Morceau de l'étage d'un bâtiment qui gère lui-même son affichage (un mur) : prévenu quand tout l'étage s'efface.</summary>
    public interface IFloorPart
    {
        void SetFloorHidden(bool hidden);
    }

    /// <summary>
    /// Toit d'un bâtiment ou d'une tente (étape 40b). Il s'efface (il ne reste que son ombre) quand un soldat est
    /// à l'intérieur ou quand la souris survole le bâtiment : RoofVisibilityController décide, ce composant applique.
    /// Un toit effacé est transparent pour la souris (PointerRaycast) : on vise alors le sol de l'intérieur.
    /// Ses colliders restent en place : le toit praticable reste une case de la grille et arrête toujours la vue.
    /// Étape 146 : un bâtiment à étage a deux de ces composants, le plancher de l'étage (avec ses murs et ses meubles) et le vrai toit au-dessus.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoofSection : MonoBehaviour
    {
        private static readonly List<RoofSection> activeRoofs = new List<RoofSection>();

        [Tooltip("Cases couvertes par le toit (coin sud-ouest, largeur, profondeur).")]
        [SerializeField] private RectInt footprint;
        [Tooltip("Étage de la grille formé par cette surface : 1 pour un toit plat ou un plancher, 2 pour le toit d'un bâtiment à étage.")]
        [SerializeField, Min(1)] private int level = 1;

        // Du dessous de la dalle au sol : plus que le plus haut des murs, le terrain arrête la vue de toute façon.
        private const float WallHeight = 4f;

        private Renderer[] renderers;
        private IFloorPart[] walls;
        private Bounds volumeCache;
        private bool hasVolume;

        /// <summary>Toits présents dans la scène.</summary>
        public static IReadOnlyList<RoofSection> ActiveRoofs => activeRoofs;

        /// <summary>Prévient qu'un toit vient de s'effacer ou de réapparaître (les calques de cases se redessinent).</summary>
        public static event Action VisibilityChanged;

        public RectInt Footprint => footprint;

        public bool IsHidden { get; private set; }

        /// <summary>Étage de la grille formé par cette surface (1 ; 2 pour le toit d'un bâtiment à étage, où l'on ne monte pas).</summary>
        public int Level => level;

        /// <summary>Toit posé sur cet étage (étape 146) ; null pour un toit ordinaire.</summary>
        public RoofSection Above { get; private set; }

        /// <summary>Étage sous ce toit ; null pour un toit ordinaire ou pour le plancher lui-même.</summary>
        public RoofSection Below { get; private set; }

        /// <summary>Réglage appliqué par le constructeur de cartes.</summary>
        public void Configure(RectInt cells, int gridLevel = 1)
        {
            footprint = cells;
            level = Mathf.Max(1, gridLevel);
        }

        /// <summary>Pose ce toit sur un étage : les deux forment un seul bâtiment pour la caméra et la souris.</summary>
        public void PlaceOn(RoofSection floor)
        {
            Below = floor;
            floor.Above = this;
        }

        /// <summary>Vrai si la colonne (x, z) est sous ce toit.</summary>
        public bool Covers(int x, int z)
        {
            return x >= footprint.xMin && x < footprint.xMax && z >= footprint.yMin && z < footprint.yMax;
        }

        /// <summary>Volume du bâtiment, du sol à la surface du toit (étape 78). Faux si le toit n'a rien d'affichable.</summary>
        public bool TryGetVolume(out Bounds volume)
        {
            if (!hasVolume)
            {
                foreach (Collider surface in GetComponentsInChildren<Collider>())
                {
                    // Le parapet dépasse du toit sans rien cacher d'important : seule la dalle (ou la toile) compte, ni les murs ni les caisses de l'étage.
                    if (surface.GetComponentInParent<EdgeBarrier>() == null && surface.GetComponentInParent<CoverProvider>() == null
                        && surface.GetComponentInParent<RoofSection>() == this)
                    {
                        volumeCache = surface.bounds;
                        hasVolume = true;
                    }
                }
                float top = Above != null && Above.TryGetVolume(out Bounds roof) ? roof.max.y : volumeCache.max.y;
                volumeCache.SetMinMax(new Vector3(footprint.xMin, volumeCache.min.y - WallHeight, footprint.yMin),
                    new Vector3(footprint.xMax, top, footprint.yMax));
            }
            volume = volumeCache;
            return hasVolume;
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
                CollectParts();
            }
            foreach (Renderer roofRenderer in renderers)
            {
                if (roofRenderer != null)
                {
                    roofRenderer.shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
                }
            }
            foreach (IFloorPart part in walls)
            {
                if (part is MonoBehaviour alive && alive != null) // un mur ouvert par une explosion n'existe plus
                {
                    part.SetFloorHidden(hidden);
                }
            }
            return true;
        }

        /// <summary>
        /// Ce qui s'efface avec cette surface. Le toit posé au-dessus a son propre composant ; les murs de l'étage se règlent eux-mêmes, car ils
        /// peuvent aussi être abaissés un par un (WallSection).
        /// </summary>
        private void CollectParts()
        {
            var owned = new List<Renderer>();
            foreach (Renderer part in GetComponentsInChildren<Renderer>(true))
            {
                if (part.GetComponentInParent<RoofSection>(true) == this && part.GetComponentInParent<IFloorPart>(true) == null)
                {
                    owned.Add(part);
                }
            }
            renderers = owned.ToArray();
            walls = Above != null ? GetComponentsInChildren<IFloorPart>(true) : Array.Empty<IFloorPart>();
        }

        /// <summary>Prévient les calques de cases qu'au moins un toit vient de s'effacer ou de réapparaître.</summary>
        public static void NotifyVisibilityChanged()
        {
            VisibilityChanged?.Invoke();
        }

        /// <summary>Vrai si cette case a un toit au-dessus d'elle (étape 146 : l'étage d'une maison est à l'abri, un toit plat ne l'est pas).</summary>
        public static bool IsSheltered(GridPosition position)
        {
            for (int i = 0; i < activeRoofs.Count; i++)
            {
                if (activeRoofs[i].level > position.Level && activeRoofs[i].Covers(position.X, position.Z))
                {
                    return true;
                }
            }
            return false;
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
                if (activeRoofs[i].IsHidden && position.Level >= activeRoofs[i].level && activeRoofs[i].Covers(position.X, position.Z))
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
