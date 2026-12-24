using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Environnement d'une carte générée (étape 40), dans Assets/Data/Maps/Environment_&lt;Id&gt;.asset :
    /// sol, matériaux du relief, modèles des arbres et des rochers, et réglages du générateur (relief, densité des obstacles).
    /// Pour l'instant, seulement la forêt ; le désert, la neige… viendront avec l'étape sur les environnements.
    /// </summary>
    [CreateAssetMenu(fileName = "Environment", menuName = "Door to Heaven/Maps/Environment")]
    public sealed class MapEnvironmentData : ScriptableObject
    {
        [Tooltip("Identifiant gardé dans la sauvegarde de la mission (« forest »).")]
        [SerializeField] private string id = "forest";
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
        [Tooltip("Arbres (couverture totale) : un modèle tiré au hasard pour chaque arbre.")]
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
                RockDensity = rockDensity
            };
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
    }
}
