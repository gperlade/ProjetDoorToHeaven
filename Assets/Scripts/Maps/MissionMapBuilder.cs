using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Deployment;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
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
            MapWorldBuilder.PlaceObstacles(Layout, Environment, Seed);
            BuildStructures();
            MapWorldBuilder.PlaceGate(Layout, stargatePrefab, dialDevicePrefab);
            ConfigureSceneForMap();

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
                : $"Carte générée (graine {Seed}, {(Environment != null ? Environment.DisplayName : "?")}, site : {SiteKindNames.Get(Layout.Site)})")
                + $" : {Layout.Width} × {Layout.Depth} cases, {soldiers.Count} soldats, {Layout.EnemyStarts.Count} ennemis.", this);
        }

        /// <summary>
        /// Bâtiments, murets et objets de décor du plan (étape 40b) ; s'il y a des toits, le contrôleur qui les efface
        /// (soldat à l'intérieur, souris au-dessus).
        /// </summary>
        private void BuildStructures()
        {
            int obstacle = obstacleLayer != 0 ? obstacleLayer : Mathf.Max(0, LayerMask.NameToLayer("Obstacle"));
            StructureBuilder.Build(Layout, structureKit, groundLayer, obstacle, Seed);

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
            bool useTestMap;
            int seed;
            MissionType type = MissionType.Elimination;
            string environmentId = MissionPlanner.DefaultEnvironment;
            if (plan != null)
            {
                useTestMap = !plan.IsSet || plan.testMap;
                seed = plan.seed;
                type = plan.type;
                environmentId = plan.environmentId;
            }
            else
            {
                useTestMap = offCampaignUseTestMap;
                seed = offCampaignSeed != 0 ? offCampaignSeed : MissionPlanner.NewSeed(new System.Random());
            }

            Environment = FindEnvironment(environmentId);
            if (!useTestMap)
            {
                if (Environment == null)
                {
                    Debug.LogError(LogPrefix + $"Environnement « {environmentId} » introuvable : carte de test à la place.", this);
                }
                else
                {
                    try
                    {
                        MapGenerationSettings settings = MissionMapRules.CreateSettings(Environment.CreateGenerationSettings(), type, seed,
                            Mathf.Max(1, squadSize));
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
            return MapLayout.Parse(testMap.text, testMap.name);
        }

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
