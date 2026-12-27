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
        [Tooltip("Pilier de béton de l'intérieur de la base (étape 56).")]
        [SerializeField] private GameObject basePillar;

        [Tooltip("Conteneur de naquadah, qui explose (étape 69) : remplace une partie des caisses goa'uld.")]
        [SerializeField] private GameObject naquadahContainer;
        [Tooltip("Part des caisses goa'uld remplacées par un conteneur de naquadah.")]
        [SerializeField, Range(0f, 1f)] private float containerShare = 0.35f;

        [Tooltip("Coffre des caches ennemies (étape 71).")]
        [SerializeField] private GameObject cacheChest;

        public GameObject CacheChest => cacheChest;

        [Tooltip("Commande de l'iris, dans la salle de contrôle de la base (étape 72).")]
        [SerializeField] private GameObject irisConsole;

        public GameObject IrisConsole => irisConsole;

        /// <summary>Commande de l'iris (outil d'éditeur, étape 72), ajoutée à un kit déjà créé.</summary>
        public void ConfigureIrisConsole(GameObject console)
        {
            irisConsole = console;
        }

        /// <summary>Coffre des caches (outil d'éditeur, étape 71), ajouté à un kit déjà créé.</summary>
        public void ConfigureCacheChest(GameObject chest)
        {
            cacheChest = chest;
        }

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

        /// <summary>Sites tenus par les Terriens : caisses militaires et fûts.</summary>
        private static bool IsMilitary(SiteKind site) => site == SiteKind.EarthOutpost || site == SiteKind.StargateBase;

        /// <summary>Sites tenus par les Goa'uld : caisses et conteneurs de naquadah.</summary>
        private static bool IsGoauld(SiteKind site) => site == SiteKind.JaffaCamp || site == SiteKind.Temple || site == SiteKind.RuinedTemple
            || site == SiteKind.GoauldShip || site == SiteKind.CrashedShip || site == SiteKind.NaquadahMine || site == SiteKind.Pyramid || site == SiteKind.Fortress;

        /// <summary>Part des caisses qui sont des conteneurs de naquadah dans une mine (étape 143) : c'est ce qu'on y extrait.</summary>
        private const float MineShare = 0.6f;

        /// <summary>Objet de décor d'une case : comme GetProp, avec des conteneurs de naquadah parmi les caisses goa'uld (toujours les mêmes pour une carte).</summary>
        public GameObject GetProp(char symbol, SiteKind site, int x, int z, int seed)
        {
            return symbol == MapLayout.CrateSymbol && naquadahContainer != null && IsGoauld(site)
                && MapRandom.Hash01(x, z, seed, 69) < (site == SiteKind.NaquadahMine ? Mathf.Max(containerShare, MineShare) : containerShare)
                ? naquadahContainer : GetProp(symbol, site);
        }

        /// <summary>Même chose dans un dépôt de munitions (étape 93) : la plupart des caisses et des tonneaux explosent, sur tous les sites.</summary>
        public GameObject GetDepotProp(char symbol, SiteKind site, int x, int z, int seed)
        {
            GameObject explosive = symbol == MapLayout.CrateSymbol && !IsMilitary(site) ? naquadahContainer
                : symbol == MapLayout.CrateSymbol || symbol == MapLayout.BarrelSymbol ? fuelDrum : null;
            return explosive != null && MapRandom.Hash01(x, z, seed, 93) < MissionConditionRules.AmmoDepotShare ? explosive : GetProp(symbol, site, x, z, seed);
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
                    if (IsMilitary(site)) return militaryCrate;
                    if (IsGoauld(site)) return goauldCrate;
                    return woodenCrate;
                case MapLayout.BarrelSymbol:
                    if (site == SiteKind.GoauldShip || site == SiteKind.CrashedShip) return goauldCrate; // pas de tonneau en bois à bord (étape 84)
                    return IsMilitary(site) && fuelDrum != null ? fuelDrum : barrel;
                case MapLayout.ColumnSymbol:
                    if (site == SiteKind.StargateBase && basePillar != null) return basePillar;
                    return site == SiteKind.Temple || site == SiteKind.Pyramid || site == SiteKind.Fortress || site == SiteKind.GoauldShip || site == SiteKind.CrashedShip ? templeColumn : column;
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

        /// <summary>Pilier de la base (outil d'éditeur, étape 56), ajouté à un kit déjà créé sans toucher à ses autres réglages.</summary>
        public void ConfigureBasePillar(GameObject pillar)
        {
            basePillar = pillar;
        }

        public bool HasBasePillar => basePillar != null;

        /// <summary>Conteneur de naquadah (outil d'éditeur, étape 69), ajouté à un kit déjà créé.</summary>
        public void ConfigureNaquadahContainer(GameObject container)
        {
            naquadahContainer = container;
        }

        public bool HasNaquadahContainer => naquadahContainer != null;
        public GameObject FuelDrum => fuelDrum;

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
