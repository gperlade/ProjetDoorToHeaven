using System;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Kit de construction des sites (étape 40b) : matériaux de chaque style de mur, portes, échelles, chemins,
    /// et prefabs des objets de décor (caisses, tonneaux, colonnes, statues, braseros, foyer).
    /// Créé par l'outil d'éditeur (StructureAssetsBuilder) à partir des textures et modèles CC0 de Poly Haven ;
    /// lu par StructureBuilder quand la carte est construite au lancement de la mission.
    /// </summary>
    [CreateAssetMenu(fileName = "StructureKit", menuName = "Door to Heaven/Maps/Structure Kit")]
    public sealed class StructureKitData : ScriptableObject
    {
        /// <summary>Matériaux d'un style de bâtiment ou de mur.</summary>
        [Serializable]
        public sealed class StyleMaterials
        {
            public StructureStyle style;
            [Tooltip("Murs, murets.")]
            public Material wall;
            [Tooltip("Sol intérieur (vide : pas de sol posé, terre battue).")]
            public Material floor;
            [Tooltip("Toit plat ou toile de tente.")]
            public Material roof;
            [Tooltip("Encadrements de portes et de fenêtres, poteaux d'angle, bandeaux (doré pour le temple intact).")]
            public Material trim;
        }

        [SerializeField] private StyleMaterials[] styles = new StyleMaterials[0];

        [Header("Portes et échelles")]
        [SerializeField] private Material woodDoor;
        [SerializeField] private Material metalDoor;
        [SerializeField] private Material goldDoor;
        [SerializeField] private Material ladder;

        [Header("Chemins")]
        [Tooltip("Couche de terrain peinte sous les chemins (terre battue).")]
        [SerializeField] private TerrainLayer pathLayer;
        [Tooltip("Dessus des blocs de relief traversés par un chemin.")]
        [SerializeField] private Material pathTop;

        [Header("Objets de décor")]
        [SerializeField] private GameObject woodenCrate;
        [SerializeField] private GameObject goauldCrate;
        [SerializeField] private GameObject militaryCrate;
        [SerializeField] private GameObject barrel;
        [Tooltip("Fût métallique de l'avant-poste terrien (le tonneau en bois sert ailleurs).")]
        [SerializeField] private GameObject fuelDrum;
        [SerializeField] private GameObject column;
        [SerializeField] private GameObject templeColumn;
        [SerializeField] private GameObject statue;
        [SerializeField] private GameObject brazier;
        [SerializeField] private GameObject firePit;

        public TerrainLayer PathLayer => pathLayer;
        public Material PathTop => pathTop;
        public Material Ladder => ladder;

        /// <summary>Matériaux d'un style (null si le style n'est pas réglé).</summary>
        public StyleMaterials GetStyle(StructureStyle style)
        {
            foreach (StyleMaterials entry in styles)
            {
                if (entry != null && entry.style == style)
                {
                    return entry;
                }
            }
            return null;
        }

        /// <summary>Matériau des portes d'un style de bâtiment.</summary>
        public Material GetDoor(StructureStyle style)
        {
            switch (style)
            {
                case StructureStyle.Metal: return metalDoor != null ? metalDoor : woodDoor;
                case StructureStyle.Temple: return goldDoor != null ? goldDoor : woodDoor;
                default: return woodDoor;
            }
        }

        /// <summary>
        /// Prefab d'un objet de décor du plan, selon le site : caisses goa'uld au camp et aux temples, caisses militaires et fûts
        /// à l'avant-poste, colonnes dorées au temple intact.
        /// </summary>
        public GameObject GetProp(char symbol, SiteKind site)
        {
            switch (symbol)
            {
                case MapLayout.CrateSymbol:
                    if (site == SiteKind.EarthOutpost) return militaryCrate;
                    if (site == SiteKind.JaffaCamp || site == SiteKind.Temple || site == SiteKind.RuinedTemple) return goauldCrate;
                    return woodenCrate;
                case MapLayout.BarrelSymbol: return site == SiteKind.EarthOutpost && fuelDrum != null ? fuelDrum : barrel;
                case MapLayout.ColumnSymbol: return site == SiteKind.Temple ? templeColumn : column;
                case MapLayout.StatueSymbol: return statue;
                case MapLayout.BrazierSymbol: return brazier;
                case MapLayout.FirePitSymbol: return firePit != null ? firePit : brazier;
                default: return null;
            }
        }

        /// <summary>Réglage appliqué par l'outil d'éditeur.</summary>
        public void Configure(StyleMaterials[] styleMaterials, Material woodDoorMaterial, Material metalDoorMaterial, Material goldDoorMaterial,
            Material ladderMaterial, TerrainLayer path, Material pathTopMaterial)
        {
            styles = styleMaterials ?? new StyleMaterials[0];
            woodDoor = woodDoorMaterial;
            metalDoor = metalDoorMaterial;
            goldDoor = goldDoorMaterial;
            ladder = ladderMaterial;
            pathLayer = path;
            pathTop = pathTopMaterial;
        }

        /// <summary>Prefabs des objets de décor (outil d'éditeur).</summary>
        public void ConfigureProps(GameObject wooden, GameObject goauld, GameObject military, GameObject barrelPrefab, GameObject fuelDrumPrefab,
            GameObject columnPrefab, GameObject templeColumnPrefab, GameObject statuePrefab, GameObject brazierPrefab, GameObject firePitPrefab)
        {
            woodenCrate = wooden;
            goauldCrate = goauld;
            militaryCrate = military;
            barrel = barrelPrefab;
            fuelDrum = fuelDrumPrefab;
            column = columnPrefab;
            templeColumn = templeColumnPrefab;
            statue = statuePrefab;
            brazier = brazierPrefab;
            firePit = firePitPrefab;
        }
    }
}
