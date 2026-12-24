using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Deployment;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Construit la carte de la mission au lancement de la scène (étape 40), avant tous les autres systèmes :
    /// 1. choisit le plan : carte générée (graine, type et environnement de la mission en cours) ou carte de test (ForestTest) ;
    /// 2. construit le décor (MapWorldBuilder) et règle la grille, la caméra, la zone de déploiement et le début de la mission ;
    /// 3. crée les soldats (configurés par la campagne avant leur démarrage) et les ennemis (type, nom, groupe).
    /// Les personnages sont créés désactivés, réglés, puis activés : leur Awake voit leurs réglages définitifs.
    /// Hors campagne (scène lancée directement dans l'éditeur) : carte générée au hasard, ou réglages « Hors campagne » ci-dessous.
    /// </summary>
    [DefaultExecutionOrder(-2000)] // avant CampaignMissionBridge (-1000), les personnages (-100) et tous les autres systèmes
    [DisallowMultipleComponent]
    public sealed class MissionMapBuilder : MonoBehaviour
    {
        private const string LogPrefix = "[MissionMapBuilder] ";

        /// <summary>Ennemi d'un type (clé du plan, fiche, modèle 3D).</summary>
        [Serializable]
        public sealed class EnemyTypeEntry
        {
            public EnemyTypeData type;
            [Tooltip("Prefab de ce type (vide : prefab ennemi par défaut, modèle du garde).")]
            public GameObject prefab;
        }

        [Header("Cartes")]
        [Tooltip("Environnements des cartes générées ; le premier sert aussi aux matériaux de la carte de test.")]
        [SerializeField] private MapEnvironmentData[] environments = new MapEnvironmentData[0];
        [Tooltip("Carte faite à la main (ForestTest) : mission de test et missions commencées avant l'étape 40.")]
        [SerializeField] private TextAsset testMap;

        [Header("Hors campagne (scène lancée directement)")]
        [Tooltip("Jouer la carte de test au lieu d'une carte générée.")]
        [SerializeField] private bool offCampaignUseTestMap;
        [Tooltip("Graine de la carte générée (0 : une nouvelle carte à chaque lancement ; la graine est écrite dans la Console).")]
        [SerializeField] private int offCampaignSeed;
        [Tooltip("Description de l'adresse (« Désert de sable rouge », « Marais brumeux »…) qui choisit l'environnement. "
            + "Vide : un des environnements de la découverte des adresses, tiré au hasard.")]
        [SerializeField] private string offCampaignDescription = string.Empty;
        [Tooltip("Moment de la journée (Au hasard : comme au départ par la porte).")]
        [SerializeField] private OffCampaignTime offCampaignTime = OffCampaignTime.Random;

        [Header("Décor commun")]
        [SerializeField] private GameObject stargatePrefab;
        [SerializeField] private GameObject dialDevicePrefab;
        [SerializeField] private int groundLayer;

        [Header("Bâtiments (étape 40b)")]
        [Tooltip("Kit de construction : matériaux des murs, portes, échelles et chemins, objets de décor.")]
        [SerializeField] private StructureKitData structureKit;
        [Tooltip("Calque des obstacles : murs, murets, portes et toiles de tente y sont posés.")]
        [SerializeField] private int obstacleLayer;

        [Header("Personnages")]
        [SerializeField] private GameObject soldierPrefab;
        [SerializeField] private GameObject defaultEnemyPrefab;
        [SerializeField] private EnemyTypeEntry[] enemyTypes = new EnemyTypeEntry[0];
        [Tooltip("Classes des soldats hors campagne, dans l'ordre des positions de départ (la campagne donne les siennes).")]
        [SerializeField] private SoldierClassData[] defaultClasses = new SoldierClassData[0];
        [SerializeField] private string[] defaultSoldierNames = { "Alpha", "Bravo", "Charlie", "Delta" };
        [SerializeField] private Color[] soldierColors = { Color.blue };
        [SerializeField] private Color enemyColor = new Color(0.80f, 0.12f, 0.10f);
        [SerializeField] private int soldierAim = 70;
        [Tooltip("Nombre de soldats hors campagne sur une carte générée.")]
        [SerializeField, Range(1, 9)] private int defaultSquadSize = 4;

        [Header("Scène")]
        [SerializeField] private GridManager gridManager;
        [SerializeField] private Transform cameraRig;
        [SerializeField] private Transform squadRoot;
        [SerializeField] private Transform enemiesRoot;
        [SerializeField] private DeploymentController deployment;
        [SerializeField] private TurnManager turnManager;
        [SerializeField] private CampaignMissionBridge campaign;

        [Header("Conditions de la mission (étape 40c)")]
        [Tooltip("Éclairage de la carte : soleil ou lune, lumière ambiante, brume, ciel.")]
        [SerializeField] private MapLightingController lighting;
        [Tooltip("Vue de l'escouade (réduite la nuit).")]
        [SerializeField] private SquadVision squadVision;
        [Tooltip("Repérage des gardes (réduit la nuit).")]
        [SerializeField] private EnemyAwareness enemyAwareness;
        [Tooltip("Calque de l'eau et de la lave (le calque « Water » de Unity) : lu par la grille, ignoré par la vue.")]
        [SerializeField] private int liquidLayer = 4;

        /// <summary>Moment de la journée hors campagne (réglage de l'Inspector).</summary>
        public enum OffCampaignTime
        {
            [InspectorName("Au hasard")] Random = 0,
            [InspectorName("Jour")] Day = 1,
            [InspectorName("Aube")] Dawn = 2,
            [InspectorName("Crépuscule")] Dusk = 3,
            [InspectorName("Nuit")] Night = 4
        }

        /// <summary>Tests en mode Play : carte imposée hors campagne (null : réglages de l'Inspector).</summary>
        internal static MissionPlan PlanOverrideForTests;

        /// <summary>Tests en mode Play : sorte de site imposée sur la carte générée (null : celle que tire la graine).</summary>
        internal static SiteKind? SiteOverrideForTests;

        /// <summary>Plan de la carte construite.</summary>
        public MapLayout Layout { get; private set; }
        /// <summary>Graine de la carte générée (0 pour la carte de test).</summary>
        public int Seed { get; private set; }
        public bool UsesTestMap { get; private set; }
        public MapEnvironmentData Environment { get; private set; }
        /// <summary>Plan de la mission construite (étape 40c : environnement, particularités, moment de la journée).</summary>
        public MissionPlan Plan { get; private set; }
        public TimeOfDay TimeOfDay => Plan != null ? Plan.timeOfDay : TimeOfDay.Day;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique de la scène).</summary>
        public void Configure(MapEnvironmentData[] mapEnvironments, TextAsset handMadeMap, GameObject stargate, GameObject dialDevice, int ground,
            GameObject soldier, GameObject enemy, EnemyTypeEntry[] types, SoldierClassData[] classes, string[] soldierNames, Color[] colors,
            Color enemiesColor, int aim, int squadSize)
        {
            environments = mapEnvironments ?? new MapEnvironmentData[0];
            testMap = handMadeMap;
            stargatePrefab = stargate;
            dialDevicePrefab = dialDevice;
            groundLayer = ground;
            soldierPrefab = soldier;
            defaultEnemyPrefab = enemy;
            enemyTypes = types ?? new EnemyTypeEntry[0];
            defaultClasses = classes ?? new SoldierClassData[0];
            defaultSoldierNames = soldierNames ?? new string[0];
            soldierColors = colors != null && colors.Length > 0 ? colors : new[] { Color.blue };
            enemyColor = enemiesColor;
            soldierAim = aim;
            defaultSquadSize = Mathf.Clamp(squadSize, 1, 9);
        }

        /// <summary>Kit des bâtiments et calque des obstacles (outils d'éditeur).</summary>
        public void ConfigureStructures(StructureKitData kit, int obstacle)
        {
            structureKit = kit;
            obstacleLayer = obstacle;
        }

        /// <summary>Objets de la scène réglés au lancement (outils d'éditeur).</summary>
        public void ConfigureScene(GridManager grid, Transform rig, Transform squad, Transform enemies, DeploymentController deploymentController,
            TurnManager turns, CampaignMissionBridge bridge)
        {
            gridManager = grid;
            cameraRig = rig;
            squadRoot = squad;
            enemiesRoot = enemies;
            deployment = deploymentController;
            turnManager = turns;
            campaign = bridge;
        }

        /// <summary>Éclairage, vue de l'escouade, repérage des gardes et calque de l'eau et de la lave (outils d'éditeur, étape 40c).</summary>
        public void ConfigureConditions(MapLightingController lightingController, SquadVision vision, EnemyAwareness awareness, int liquids)
        {
            lighting = lightingController;
            squadVision = vision;
            enemyAwareness = awareness;
            liquidLayer = liquids;
        }

        private void Awake()
        {
            bool campaignMission = CampaignSession.IsMissionInProgress;
            int squadSize = campaignMission ? CampaignSession.PendingSquad.Count : defaultSquadSize;
            Layout = ChooseLayout(campaignMission ? CampaignSession.PendingMissionPlan : PlanOverrideForTests, squadSize);
            if (Layout == null)
            {
                Debug.LogError(LogPrefix + "Aucune carte : ni carte générée ni carte de test.", this);
                return;
            }

            Terrain terrain = MapWorldBuilder.BuildTerrain(Layout, Environment, groundLayer);
            MapWorldBuilder.PaintPaths(terrain, Layout, Environment, structureKit);
            MapWorldBuilder.BuildRelief(Layout, Environment, groundLayer, structureKit);
            MapWorldBuilder.BuildLiquids(Layout, Environment, liquidLayer > 0 ? liquidLayer : Mathf.Max(0, LayerMask.NameToLayer("Water")));
            MapWorldBuilder.PlaceObstacles(Layout, Environment, Seed);
            BuildStructures();
            MapWorldBuilder.PlaceGate(Layout, stargatePrefab, dialDevicePrefab);
            ConfigureSceneForMap();
            ApplyConditions();

            var staging = new GameObject("Staging");
            staging.SetActive(false); // les personnages créés ici ne démarrent pas avant d'être réglés
            List<GameObject> soldiers = CreateSoldiers(staging.transform, campaignMission ? squadSize : Layout.SoldierStarts.Count);
            if (campaign != null)
            {
                campaign.PrepareSquad(); // soldats de la campagne : nom, classe, équipement, compétences, grade
            }
            foreach (GameObject soldier in soldiers)
            {
                if (campaign == null || !campaign.IsExcluded(soldier.GetComponent<Unit>()))
                {
                    soldier.SetActive(true);
                }
            }
            foreach (GameObject enemy in CreateEnemies(staging.transform))
            {
                enemy.SetActive(true);
            }
            Destroy(staging);

            Debug.Log(LogPrefix + (UsesTestMap ? $"Carte de test « {(testMap != null ? testMap.name : "?")} »"
                : $"Carte générée (graine {Seed}, {DescribeEnvironment()}, site : {SiteKindNames.Get(Layout.Site)})")
                + $" : {Layout.Width} × {Layout.Depth} cases, {soldiers.Count} soldats, {Layout.EnemyStarts.Count} ennemis.", this);
        }

        /// <summary>« Désert (canyon), crépuscule » : environnement, particularités et moment de la journée, pour la Console.</summary>
        private string DescribeEnvironment()
        {
            string name = Environment != null ? Environment.DisplayName : "?";
            string variant = Plan != null ? EnvironmentResolver.DescribeVariant(Plan.terrain, Plan.liquid, Plan.misty) : string.Empty;
            return (variant.Length > 0 ? $"{name} ({variant})" : name) + ", " + TimeOfDayRules.DisplayName(TimeOfDay);
        }

        /// <summary>
        /// Étape 40c : éclairage de l'environnement au moment de la journée de la mission (brume plus épaisse sur une carte brumeuse),
        /// et vue réduite la nuit, pour l'escouade comme pour les gardes.
        /// </summary>
        private void ApplyConditions()
        {
            MapLightingController lightingController = lighting != null ? lighting : FindAnyObjectByType<MapLightingController>();
            if (lightingController != null && Environment != null)
            {
                lightingController.Apply(Environment.GetLighting(TimeOfDay), TimeOfDay, Plan != null && Plan.misty);
            }

            float visionFactor = TimeOfDayRules.VisionFactor(TimeOfDay);
            SquadVision vision = squadVision != null ? squadVision : FindAnyObjectByType<SquadVision>();
            if (vision != null)
            {
                vision.SetVisionFactor(visionFactor);
            }
            EnemyAwareness awareness = enemyAwareness != null ? enemyAwareness : FindAnyObjectByType<EnemyAwareness>();
            if (awareness != null)
            {
                awareness.SetVisionFactor(visionFactor);
            }
        }

        /// <summary>
        /// Bâtiments, murets et objets de décor du plan (étape 40b) ; s'il y a des toits, le contrôleur qui les efface
        /// (soldat à l'intérieur, souris au-dessus).
        /// </summary>
        private void BuildStructures()
        {
            int obstacle = obstacleLayer != 0 ? obstacleLayer : Mathf.Max(0, LayerMask.NameToLayer("Obstacle"));
            StructureBuilder.Build(Layout, structureKit, groundLayer, obstacle, Seed, Environment);

            bool hasRoof = false;
            foreach (MapStructure structure in Layout.Structures)
            {
                hasRoof |= structure.Roof != RoofKind.None;
            }
            if (!hasRoof || structureKit == null)
            {
                return;
            }
            Camera pointerCamera = cameraRig != null ? cameraRig.GetComponentInChildren<Camera>() : null;
            UnitSelectionController squad = squadRoot != null ? squadRoot.GetComponent<UnitSelectionController>() : null;
            gameObject.AddComponent<RoofVisibilityController>().Configure(pointerCamera, (1 << groundLayer) | (1 << obstacle), squad);
        }

        /// <summary>Plan de la mission : généré d'après la graine, ou carte de test (mission de test, ancienne sauvegarde, échec).</summary>
        private MapLayout ChooseLayout(MissionPlan plan, int squadSize)
        {
            Plan = plan != null ? plan.Clone() : CreateOffCampaignPlan();
            bool useTestMap = !Plan.IsSet || Plan.testMap;
            if (useTestMap)
            {
                // Carte de test et missions commencées avant l'étape 40 : en forêt, de jour.
                Plan.environmentId = MissionPlanner.DefaultEnvironment;
                Plan.terrain = TerrainVariant.Standard;
                Plan.liquid = LiquidKind.None;
                Plan.misty = false;
                Plan.timeOfDay = TimeOfDay.Day;
            }
            int seed = Plan.seed;

            Environment = FindEnvironment(Plan.environmentId);
            if (!useTestMap)
            {
                if (Environment == null)
                {
                    Debug.LogError(LogPrefix + $"Environnement « {Plan.environmentId} » introuvable : carte de test à la place.", this);
                }
                else
                {
                    try
                    {
                        MapGenerationSettings settings = MissionMapRules.CreateSettings(Environment.CreateGenerationSettings(), Plan.type, seed,
                            Mathf.Max(1, squadSize));
                        MissionMapRules.ApplyVariant(settings, Plan.terrain, Plan.liquid);
                        if (SiteOverrideForTests.HasValue)
                        {
                            settings.Site = SiteOverrideForTests.Value;
                        }
                        MapLayout generated = MapGenerator.Generate(settings, seed);
                        Seed = seed;
                        UsesTestMap = false;
                        return generated;
                    }
                    catch (Exception exception)
                    {
                        Debug.LogError(LogPrefix + $"Échec de la génération (graine {seed}) : carte de test à la place.\n{exception}", this);
                    }
                }
            }

            if (testMap == null)
            {
                return null;
            }
            Seed = 0;
            UsesTestMap = true;
            Plan.testMap = true;
            Plan.timeOfDay = TimeOfDay.Day;
            Plan.misty = false;
            Environment = FindEnvironment(MissionPlanner.DefaultEnvironment);
            return MapLayout.Parse(testMap.text, testMap.name);
        }

        /// <summary>
        /// Mission hors campagne (scène lancée directement) : réglages « Hors campagne » de l'Inspector. Sans description, un des
        /// environnements de la découverte des adresses est tiré d'après la graine (la même graine redonne la même carte).
        /// </summary>
        private MissionPlan CreateOffCampaignPlan()
        {
            int seed = offCampaignSeed != 0 ? offCampaignSeed : MissionPlanner.NewSeed(new System.Random());
            string description = offCampaignDescription;
            if (string.IsNullOrWhiteSpace(description))
            {
                string[] known = DiscoveryRules.DefaultEnvironments;
                description = known[new MapRandom(unchecked(seed * 13 + 5)).Next(0, known.Length)];
            }
            MissionPlan offCampaignPlan = MissionPlanner.CreatePlanFromDescription(description, offCampaignUseTestMap, seed);
            if (!offCampaignUseTestMap && offCampaignTime != OffCampaignTime.Random)
            {
                offCampaignPlan.timeOfDay = (TimeOfDay)((int)offCampaignTime - 1);
            }
            return offCampaignPlan;
        }

        /// <summary>Environnement de cet identifiant ; à défaut (scène construite avant l'étape 40c, par exemple) le premier de la liste.</summary>
        private MapEnvironmentData FindEnvironment(string id)
        {
            MapEnvironmentData first = null;
            foreach (MapEnvironmentData environment in environments)
            {
                if (environment == null)
                {
                    continue;
                }
                first ??= environment;
                if (environment.Id == id)
                {
                    return environment;
                }
            }
            if (first != null && !string.IsNullOrEmpty(id) && first.Id != id)
            {
                Debug.LogWarning(LogPrefix + $"Environnement « {id} » absent de la scène : « {first.DisplayName} » à la place "
                    + "(reconstruire la scène CombatTest).", this);
            }
            return first;
        }

        /// <summary>Taille de la grille, caméra au-dessus de la zone d'arrivée (tournée vers la carte), zone de déploiement.</summary>
        private void ConfigureSceneForMap()
        {
            if (gridManager != null)
            {
                gridManager.SetSize(Layout.Width, Layout.Depth);
            }
            if (deployment != null)
            {
                deployment.SetZone(Layout.DeploymentCells);
            }
            if (turnManager != null)
            {
                turnManager.SetStartsWithDeployment(Layout.DeploymentCells.Count > 0);
            }
            if (cameraRig == null)
            {
                return;
            }
            if (Layout.HasGate && Layout.DeploymentCells.Count > 0)
            {
                Vector3 center = Vector3.zero;
                foreach (Vector2Int cell in Layout.DeploymentCells)
                {
                    center += new Vector3(cell.x + 0.5f, 0f, cell.y + 0.5f);
                }
                cameraRig.SetPositionAndRotation(center / Layout.DeploymentCells.Count,
                    Quaternion.Euler(0f, MapWorldBuilder.FacingYaw(Layout.GateFacing), 0f));
            }
            else
            {
                cameraRig.SetPositionAndRotation(new Vector3(Layout.Width / 2f, 0f, Layout.Depth / 2f), Quaternion.identity);
            }
        }

        /// <summary>Soldats aux positions de départ, dans l'ordre des numéros (ordre de la touche Tab), désactivés.</summary>
        private List<GameObject> CreateSoldiers(Transform staging, int count)
        {
            var soldiers = new List<GameObject>();
            if (soldierPrefab == null || squadRoot == null)
            {
                Debug.LogError(LogPrefix + "Prefab des soldats ou objet « Squad » manquant.", this);
                return soldiers;
            }
            count = Mathf.Min(count, Layout.SoldierStarts.Count);
            for (int i = 0; i < count; i++)
            {
                SoldierStart start = Layout.SoldierStarts[i];
                GameObject soldier = Spawn(soldierPrefab, staging, squadRoot, "Soldier_" + start.Number, start.X, start.Z);
                string soldierName = i < defaultSoldierNames.Length ? defaultSoldierNames[i] : "Soldat " + start.Number;
                soldier.GetComponent<Unit>().Configure(soldierName, soldierColors[i % soldierColors.Length], gridManager);
                if (defaultClasses.Length > 0 && defaultClasses[i % defaultClasses.Length] is SoldierClassData soldierClass)
                {
                    // Classes dans l'ordre validé : Soldat, Scientifique, Jaffa, Archéologue (la campagne remplace par les siennes).
                    soldier.GetComponent<UnitClass>().Configure(soldierClass);
                    soldier.GetComponent<Combatant>().Configure(soldierClass.Weapon, soldierAim);
                }
                soldiers.Add(soldier);
            }
            return soldiers;
        }

        /// <summary>Ennemis du plan : type (caractéristiques et modèle), nom (« Officier jaffa A »), groupe d'alerte ; désactivés.</summary>
        private List<GameObject> CreateEnemies(Transform staging)
        {
            var enemies = new List<GameObject>();
            if (enemiesRoot == null)
            {
                Debug.LogError(LogPrefix + "Objet « Enemies » manquant.", this);
                return enemies;
            }
            foreach (EnemyStart start in Layout.EnemyStarts)
            {
                string key = Layout.GetEnemyTypeKey(start.Letter);
                EnemyTypeEntry entry = FindEnemyType(key);
                if (entry == null)
                {
                    Debug.LogError(LogPrefix + $"Type d'ennemi « {key} » inconnu pour '{start.Letter}' : ennemi ignoré.", this);
                    continue;
                }
                GameObject prefab = entry.prefab != null ? entry.prefab : defaultEnemyPrefab;
                if (prefab == null)
                {
                    continue;
                }
                string letter = char.ToUpperInvariant(start.Letter).ToString();
                GameObject enemy = Spawn(prefab, staging, enemiesRoot, "Enemy_" + letter, start.X, start.Z);
                enemy.GetComponent<Unit>().Configure(entry.type.DisplayName + " " + letter, enemyColor, gridManager, UnitTeam.Enemy);
                enemy.GetComponent<UnitEnemyType>().Configure(entry.type);
                // Groupe du plan : les membres passent en alerte ensemble.
                EnemyGroupMember member = enemy.TryGetComponent(out EnemyGroupMember existing) ? existing : enemy.AddComponent<EnemyGroupMember>();
                member.Configure(Layout.GetEnemyGroup(start.Letter));
                enemies.Add(enemy);
            }
            return enemies;
        }

        private EnemyTypeEntry FindEnemyType(string key)
        {
            foreach (EnemyTypeEntry entry in enemyTypes)
            {
                if (entry != null && entry.type != null && entry.type.Key == key)
                {
                    return entry;
                }
            }
            return null;
        }

        /// <summary>Crée un personnage désactivé (pas encore démarré) à sa position de départ, sous son objet parent.</summary>
        private GameObject Spawn(GameObject prefab, Transform staging, Transform parent, string objectName, int x, int z)
        {
            GameObject instance = Instantiate(prefab, staging);
            instance.SetActive(false);
            instance.name = objectName;
            instance.transform.SetParent(parent, false);
            instance.transform.position = MapWorldBuilder.CellCenter(Layout, x, z);
            return instance;
        }
    }
}
