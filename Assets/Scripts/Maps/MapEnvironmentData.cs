using System.Collections.Generic;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Environnement d'une carte générée (étape 40), dans Assets/Data/Maps/Environment_&lt;Id&gt;.asset :
    /// sol, matériaux du relief, modèles des arbres et des rochers, et réglages du générateur (relief, densité des obstacles).
    /// Étape 40c : trois environnements (forêt, désert, neige), choisis d'après la description de l'adresse (EnvironmentResolver).
    /// Chacun a aussi son eau et sa lave, son éclairage (jour, aube et crépuscule, nuit), les chances de chaque sorte de site
    /// et l'aspect de certains bâtiments (tentes couleur sable au désert, maisons de bois sombre dans la neige…).
    /// </summary>
    [CreateAssetMenu(fileName = "Environment", menuName = "Door to Heaven/Maps/Environment")]
    public sealed class MapEnvironmentData : ScriptableObject
    {
        [Tooltip("Identifiant gardé dans la sauvegarde de la mission (« forest », « desert », « snow »).")]
        [SerializeField] private string id = EnvironmentChoice.Forest;
        [SerializeField] private string displayName = "Forêt";

        [Header("Sol et relief")]
        [Tooltip("Texture du sol (terrain au niveau 0).")]
        [SerializeField] private TerrainLayer groundLayer;
        [SerializeField] private Material terrainMaterial;
        [Tooltip("Flancs des plateaux.")]
        [SerializeField] private Material cliffMaterial;
        [Tooltip("Dessus des plateaux.")]
        [SerializeField] private Material topMaterial;
        [SerializeField] private Material rampMaterial;
        [Tooltip("Maillage d'une rampe d'un mètre, qui monte vers le nord.")]
        [SerializeField] private Mesh rampMesh;

        [Header("Obstacles")]
        [Tooltip("Arbres (couverture totale) : un modèle tiré au hasard pour chaque arbre. Au désert : cactus et pitons rocheux.")]
        [SerializeField] private GameObject[] treePrefabs = new GameObject[0];
        [Tooltip("Rochers (couverture partielle, détruits par une grenade).")]
        [SerializeField] private GameObject[] rockPrefabs = new GameObject[0];

        [Header("Génération")]
        [SerializeField, Range(0f, 0.6f)] private float hillCoverage = 0.22f;
        [SerializeField, Range(0f, 1f)] private float highGroundShare = 0.3f;
        [SerializeField, Range(0, 3)] private int maxLevel = 2;
        [SerializeField, Min(2f)] private float reliefScale = 11f;
        [SerializeField, Range(0f, 0.4f)] private float treeDensity = 0.08f;
        [SerializeField, Range(0f, 1f)] private float forestPatchiness = 0.7f;
        [SerializeField, Min(2f)] private float forestScale = 9f;
        [SerializeField, Range(0f, 0.2f)] private float rockDensity = 0.03f;

        [Header("Eau et lave (étape 40c)")]
        [Tooltip("Surface de l'eau profonde (mares d'un marais, mer d'un littoral).")]
        [SerializeField] private Material waterMaterial;
        [Tooltip("Surface de la lave (plateau volcanique).")]
        [SerializeField] private Material lavaMaterial;
        [Tooltip("Couleur de la lumière posée au-dessus de la lave.")]
        [SerializeField] private Color lavaLightColor = new Color(1f, 0.45f, 0.12f);

        [Header("Éclairage (étape 40c)")]
        [SerializeField] private MapLightingPreset dayLighting = MapLightingPreset.CreateDefault(EnvironmentChoice.Forest, TimeOfDay.Day);
        [Tooltip("Aube et crépuscule (le soleil vient d'un côté de la carte à l'aube, de l'autre au crépuscule).")]
        [SerializeField] private MapLightingPreset twilightLighting = MapLightingPreset.CreateDefault(EnvironmentChoice.Forest, TimeOfDay.Dusk);
        [SerializeField] private MapLightingPreset nightLighting = MapLightingPreset.CreateDefault(EnvironmentChoice.Forest, TimeOfDay.Night);

        [Header("Sites (étape 40c)")]
        [Tooltip("Chances du village (comparées aux autres : 2 contre 1 = deux fois plus souvent).")]
        [SerializeField, Min(0)] private int villageChance = 1;
        [SerializeField, Min(0)] private int ruinedTempleChance = 1;
        [SerializeField, Min(0)] private int templeChance = 1;
        [SerializeField, Min(0)] private int jaffaCampChance = 1;
        [SerializeField, Min(0)] private int earthOutpostChance = 1;
        [Tooltip("Part des maisons de pierre dans un village.")]
        [SerializeField, Range(0f, 1f)] private float villageStoneShare = 0.45f;
        [Tooltip("Part des maisons de terre crue (enduit) dans un village.")]
        [SerializeField, Range(0f, 1f)] private float villageAdobeShare = 0.40f;
        [Tooltip("Part des maisons de bois dans un village.")]
        [SerializeField, Range(0f, 1f)] private float villageWoodShare = 0.15f;

        [Header("Aspect des bâtiments et des chemins (étape 40c)")]
        [Tooltip("Matériaux qui remplacent ceux du kit pour certains styles (un champ vide garde celui du kit).")]
        [SerializeField] private StructureKitData.StyleMaterials[] styleOverrides = new StructureKitData.StyleMaterials[0];
        [Tooltip("Couche de terrain des chemins (vide : celle du kit).")]
        [SerializeField] private TerrainLayer pathLayer;
        [Tooltip("Dessus des blocs de relief traversés par un chemin (vide : celui du kit).")]
        [SerializeField] private Material pathTop;

        [Header("Autres environnements")]
        [Tooltip("Environnements trouvés grâce à celui-ci : la scène de mission n'a pas besoin de les connaître (étape 84 : le vaisseau).")]
        [SerializeField] private MapEnvironmentData[] linkedEnvironments = new MapEnvironmentData[0];

        public IReadOnlyList<MapEnvironmentData> LinkedEnvironments => linkedEnvironments ?? (linkedEnvironments = new MapEnvironmentData[0]);

        /// <summary>Environnements trouvés grâce à celui-ci (outils d'éditeur, étape 84).</summary>
        public void ConfigureLinks(params MapEnvironmentData[] environments)
        {
            linkedEnvironments = environments ?? new MapEnvironmentData[0];
        }

        public string Id => id;
        public string DisplayName => displayName;
        public TerrainLayer GroundLayer => groundLayer;
        public Material TerrainMaterial => terrainMaterial;
        public Material CliffMaterial => cliffMaterial;
        public Material TopMaterial => topMaterial;
        public Material RampMaterial => rampMaterial;
        public Mesh RampMesh => rampMesh;
        public GameObject[] TreePrefabs => treePrefabs;
        public GameObject[] RockPrefabs => rockPrefabs;
        public Material WaterMaterial => waterMaterial;
        public Material LavaMaterial => lavaMaterial;
        public Color LavaLightColor => lavaLightColor;

        /// <summary>Réglages du générateur pour cet environnement (sans taille ni ennemis : voir MissionMapRules).</summary>
        public MapGenerationSettings CreateGenerationSettings()
        {
            return new MapGenerationSettings
            {
                HillCoverage = hillCoverage,
                HighGroundShare = highGroundShare,
                MaxLevel = maxLevel,
                ReliefScale = reliefScale,
                TreeDensity = treeDensity,
                ForestPatchiness = forestPatchiness,
                ForestScale = forestScale,
                RockDensity = rockDensity,
                SiteWeights = new[] { villageChance, ruinedTempleChance, templeChance, jaffaCampChance, earthOutpostChance },
                VillageStoneShare = villageStoneShare,
                VillageAdobeShare = villageAdobeShare,
                VillageWoodShare = villageWoodShare
            };
        }

        /// <summary>Éclairage d'un moment de la journée (l'aube et le crépuscule partagent le même).</summary>
        public MapLightingPreset GetLighting(TimeOfDay time)
        {
            switch (time)
            {
                case TimeOfDay.Night: return nightLighting;
                case TimeOfDay.Dawn:
                case TimeOfDay.Dusk: return twilightLighting;
                default: return dayLighting;
            }
        }

        /// <summary>Couche de terrain des chemins : celle de l'environnement, sinon celle du kit.</summary>
        public TerrainLayer GetPathLayer(StructureKitData kit)
        {
            return pathLayer != null ? pathLayer : kit != null ? kit.PathLayer : null;
        }

        /// <summary>Dessus des blocs traversés par un chemin : celui de l'environnement, sinon celui du kit.</summary>
        public Material GetPathTop(StructureKitData kit)
        {
            return pathTop != null ? pathTop : kit != null ? kit.PathTop : null;
        }

        /// <summary>
        /// Matériaux d'un style de bâtiment : ceux du kit, remplacés champ par champ par ceux de l'environnement
        /// (null si le style n'est réglé nulle part). Fonctionne aussi sans environnement (kit seul).
        /// </summary>
        public static StructureKitData.StyleMaterials ResolveStyle(MapEnvironmentData environment, StructureKitData kit, StructureStyle style)
        {
            StructureKitData.StyleMaterials baseMaterials = kit != null ? kit.GetStyle(style) : null;
            StructureKitData.StyleMaterials overrides = environment != null ? environment.FindStyleOverride(style) : null;
            if (overrides == null)
            {
                return baseMaterials;
            }
            if (baseMaterials == null)
            {
                return overrides;
            }
            return new StructureKitData.StyleMaterials
            {
                style = style,
                wall = overrides.wall != null ? overrides.wall : baseMaterials.wall,
                floor = overrides.floor != null ? overrides.floor : baseMaterials.floor,
                roof = overrides.roof != null ? overrides.roof : baseMaterials.roof,
                trim = overrides.trim != null ? overrides.trim : baseMaterials.trim
            };
        }

        private StructureKitData.StyleMaterials FindStyleOverride(StructureStyle style)
        {
            if (styleOverrides == null)
            {
                return null;
            }
            foreach (StructureKitData.StyleMaterials entry in styleOverrides)
            {
                if (entry != null && entry.style == style)
                {
                    return entry;
                }
            }
            return null;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique de la scène de mission).</summary>
        public void Configure(string environmentId, string name, TerrainLayer ground, Material terrain, Material cliff, Material top, Material ramp,
            Mesh rampShape, GameObject[] trees, GameObject[] rocks)
        {
            id = environmentId;
            displayName = name;
            groundLayer = ground;
            terrainMaterial = terrain;
            cliffMaterial = cliff;
            topMaterial = top;
            rampMaterial = ramp;
            rampMesh = rampShape;
            treePrefabs = trees ?? new GameObject[0];
            rockPrefabs = rocks ?? new GameObject[0];
        }

        /// <summary>Réglages du générateur (outils d'éditeur, étape 40c).</summary>
        public void ConfigureGeneration(float hills, float highGround, int highestLevel, float hillSize, float trees, float patchiness,
            float groveSize, float rocks)
        {
            hillCoverage = hills;
            highGroundShare = highGround;
            maxLevel = highestLevel;
            reliefScale = hillSize;
            treeDensity = trees;
            forestPatchiness = patchiness;
            forestScale = groveSize;
            rockDensity = rocks;
        }

        /// <summary>Matériaux de l'eau et de la lave (outils d'éditeur, étape 40c).</summary>
        public void ConfigureLiquids(Material water, Material lava, Color lavaLight)
        {
            waterMaterial = water;
            lavaMaterial = lava;
            lavaLightColor = lavaLight;
        }

        /// <summary>Éclairages du jour, de l'aube et du crépuscule, de la nuit (outils d'éditeur, étape 40c ; copiés).</summary>
        public void ConfigureLighting(MapLightingPreset day, MapLightingPreset twilight, MapLightingPreset night)
        {
            if (day != null)
            {
                dayLighting = day.Clone();
            }
            if (twilight != null)
            {
                twilightLighting = twilight.Clone();
            }
            if (night != null)
            {
                nightLighting = night.Clone();
            }
        }

        /// <summary>
        /// Sites et bâtiments (outils d'éditeur, étape 40c) : chances des cinq sortes de sites (village, temple en ruine, temple goa'uld,
        /// camp jaffa, avant-poste terrien), parts des maisons de pierre, de terre crue et de bois, matériaux remplacés, chemins.
        /// </summary>
        public void ConfigureSites(int[] siteChances, float stoneShare, float adobeShare, float woodShare,
            StructureKitData.StyleMaterials[] overrides, TerrainLayer path, Material pathTopMaterial)
        {
            if (siteChances != null && siteChances.Length >= 5)
            {
                villageChance = Mathf.Max(0, siteChances[0]);
                ruinedTempleChance = Mathf.Max(0, siteChances[1]);
                templeChance = Mathf.Max(0, siteChances[2]);
                jaffaCampChance = Mathf.Max(0, siteChances[3]);
                earthOutpostChance = Mathf.Max(0, siteChances[4]);
            }
            villageStoneShare = stoneShare;
            villageAdobeShare = adobeShare;
            villageWoodShare = woodShare;
            styleOverrides = overrides ?? new StructureKitData.StyleMaterials[0];
            pathLayer = path;
            pathTop = pathTopMaterial;
        }
    }
}
