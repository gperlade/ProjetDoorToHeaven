using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Deployment;
using DoorToHeaven.Grid;
using DoorToHeaven.Objectives;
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
    /// 4. pose l'objectif (étape 40d : artefact, prisonnier ou générateur), avec sa limite de tours, et prépare le retour par la porte.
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
        [Tooltip("Type de mission (Au hasard : un des quatre, tiré d'après la graine).")]
        [SerializeField] private OffCampaignMission offCampaignMission = OffCampaignMission.Random;
        [Tooltip("Niveau de menace (1 : début de campagne, 8 : fin) : il choisit les ennemis. 0 : au hasard.")]
        [SerializeField, Range(0, EnemyForceRules.MaxLevel)] private int offCampaignThreat = EnemyForceRules.MinLevel;
        [Tooltip("Un Ashrak suit l'équipe (étape 89) ; jamais en défense, à bord d'un vaisseau ou chez les Réplicateurs.")]
        [SerializeField] private bool offCampaignAshrak;
        [Tooltip("Les trois premiers soldats ont chacun un pouvoir des Anciens (étape 91), touche F.")]
        [SerializeField] private bool offCampaignAncients;
        [Tooltip("Condition de la mission (étape 93). Une condition impossible sur cette carte (tempête de sable en forêt, par exemple) est ignorée.")]
        [SerializeField] private MissionCondition offCampaignCondition = MissionCondition.None;
        [Tooltip("Canons de défense goa'uld (étape 94) ; jamais en défense, à bord d'un vaisseau ou chez les Réplicateurs.")]
        [SerializeField, Range(0, 2)] private int offCampaignCannons;
        [Tooltip("Deux plateformes d'anneaux de transport (étape 97) ; jamais en défense ni chez les Réplicateurs.")]
        [SerializeField] private bool offCampaignRings;
        [Tooltip("Hors campagne : un garde posté sur un toit (étape 103), si le site a un toit plat avec une échelle.")]
        [SerializeField] private bool offCampaignLookout;
        [Tooltip("Hors campagne : part des maisons possibles qui ont un étage, en % (étape 146).")]
        [SerializeField, Range(0, 100)] private int offCampaignUpperFloors = UpperFloorRules.DefaultShare;
        [Tooltip("Hors campagne : Goa'uld cachés parmi les villageois d'une évacuation (étape 112).")]
        [SerializeField, Range(0, 2)] private int offCampaignInfiltrators = 1;
        [Tooltip("Hors campagne : un prêtre goa'uld et son Nish'ta remplacent un garde (étape 119).")]
        [SerializeField] private bool offCampaignPriest;
        [Tooltip("Hors campagne : un tireur d'élite remplace un garde du site (étape 137).")]
        [SerializeField] private bool offCampaignSniper;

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
        [Tooltip("Groupes d'ennemis possibles selon le niveau de menace (vide : valeurs de départ).")]
        [SerializeField] private EnemyForceData enemyForces;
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

        [Header("Objectif et retour (étape 40d)")]
        [SerializeField] private MissionController mission;
        [SerializeField] private ExtractionController extraction;
        [SerializeField] private InteractController interactions;
        [Tooltip("Système d'explosion (celui des grenades), pour la charge de sabotage.")]
        [SerializeField] private GrenadeThrower explosives;
        [SerializeField] private GameObject artifactPrefab;
        [SerializeField] private GameObject devicePrefab;
        [Tooltip("Cage autour du prisonnier (décor sans collider).")]
        [SerializeField] private GameObject cagePrefab;
        [Tooltip("Arme donnée au prisonnier libéré.")]
        [SerializeField] private WeaponData captiveWeapon;
        [SerializeField] private Color captiveColor = new Color(0.95f, 0.75f, 0.25f);

        /// <summary>Couleur du M.A.L.P. armé dans la liste de l'équipe (étape 106).</summary>
        private static readonly Color vehicleColor = new Color(0.62f, 0.66f, 0.60f);

        /// <summary>Type de mission hors campagne (réglage de l'Inspector).</summary>
        public enum OffCampaignMission
        {
            [InspectorName("Au hasard")] Random = 0,
            [InspectorName("Élimination")] Elimination = 1,
            [InspectorName("Récupération")] Recovery = 2,
            [InspectorName("Sauvetage")] Rescue = 3,
            [InspectorName("Sabotage")] Sabotage = 4,
            [InspectorName("Défense")] Defense = 5,
            [InspectorName("Défense de la base")] BaseDefense = 6,
            [InspectorName("Capture")] Capture = 7,
            [InspectorName("Évacuation")] Evacuation = 8,
            [InspectorName("Embuscade")] Ambush = 9,
            [InspectorName("Reconquête de la base")] Recapture = 10,
            [InspectorName("Exploration")] Study = 11,
            [InspectorName("Escorte")] Escort = 12
        }

        /// <summary>Moment de la journée hors campagne (réglage de l'Inspector).</summary>
        public enum OffCampaignTime
        {
            [InspectorName("Au hasard")] Random = 0,
            [InspectorName("Jour")] Day = 1,
            [InspectorName("Aube")] Dawn = 2,
            [InspectorName("Crépuscule")] Dusk = 3,
            [InspectorName("Nuit")] Night = 4
        }

        /// <summary>Numéro du groupe de la première vague de renforts (étape 43) ; les groupes de la carte vont de 1 à 9.</summary>
        public const int ReserveGroupBase = 100;
        /// <summary>Hauteur des ennemis en réserve : sous la carte, hors de vue.</summary>
        private const float ReserveHeight = -40f;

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
        /// <summary>Gardes de la base qui se battent avec l'équipe (étape 56 ; vide pour les autres missions).</summary>
        public IReadOnlyList<Unit> Guards => guards;
        private readonly List<Unit> guards = new List<Unit>();
        [Tooltip("Vortex instable à l'ouverture de la porte (étape 142) : il emporte tout ce qui se tient sur les 3 × 3 cases devant l'anneau.")]
        [SerializeField] private bool gateVortex = true;

        private StargateView stargate;

        /// <summary>Vortex de la porte (null : pas de porte, ou règle désactivée).</summary>
        public GateVortex Vortex { get; private set; }

        /// <summary>Objectif posé sur la carte (null pour une élimination, étape 40d).</summary>
        public MissionObjective Objective { get; private set; }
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

        /// <summary>Groupes d'ennemis possibles (outils d'éditeur, étape 40e).</summary>
        public void ConfigureForces(EnemyForceData forces)
        {
            enemyForces = forces;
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

        /// <summary>Objectif de la mission et retour par la porte (outils d'éditeur, étape 40d).</summary>
        public void ConfigureObjectives(MissionController missionController, ExtractionController extractionController, InteractController interactController,
            GrenadeThrower explosionSystem, GameObject artifact, GameObject device, GameObject cage, WeaponData prisonerWeapon)
        {
            mission = missionController;
            extraction = extractionController;
            interactions = interactController;
            explosives = explosionSystem;
            artifactPrefab = artifact;
            devicePrefab = device;
            cagePrefab = cage;
            captiveWeapon = prisonerWeapon;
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

            UpperFloorCount = UsesTestMap ? 0 : UpperFloorRules.Apply(Layout, Seed, Plan.upperFloors); // étape 146, avant le guetteur
            HasLookout = (Plan.lookout || Plan.sniper) && !UsesTestMap && LookoutRules.TryPlace(Layout, Seed); // étapes 103 et 137
            Terrain terrain = MapWorldBuilder.BuildTerrain(Layout, Environment, groundLayer);
            MapWorldBuilder.PaintPaths(terrain, Layout, Environment, structureKit);
            MapWorldBuilder.BuildRelief(Layout, Environment, groundLayer, structureKit);
            MapWorldBuilder.BuildLiquids(Layout, Environment, liquidLayer > 0 ? liquidLayer : Mathf.Max(0, LayerMask.NameToLayer("Water")));
            Transform vegetation = MapWorldBuilder.PlaceObstacles(Layout, Environment, Seed);
            BuildStructures();
            WatchCanopies(vegetation);
            GameObject gate = MapWorldBuilder.PlaceGate(Layout, stargatePrefab, dialDevicePrefab);
            ConfigureSceneForMap();
            ApplyConditions();

            var staging = new GameObject("Staging");
            staging.SetActive(false); // les personnages créés ici ne démarrent pas avant d'être réglés
            List<GameObject> soldiers = CreateSoldiers(staging.transform, campaignMission ? squadSize : Layout.SoldierStarts.Count);
            if (campaign != null)
            {
                campaign.PrepareSquad(); // soldats de la campagne : nom, classe, équipement, compétences, grade
                if (offCampaignAncients && !campaignMission)
                {
                    campaign.GiveAncientPowers();
                }
            }
            foreach (GameObject soldier in soldiers)
            {
                if (campaign == null || !campaign.IsExcluded(soldier.GetComponent<Unit>()))
                {
                    soldier.SetActive(true);
                }
            }
            CreateObjective(gate, staging.transform); // après PrepareSquad : le prisonnier n'est pas un soldat envoyé
            RegisterCannonActions();
            CreateRings();
            CreateCaches();
            CreateLoot();
            CreateGuards(staging.transform); // les gardes non plus
            CreateEnvoy(staging.transform, soldiers.Count);
            CreateAlly(staging.transform, soldiers.Count);
            CreateVehicle(staging.transform, soldiers.Count);
            PrepareEmergencyBeam();
            foreach (GameObject enemy in CreateEnemies(staging.transform))
            {
                enemy.SetActive(true);
            }
            PrepareAshrak();
            CreateLeaderObjective();
            CreateEvacuation();
            CreateInhabitants();
            CreateAmbush();
            CreateInfiltrators(staging.transform);
            CreateReserves(staging.transform, squadSize + (Vehicle != null ? 1 : 0));
            PrepareGlider();
            PrepareAirSupport();
            PrepareConcealment();
            PrepareSidearms();
            Destroy(staging);
            PreparePatrols();

            Debug.Log(LogPrefix + (UsesTestMap ? $"Carte de test « {(testMap != null ? testMap.name : "?")} »"
                : $"Carte générée (graine {Seed}, {MissionTypeRules.GetName(Plan.type)}, {DescribeEnvironment()}, site : {SiteKindNames.Get(Layout.Site)}, menace {EnemyForceRules.ClampLevel(Plan.threatLevel)}"
                    + (Plan.infested ? $", Réplicateurs, essaim {Plan.swarm}" : string.Empty) + (Plan.ashrak ? ", Ashrak" : string.Empty) + ")")
                + $" : {Layout.Width} × {Layout.Depth} cases, {soldiers.Count} soldats, {Layout.EnemyStarts.Count} ennemis.", this);
        }

        /// <summary>Maisons à étage de la carte (étape 146).</summary>
        public int UpperFloorCount { get; private set; }

        /// <summary>Vrai si un garde du site est posté sur un toit (étape 103).</summary>
        public bool HasLookout { get; private set; }

        /// <summary>Caches ennemies de la mission (étape 71) ; null s'il n'y en a pas.</summary>
        public CacheController Caches { get; private set; }

        /// <summary>Étape 71 : coffres de matériaux à prendre avant leur évacuation.</summary>
        private void CreateCaches()
        {
            CacheSettings settings = enemyForces != null ? enemyForces.Caches : new CacheSettings();
            GameObject chest = structureKit != null ? structureKit.CacheChest : null;
            if (UsesTestMap || Plan.infested || CampaignSession.IsSimulation || interactions == null || chest == null || Layout.CacheSpots.Count == 0 || !CacheRules.HasCaches(settings, Plan.type))
            {
                return;
            }
            Caches = new GameObject("Caches").AddComponent<CacheController>();
            Caches.Initialize(turnManager, gridManager);
            for (int i = 0; i < Layout.CacheSpots.Count; i++)
            {
                (Vector2Int cell, int distance) = Layout.CacheSpots[i];
                GameObject instance = Instantiate(chest, MapWorldBuilder.CellCenter(Layout, cell.x, cell.y), Quaternion.Euler(0f, 35f + 90f * i, 0f), Caches.transform);
                instance.name = "Cache_" + (i + 1);
                var cache = instance.GetComponent<MissionCache>();
                Caches.Add(cache, new GridPosition(cell.x, cell.y), CampaignOptionRules.ScaleTurns(Plan.options, CacheRules.GetTurnLimit(settings, distance)), GetCacheContent(settings, i));
                interactions.Register(cache);
            }
        }

        /// <summary>Contenu d'une cache, doublé par un convoi de ravitaillement (étape 93).</summary>
                /// <summary>Butin laissé par les ennemis éliminés (étape 167) ; null en simulation, où rien n'est rapporté.</summary>
        public LootController Loot { get; private set; }

        private void CreateLoot()
        {
            if (CampaignSession.IsSimulation)
            {
                return;
            }
            Loot = new GameObject("Loot").AddComponent<LootController>();
            Loot.Initialize(turnManager, gridManager, structureKit != null ? structureKit.CacheChest : null, Plan);
        }

private (int naquadah, int trinium) GetCacheContent(CacheSettings settings, int index)
        {
            (int naquadah, int trinium) = CacheRules.GetContent(settings, index, Plan.threatLevel);
            int factor = MissionConditionRules.GetCacheFactor(Plan.condition);
            return (naquadah * factor, trinium * factor);
        }

        /// <summary>Étape 79 : l'ennemi ne sait pas que l'escouade est là, sauf en défense, où c'est lui qui attaque.</summary>
        private void PrepareConcealment()
        {
            EnemyAwareness awareness = enemyAwareness != null ? enemyAwareness : FindAnyObjectByType<EnemyAwareness>();
            MissionType type = Plan != null ? Plan.type : MissionType.Elimination;
            if (awareness == null || !MissionTypeRules.StartsConcealed(type))
            {
                return;
            }
            awareness.SetConcealmentAllowed(true);
            awareness.gameObject.AddComponent<SquadConcealment>();
        }

        /// <summary>Étape 82 : la touche X, pour passer à l'arme de poing.</summary>
        private void PrepareSidearms()
        {
            if (squadRoot != null && squadRoot.GetComponent<UnitSelectionController>() != null)
            {
                GetOrAdd<SidearmController>(squadRoot.gameObject);
            }
        }

        /// <summary>Étape 89 : l'Ashrak connaît sa cible, un soldat de l'équipe (à défaut, il prendra le plus proche).</summary>
        private void PrepareAshrak()
        {
            UnitCloak ashrak = Plan.ashrak && enemiesRoot != null ? enemiesRoot.GetComponentInChildren<UnitCloak>(true) : null;
            if (ashrak != null && campaign != null)
            {
                ashrak.SetPrey(campaign.FindUnit(Plan.ashrakTargetId));
            }
        }

        /// <summary>Étape 68 : planeur de la mort, dans certaines missions selon la graine et le niveau de menace.</summary>
        private void PrepareGlider()
        {
            EnemyAwareness awareness = enemyAwareness != null ? enemyAwareness : FindAnyObjectByType<EnemyAwareness>();
            if (UsesTestMap || Plan.IsInsideShip || Plan.infested || Plan.trust || MissionConditionRules.CutsTransmissions(Plan.condition) || awareness == null
                || !awareness.TryGetComponent(out GliderController glider))
            {
                return;
            }
            GliderSettings settings = enemyForces != null ? enemyForces.Glider : new GliderSettings();
            glider.SetPasses(GliderRules.GetPassCount(settings, Plan.type, Plan.threatLevel, Seed), GliderRules.GetDamage(settings, Plan.threatLevel),
                settings.restTurns, unchecked(Seed * 71 + 307), explosives);
            glider.SetHull(GliderRules.GetHull(settings, Plan.threatLevel), settings.aimPenalty, settings.wreck); // étape 99
        }

        /// <summary>Étape 140 : un F-302 de la base peut mitrailler une bande de terrain, une fois, si le ciel le permet.</summary>
        private void PrepareAirSupport()
        {
            var turns = FindAnyObjectByType<TurnManager>();
            if (UsesTestMap || Plan.airSupport <= 0 || !AirSupportRules.CanFly(Plan) || squadRoot == null || turns == null || explosives == null
                || squadRoot.GetComponent<UnitSelectionController>() == null || squadRoot.GetComponent<TacticalModeState>() == null)
            {
                return;
            }
            AirSupport = AirSupportController.Create(squadRoot.gameObject, gridManager, turns, explosives,
                FindAnyObjectByType<GliderView>(FindObjectsInactive.Include), Plan.airSupport);
        }

        /// <summary>Appui aérien de la mission (étape 140) ; null sans F-302 prêt.</summary>
        public AirSupportController AirSupport { get; private set; }

        /// <summary>Étape 41 : trajets des patrouilles tirés d'après la graine, loin de la zone d'arrivée.</summary>
        private void PreparePatrols()
        {
            EnemyAwareness awareness = enemyAwareness != null ? enemyAwareness : FindAnyObjectByType<EnemyAwareness>();
            if (awareness == null || !awareness.TryGetComponent(out EnemyPatrolController patrols) || Layout.DeploymentCells.Count == 0)
            {
                return;
            }
            Vector2 center = Vector2.zero;
            foreach (Vector2Int cell in Layout.DeploymentCells)
            {
                center += cell;
            }
            center /= Layout.DeploymentCells.Count;
            patrols.SetMap(Plan != null ? Plan.seed : 1, new GridPosition(Mathf.RoundToInt(center.x), Mathf.RoundToInt(center.y)));
        }

        /// <summary>« Désert (canyon), crépuscule » : environnement, particularités et moment de la journée, pour la Console.</summary>
        private string DescribeEnvironment()
        {
            string name = Environment != null ? Environment.DisplayName : "?";
            string variant = Plan != null ? EnvironmentResolver.DescribeVariant(Plan.terrain, Plan.liquid, Plan.misty) : string.Empty;
            return (variant.Length > 0 ? $"{name} ({variant})" : name) + ", " + TimeOfDayRules.DisplayName(TimeOfDay)
                + (Plan != null && Plan.condition != MissionCondition.None ? ", " + MissionConditionRules.GetName(Plan.condition) : string.Empty);
        }

        /// <summary>
        /// Étape 40c : éclairage de l'environnement au moment de la journée de la mission (brume plus épaisse sur une carte brumeuse),
        /// et vue réduite la nuit, pour l'escouade comme pour les gardes.
        /// </summary>
        private void ApplyConditions()
        {
            MissionCondition condition = Plan != null ? Plan.condition : MissionCondition.None;
            MissionConditions.Set(gameObject, condition, Plan != null ? Plan.options : CampaignOption.None); // étape 93, avant la création des personnages
            GetOrAdd<TacticalFeats>(gameObject); // étape 114
            GetOrAdd<CombatStats>(gameObject); // étape 156
            MapLightingController lightingController = lighting != null ? lighting : FindAnyObjectByType<MapLightingController>();
            if (lightingController != null && Environment != null)
            {
                lightingController.Apply(Environment.GetLighting(TimeOfDay), TimeOfDay, Plan != null && Plan.misty);
                lightingController.ApplyWeather(condition);
            }
            WeatherView.Create(condition, cameraRig);

            float visionFactor = MissionConditionRules.GetVisionFactor(condition, TimeOfDay);
            SquadVision vision = squadVision != null ? squadVision : FindAnyObjectByType<SquadVision>();
            if (vision != null)
            {
                vision.SetVisionFactor(visionFactor);
            }
            EnemyAwareness awareness = enemyAwareness != null ? enemyAwareness : FindAnyObjectByType<EnemyAwareness>();
            if (awareness != null)
            {
                awareness.SetVisionFactor(visionFactor);
                awareness.SetNoticeFactor(MissionConditionRules.GetNoticeFactor(condition));
                awareness.IsRadioSilent = MissionConditionRules.CutsTransmissions(condition);
            }
        }

        /// <summary>Feuillages (étape 73) : le contrôleur qui efface ceux qui cachent un personnage ou la case sous la souris.</summary>
        private void WatchCanopies(Transform vegetation)
        {
            int obstacle = obstacleLayer != 0 ? obstacleLayer : Mathf.Max(0, LayerMask.NameToLayer("Obstacle"));
            Camera sceneCamera = cameraRig != null ? cameraRig.GetComponentInChildren<Camera>() : null;
            UnitSelectionController squad = squadRoot != null ? squadRoot.GetComponent<UnitSelectionController>() : null;
            gameObject.AddComponent<CanopyVisibilityController>()
                .Configure(sceneCamera, (1 << groundLayer) | (1 << obstacle), squad, enemiesRoot, vegetation);
        }

        /// <summary>
        /// Bâtiments, murets et objets de décor du plan (étape 40b) ; s'il y a des toits, le contrôleur qui les efface
        /// (soldat à l'intérieur, souris au-dessus).
        /// </summary>
        private void BuildStructures()
        {
            int obstacle = obstacleLayer != 0 ? obstacleLayer : Mathf.Max(0, LayerMask.NameToLayer("Obstacle"));
            StructureBuilder.Build(Layout, structureKit, groundLayer, obstacle, Seed, Environment, Plan.condition == MissionCondition.AmmoDepot);

            if (structureKit == null || Layout.Structures.Count == 0)
            {
                return;
            }
            bool hasRoof = false;
            foreach (MapStructure structure in Layout.Structures)
            {
                hasRoof |= structure.Roof != RoofKind.None;
            }
            Camera pointerCamera = cameraRig != null ? cameraRig.GetComponentInChildren<Camera>() : null;
            UnitSelectionController squad = squadRoot != null ? squadRoot.GetComponent<UnitSelectionController>() : null;
            if (hasRoof)
            {
                gameObject.AddComponent<RoofVisibilityController>()
                    .Configure(pointerCamera, (1 << groundLayer) | (1 << obstacle), squad, enemiesRoot);
            }
            // Étape 78 : les murs entre la caméra et ce que le joueur regarde s'abaissent.
            gameObject.AddComponent<WallVisibilityController>().Configure(pointerCamera, 1 << groundLayer, squad, enemiesRoot, Layout);
        }

        /// <summary>Plan de la mission : généré d'après la graine, ou carte de test (mission de test, ancienne sauvegarde, échec).</summary>
        private MapLayout ChooseLayout(MissionPlan plan, int squadSize)
        {
            Plan = plan != null ? plan.Clone() : CreateOffCampaignPlan();
            bool useTestMap = !Plan.IsSet || Plan.testMap;
            if (useTestMap)
            {
                // Carte de test et missions commencées avant l'étape 40 : en forêt, de jour.
                Plan.type = MissionType.Elimination;
                Plan.environmentId = MissionPlanner.DefaultEnvironment;
                Plan.terrain = TerrainVariant.Standard;
                Plan.liquid = LiquidKind.None;
                Plan.misty = false;
                Plan.timeOfDay = TimeOfDay.Day;
                Plan.condition = MissionCondition.None;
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
                        if (Plan.type == MissionType.BaseDefense)
                        {
                            Seed = seed;
                            UsesTestMap = false;
                            return BaseMapPlanner.Generate(seed, Mathf.Max(1, squadSize)); // étape 56 : le plan de notre base
                        }
                        MapGenerationSettings settings = MissionMapRules.CreateSettings(Environment.CreateGenerationSettings(), Plan.type, seed,
                            Mathf.Max(1, squadSize), Plan.threatLevel, CreateForceTable());
                        if (Plan.type == MissionType.Recapture)
                        {
                            Seed = seed;
                            UsesTestMap = false;
                            if (Plan.infested)
                            {
                                InfestationRules.Apply(settings, seed, Plan.threatLevel, Plan.swarm); // étape 129
                            }
                            return BaseMapPlanner.GenerateOccupied(seed, Mathf.Max(1, squadSize), settings.EnemyGroups, settings.GroupBehaviors); // étape 123
                        }
                        MissionMapRules.ApplyVariant(settings, Plan.terrain, Plan.liquid);
                        MissionMapRules.ApplyStory(settings, Plan.ImposedSite, Plan.siteGuards);
                        CampaignFinale.Apply(settings, Plan); // étape 165
                        MissionConditionRules.Apply(settings, Plan, CreateForceTable()); // étape 93
                        CannonRules.Apply(settings, Plan); // étape 94
                        PriestRules.Apply(settings, Plan); // étape 119
                        SniperRules.Apply(settings, Plan); // étape 137
                        if (Plan.infested)
                        {
                            InfestationRules.Apply(settings, seed, Plan.threatLevel, Plan.swarm); // étape 85
                        }
                        else if (Plan.ashrak)
                        {
                            AshrakSpawn.Apply(settings); // étape 89
                        }
                        settings.Inhabitants = Plan.inhabitants; // étape 149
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
            Plan.type = MissionType.Elimination;
            Plan.timeOfDay = TimeOfDay.Day;
            Plan.misty = false;
            Plan.condition = MissionCondition.None;
            Plan.rings = false;
            Plan.inhabitants = 0;
            Plan.lookout = false;
            Plan.priest = false;
            Plan.sniper = false;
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
            MissionType type = offCampaignMission != OffCampaignMission.Random
                ? (MissionType)((int)offCampaignMission - 1)
                : MissionTypeRules.All[new MapRandom(unchecked(seed * 19 + 3)).Next(0, MissionTypeRules.All.Length)];
            MissionPlan offCampaignPlan = MissionPlanner.CreatePlanFromDescription(description, offCampaignUseTestMap, seed, type);
            if (!offCampaignUseTestMap && offCampaignTime != OffCampaignTime.Random)
            {
                offCampaignPlan.timeOfDay = (TimeOfDay)((int)offCampaignTime - 1);
            }
            offCampaignPlan.threatLevel = offCampaignThreat > 0
                ? offCampaignThreat
                : new MapRandom(unchecked(seed * 23 + 11)).Next(EnemyForceRules.MinLevel, EnemyForceRules.MaxLevel + 1);
            offCampaignPlan.ashrak = offCampaignAshrak && CampaignAshrak.CanCome(offCampaignPlan);
            offCampaignPlan.condition = MissionConditionRules.IsPossible(offCampaignPlan, offCampaignCondition) ? offCampaignCondition : MissionCondition.None;
            offCampaignPlan.cannons = CannonRules.IsPossible(offCampaignPlan) ? offCampaignCannons : 0;
            offCampaignPlan.rings = offCampaignRings && RingPadRules.IsPossible(offCampaignPlan);
            offCampaignPlan.upperFloors = offCampaignUpperFloors;
            offCampaignPlan.inhabitants = InhabitantRules.IsPossible(offCampaignPlan) ? InhabitantRules.DefaultCount : 0;
            offCampaignPlan.lookout = offCampaignLookout && CannonRules.IsPossible(offCampaignPlan);
            offCampaignPlan.infiltrators = InfiltrationRules.IsPossible(offCampaignPlan) ? offCampaignInfiltrators : 0;
            offCampaignPlan.priest = offCampaignPriest && PriestRules.IsPossible(offCampaignPlan);
            offCampaignPlan.sniper = offCampaignSniper && CannonRules.IsPossible(offCampaignPlan);
            offCampaignPlan.securityPost = type == MissionType.BaseDefense; // étape 72 : l'iris peut être essayé sans campagne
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
                // Étape 84 : un environnement ajouté depuis (le vaisseau) est trouvé par un autre, sans reconstruire la scène.
                foreach (MapEnvironmentData linked in environment.LinkedEnvironments)
                {
                    if (linked != null && linked.Id == id)
                    {
                        return linked;
                    }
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
                // Défense (étape 49) : l'escouade est déjà autour de l'objectif ; elle rentre toujours par la zone devant la porte.
                deployment.SetZone(Layout.StartCells, Layout.DeploymentCells);
            }
            if (turnManager != null)
            {
                turnManager.SetStartsWithDeployment(Layout.StartCells.Count > 0);
            }
            if (cameraRig == null)
            {
                return;
            }
            if (Layout.HasGate && Layout.StartCells.Count > 0)
            {
                Vector3 center = Vector3.zero;
                foreach (Vector2Int cell in Layout.StartCells)
                {
                    center += new Vector3(cell.x + 0.5f, 0f, cell.y + 0.5f);
                }
                float yaw = MapWorldBuilder.FacingYaw(Layout.GateFacing);
                if (Plan.type == MissionType.BaseDefense || Plan.type == MissionType.Ambush)
                {
                    yaw += 180f; // la porte est devant : l'ennemi en vient, ou il faut l'atteindre
                }
                cameraRig.SetPositionAndRotation(center / Layout.StartCells.Count, Quaternion.Euler(0f, yaw, 0f));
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

        /// <summary>
        /// Étape 40d : type de la mission, retour par la porte, et l'objectif posé dans le site avec sa limite de tours.
        /// </summary>
        private void CreateObjective(GameObject gate, Transform staging)
        {
            if (mission == null || extraction == null || interactions == null)
            {
                if (Plan.type != MissionType.Elimination)
                {
                    Debug.LogError(LogPrefix + "Objectif impossible : MissionController, ExtractionController ou InteractController manquant "
                        + "(reconstruire la scène CombatTest).", this);
                }
                return;
            }
            mission.SetMission(Plan.type, unit => extraction.IsInArrivalZone(unit) || (Objective is EscortObjective escort && escort.IsSafe && escort.IsOnPad(unit)));
            stargate = gate != null ? gate.GetComponent<StargateView>() : null;
            if (Plan.type == MissionType.BaseDefense)
            {
                if (stargate != null)
                {
                    stargate.KeepClosedAtStart(); // étape 56 : l'équipe est chez elle, il n'y a pas de retour par la porte
                }
            }
            else if (stargate != null)
            {
                if (Plan.type == MissionType.Ambush)
                {
                    stargate.KeepClosedAtStart(); // étape 122 : l'équipe est loin d'elle depuis plusieurs jours
                }
                GridPosition? dial = null;
                Vector3 dialPosition = gate.transform.position;
                if (Layout.HasDialDevice)
                {
                    dial = new GridPosition(Layout.DialDeviceCell.x, Layout.DialDeviceCell.y);
                    dialPosition = MapWorldBuilder.CellCenter(Layout, Layout.DialDeviceCell.x, Layout.DialDeviceCell.y);
                }
                extraction.Setup(stargate, dial, dialPosition, interactions);
            }
            if (stargate != null && gateVortex)
            {
                Vortex = GateVortex.Create(stargate, Layout); // étape 142
                extraction.SetVortex(Vortex);
            }
            if (Plan.type == MissionType.Recapture && !UsesTestMap)
            {
                CreateBaseGenerator();
            }
            if (!Layout.HasObjective)
            {
                return;
            }

            Vector2Int cell = Layout.ObjectiveCell;
            Vector3 position = MapWorldBuilder.CellCenter(Layout, cell.x, cell.y);
            GameObject prefab = Plan.type == MissionType.Study || Plan.type == MissionType.Escort ? null // faits par le code (étapes 125 et 154)
                : Plan.type == MissionType.Recovery ? artifactPrefab
                : MissionTypeRules.GetObjectiveSymbol(Plan.type) == MapLayout.DeviceSymbol ? devicePrefab : cagePrefab;
            GameObject instance = prefab != null ? Instantiate(prefab, position, Quaternion.identity) : new GameObject();
            instance.name = "Objective_" + Plan.type;
            instance.transform.position = position;
            switch (Plan.type)
            {
                case MissionType.Recovery:
                    Objective = GetOrAdd<ArtifactObjective>(instance);
                    break;
                case MissionType.Sabotage:
                    var sabotage = GetOrAdd<SabotageObjective>(instance);
                    sabotage.SetExplosives(explosives);
                    Objective = sabotage;
                    break;
                case MissionType.Defense:
                case MissionType.BaseDefense:
                    if (instance.TryGetComponent(out SabotageObjective enemyDevice))
                    {
                        Destroy(enemyDevice); // le même générateur, mais à nous cette fois
                    }
                    var defense = GetOrAdd<DefenseObjective>(instance);
                    if (Plan.type == MissionType.BaseDefense)
                    {
                        defense.SetupBase(BaseDefenseRules.GetDeviceHealth(Plan.threatLevel), explosives);
                    }
                    else
                    {
                        defense.Setup(DefenseRules.GetDeviceHealth(Plan.threatLevel), DefenseRules.GetShieldTurn(Plan.threatLevel), explosives);
                    }
                    Objective = defense;
                    break;
                case MissionType.Study:
                    Objective = CreateSlabs(instance);
                    break;
                case MissionType.Escort:
                    Objective = GetOrAdd<EscortObjective>(instance); // l'émissaire arrive avec l'escouade : CreateEnvoy
                    break;
                default:
                    var rescue = GetOrAdd<CaptiveObjective>(instance);
                    CreateCaptive(rescue, staging, cell);
                    Objective = rescue;
                    break;
            }
            Objective.Initialize(mission, turnManager, gridManager, extraction, new GridPosition(cell.x, cell.y),
                CampaignOptionRules.ScaleTurns(Plan.options, MissionTypeRules.GetTurnLimit(Plan.type, Layout.ObjectiveDistance)));
            interactions.Register(Objective);
        }

        /// <summary>Étape 125 : une dalle dans le site, les autres dispersées (cases choisies par MapGenerator.PlaceSlabs).</summary>
        private StudyObjective CreateSlabs(GameObject instance)
        {
            var study = GetOrAdd<StudyObjective>(instance);
            Material stone = structureKit != null ? structureKit.GetStyle(StructureStyle.Stone)?.wall : null;
            var cells = new List<Vector2Int> { Layout.ObjectiveCell };
            foreach ((Vector2Int spot, int _) in Layout.CacheSpots)
            {
                cells.Add(spot);
            }
            for (int i = 0; i < cells.Count && i < StudyRules.SlabCount; i++)
            {
                Vector3 position = MapWorldBuilder.CellCenter(Layout, cells[i].x, cells[i].y);
                study.AddSlab(new GridPosition(cells[i].x, cells[i].y), StoneSlab.Create(position, instance.transform, i + 1, stone));
            }
            return study;
        }

        /// <summary>Étape 123 : le générateur de la base à reprendre, simple décor à contourner.</summary>
        private void CreateBaseGenerator()
        {
            if (devicePrefab == null)
            {
                return;
            }
            Vector2Int cell = BaseMapPlanner.GetGeneratorCell(Layout);
            GameObject generator = Instantiate(devicePrefab, MapWorldBuilder.CellCenter(Layout, cell.x, cell.y), Quaternion.identity);
            generator.name = "BaseGenerator";
            if (generator.TryGetComponent(out SabotageObjective enemyDevice))
            {
                Destroy(enemyDevice);
            }
        }

        /// <summary>Étape 94 : s'il y a un canon de défense sur la carte, les soldats peuvent le pirater ou le saboter (touche 0).</summary>
        private void RegisterCannonActions()
        {
            EnemyAwareness awareness = enemyAwareness != null ? enemyAwareness : FindAnyObjectByType<EnemyAwareness>();
            if (Plan.cannons <= 0 || interactions == null || awareness == null)
            {
                return;
            }
            var shots = FindAnyObjectByType<ShotController>();
            LayerMask blockers = 1 << (obstacleLayer != 0 ? obstacleLayer : Mathf.Max(0, LayerMask.NameToLayer("Obstacle")));
            interactions.Register(new CannonInteraction(false, awareness, shots, mission, gridManager, blockers));
            interactions.Register(new CannonInteraction(true, awareness, shots, mission, gridManager, blockers));
        }

        /// <summary>Anneaux de transport de la mission (étape 97) ; null s'il n'y en a pas.</summary>
        public TransportRings Rings { get; private set; }

        /// <summary>Étape 97 : deux plateformes reliées. Leur place est choisie au démarrage, quand la grille connaît le terrain.</summary>
        private void CreateRings()
        {
            if (!Plan.rings || interactions == null || Layout.DeploymentCells.Count == 0)
            {
                return;
            }
            var keepFree = new HashSet<Vector2Int>(Layout.DeploymentCells);
            foreach ((Vector2Int cell, int _) in Layout.CacheSpots)
            {
                keepFree.Add(cell);
            }
            keepFree.UnionWith(Layout.VillagerCells);
            var enemies = new List<GridPosition>();
            foreach (EnemyStart start in Layout.EnemyStarts)
            {
                enemies.Add(new GridPosition(start.X, start.Z, start.Level));
                keepFree.Add(new Vector2Int(start.X, start.Z));
            }
            Vector2 arrival = Vector2.zero;
            foreach (Vector2Int cell in Layout.DeploymentCells)
            {
                arrival += cell;
            }
            arrival /= Layout.DeploymentCells.Count;
            Vector2 site = Layout.Site != SiteKind.None ? Layout.SiteArea.center : new Vector2(Layout.Width / 2f, Layout.Depth / 2f);
            Rings = new GameObject("TransportRingPads").AddComponent<TransportRings>();
            Rings.Initialize(Plan.seed, gridManager, turnManager, enemyAwareness != null ? enemyAwareness : FindAnyObjectByType<EnemyAwareness>(), arrival, site,
                position => keepFree.Contains(new Vector2Int(position.X, position.Z)), enemies);
            interactions.Register(Rings);
        }

        /// <summary>Groupe qui garde le site : son premier membre est son chef (EnemyForceTable, « le chef d'abord »).</summary>
        private const int LeaderGroup = 1;

        /// <summary>
        /// Étape 81, mission de capture : la cible est le chef du groupe qui garde le site. Rien n'est posé sur la carte ; l'objectif le suit.
        /// </summary>
        private void CreateLeaderObjective()
        {
            if (Plan.type != MissionType.Capture || UsesTestMap || mission == null || interactions == null || enemiesRoot == null)
            {
                return;
            }
            foreach (EnemyStart start in Layout.EnemyStarts)
            {
                Transform enemy = Layout.GetEnemyGroup(start.Letter) == LeaderGroup ? enemiesRoot.Find("Enemy_" + char.ToUpperInvariant(start.Letter)) : null;
                if (enemy == null)
                {
                    continue;
                }
                var leader = new GameObject("Objective_" + Plan.type).AddComponent<LeaderObjective>();
                leader.SetTarget(enemy.GetComponent<Unit>());
                leader.Initialize(mission, turnManager, gridManager, extraction, new GridPosition(start.X, start.Z),
                    CampaignOptionRules.ScaleTurns(Plan.options, MissionTypeRules.GetTurnLimit(Plan.type, EstimateWalk(new Vector2Int(start.X, start.Z)))));
                interactions.Register(leader);
                Objective = leader;
                return;
            }
            Debug.LogError(LogPrefix + "Mission de capture sans chef sur la carte.", this);
        }

        /// <summary>Étape 122, embuscade : rien à prendre, il faut rentrer.</summary>
        private void CreateAmbush()
        {
            if (Plan.type != MissionType.Ambush || UsesTestMap || mission == null || Layout.SoldierStarts.Count == 0)
            {
                return;
            }
            var ambush = new GameObject("Objective_" + Plan.type).AddComponent<AmbushObjective>();
            ambush.Initialize(mission, turnManager, gridManager, extraction, new GridPosition(Layout.SoldierStarts[0].X, Layout.SoldierStarts[0].Z), 0);
            ambush.Begin(enemyAwareness != null ? enemyAwareness : FindAnyObjectByType<EnemyAwareness>());
            Objective = ambush;
        }

        /// <summary>Étape 105, évacuation d'un village : les habitants, et l'ennemi qui vient les prendre.</summary>
        private void CreateEvacuation()
        {
            if (Plan.type != MissionType.Evacuation || UsesTestMap || mission == null)
            {
                return;
            }
            if (Layout.VillagerCells.Count == 0 || Layout.DeploymentCells.Count == 0)
            {
                Debug.LogError(LogPrefix + "Évacuation sans habitant sur la carte.", this);
                return;
            }
            var evacuation = new GameObject("Objective_" + Plan.type).AddComponent<EvacuationObjective>();
            List<Villager> villagers = CreateVillagers(evacuation.transform);
            evacuation.Setup(villagers, explosives, GetArrivalCell());
            evacuation.Initialize(mission, turnManager, gridManager, extraction, villagers[0].Cell, 0);
            Objective = evacuation;
            EnemyAwareness awareness = enemyAwareness != null ? enemyAwareness : FindAnyObjectByType<EnemyAwareness>();
            if (awareness != null && awareness.TryGetComponent(out EnemyTurnController enemyTurn))
            {
                enemyTurn.SetRaid(evacuation, Plan.threatLevel);
            }
        }

        /// <summary>Une silhouette par habitant de la carte (étapes 105 et 149).</summary>
        private List<Villager> CreateVillagers(Transform parent)
        {
            Animator model = soldierPrefab != null ? soldierPrefab.GetComponentInChildren<Animator>(true) : null;
            if (model != null && model.gameObject == soldierPrefab)
            {
                model = null; // le modèle n'est pas séparable du soldat
            }
            var villagers = new List<Villager>();
            foreach (Vector2Int cell in Layout.VillagerCells)
            {
                villagers.Add(Villager.Create(parent, villagers.Count, MapWorldBuilder.CellCenter(Layout, cell.x, cell.y), new GridPosition(cell.x, cell.y), model));
            }
            return villagers;
        }

        private GridPosition GetArrivalCell()
        {
            Vector2Int arrival = Layout.DeploymentCells[Layout.DeploymentCells.Count / 2];
            return new GridPosition(arrival.x, arrival.y);
        }

        /// <summary>Habitants cachés de la mission (étape 149) ; null s'il n'y en a pas.</summary>
        public InhabitantController Inhabitants { get; private set; }

        private void CreateInhabitants()
        {
            if (Plan.type == MissionType.Evacuation || UsesTestMap || interactions == null || Layout.VillagerCells.Count == 0 || Layout.DeploymentCells.Count == 0)
            {
                return;
            }
            Inhabitants = new GameObject("Inhabitants").AddComponent<InhabitantController>();
            Inhabitants.Initialize(CreateVillagers(Inhabitants.transform), InhabitantRules.AreMiners(Layout.Site), turnManager, gridManager,
                squadVision != null ? squadVision : FindAnyObjectByType<SquadVision>(), squadRoot != null ? squadRoot.GetComponent<UnitSelectionController>() : null,
                explosives, GetArrivalCell());
            interactions.Register(Inhabitants);
        }

        /// <summary>
        /// Étape 112 : des Goa'uld cachés parmi les habitants. Comme les renforts, ce sont des ennemis en réserve ; l'un prend la place de son villageois
        /// quand il est démasqué. Tirés d'après la graine : une partie rechargée retrouve les mêmes.
        /// </summary>
        private void CreateInfiltrators(Transform staging)
        {
            if (Plan.infiltrators <= 0 || !(Objective is EvacuationObjective evacuation))
            {
                return;
            }
            var hidden = new Dictionary<int, Unit>();
            foreach (int index in InfiltrationRules.Choose(evacuation.Villagers.Count, Plan.infiltrators, Seed))
            {
                int number = hidden.Count;
                GameObject enemy = CreateEnemy(staging, InfiltrationRules.Key, new EnemyStart((char)('A' + number), 0, 0),
                    InfiltrationRules.GroupBase + number, EnemyGroupBehavior.Assault);
                if (enemy == null)
                {
                    return;
                }
                enemy.name = "Infiltrator_" + (number + 1);
                enemy.transform.position = new Vector3(-2f * (number + 1), ReserveHeight, 0f);
                var unit = enemy.GetComponent<Unit>();
                unit.SetInReserve();
                enemy.SetActive(true);
                if (enemy.TryGetComponent(out UnitVisibility visibility))
                {
                    visibility.SetVisible(false);
                }
                hidden.Add(index, unit);
            }
            evacuation.SetInfiltrators(hidden);
        }

        /// <summary>Distance de marche estimée depuis la zone d'arrivée : à vol d'oiseau, et un quart de détours.</summary>
        private int EstimateWalk(Vector2Int cell)
        {
            float nearest = float.MaxValue;
            foreach (Vector2Int start in Layout.DeploymentCells)
            {
                nearest = Mathf.Min(nearest, Vector2Int.Distance(start, cell));
            }
            return nearest < float.MaxValue ? Mathf.RoundToInt(nearest * 1.25f) : 0;
        }

        private static T GetOrAdd<T>(GameObject target) where T : Component
        {
            return target.TryGetComponent(out T existing) ? existing : target.AddComponent<T>();
        }

        /// <summary>
        /// Étape 56 : gardes de la base, joués par le joueur à la fin de l'escouade. Ils ne font pas partie de l'effectif de la campagne :
        /// ni expérience, ni blessures à soigner.
        /// </summary>
        private void CreateGuards(Transform staging)
        {
            guards.Clear();
            if (soldierPrefab == null || squadRoot == null)
            {
                return;
            }
            SoldierClassData guardClass = defaultClasses.Length > 0 ? defaultClasses[0] : null;
            List<string> names = BaseDefenseRules.CreateGuardNames(Mathf.Min(BaseDefenseRules.GetGuardCount(Plan.securityPost), Layout.GuardStarts.Count), Seed,
                CampaignSession.Current);
            for (int i = 0; i < names.Count; i++)
            {
                Vector2Int cell = Layout.GuardStarts[i];
                GameObject guard = Spawn(soldierPrefab, staging, squadRoot, "Guard_" + (i + 1), cell.x, cell.y);
                var unit = guard.GetComponent<Unit>();
                unit.Configure(names[i], captiveColor, gridManager);
                if (guardClass != null)
                {
                    guard.GetComponent<UnitClass>().Configure(guardClass);
                    guard.GetComponent<Combatant>().Configure(guardClass.Weapon, BaseDefenseRules.GuardAim);
                }
                if (guard.TryGetComponent(out UnitGrenades grenades))
                {
                    grenades.SetLoadout(null);
                }
                guards.Add(unit);
                guard.SetActive(true);
            }
        }

        /// <summary>
        /// Étape 154 : l'émissaire à escorter, joué par le joueur à la fin de l'escouade. Il n'est pas dans l'effectif de la base ; il porte l'arme légère
        /// des prisonniers libérés, de quoi se défendre.
        /// </summary>
        private void CreateEnvoy(Transform staging, int squadSize)
        {
            if (!(Objective is EscortObjective escort) || soldierPrefab == null || squadRoot == null || !TryFindFreeStart(squadSize, out Vector2Int cell))
            {
                return;
            }
            var taken = new List<string>();
            foreach (SoldierRecord soldier in CampaignSession.Current != null ? CampaignSession.Current.soldiers : new List<SoldierRecord>())
            {
                taken.Add(soldier.name);
            }
            GameObject instance = Spawn(soldierPrefab, staging, squadRoot, "Envoy", cell.x, cell.y);
            var unit = instance.GetComponent<Unit>();
            unit.Configure(EscortRules.CreateName(Plan.envoy, Seed, taken), captiveColor, gridManager);
            SoldierClassData envoyClass = CaptivePlanner.ChooseClass(defaultClasses, Seed, EscortRules.GetClassId(Plan.envoy));
            if (envoyClass != null)
            {
                instance.GetComponent<UnitClass>().Configure(envoyClass);
                instance.GetComponent<Combatant>().Configure(envoyClass.Weapon, soldierAim);
            }
            if (captiveWeapon != null)
            {
                instance.GetComponent<UnitClass>().SetEquipment(captiveWeapon, envoyClass != null ? envoyClass.Armor : null);
            }
            if (instance.TryGetComponent(out UnitGrenades grenades))
            {
                grenades.SetLoadout(null);
            }
            escort.SetEnvoy(unit, Plan.envoy);
            instance.SetActive(true);
        }

        /// <summary>Guerrier des Jaffas libres qui accompagne l'équipe (étape 83) ; null s'il n'y en a pas.</summary>
        public Unit Ally { get; private set; }

        /// <summary>
        /// Étape 83 : le guerrier allié, joué par le joueur à la fin de l'escouade. Il n'est pas dans l'effectif de la base. Son expérience
        /// suit le niveau de menace : il a déjà connu des combats comme ceux-là.
        /// </summary>
        private void CreateAlly(Transform staging, int squadSize)
        {
            SoldierClassData jaffa = Array.Find(defaultClasses, soldierClass => soldierClass != null && soldierClass.Origin == SoldierOrigin.Jaffa);
            if (string.IsNullOrEmpty(Plan.allyName) || UsesTestMap || jaffa == null || soldierPrefab == null || squadRoot == null
                || !TryFindFreeStart(squadSize, out Vector2Int cell))
            {
                return;
            }
            GameObject ally = Spawn(soldierPrefab, staging, squadRoot, "Ally", cell.x, cell.y);
            Ally = ally.GetComponent<Unit>();
            Ally.Configure(Plan.allyName, captiveColor, gridManager);
            var unitClass = ally.GetComponent<UnitClass>();
            unitClass.Configure(jaffa);
            ally.GetComponent<Combatant>().Configure(jaffa.Weapon, soldierAim);
            EnemyTypeEntry zatGuard = FindEnemyType("zat");
            WeaponData zat = zatGuard != null ? zatGuard.type.RecoveredWeapon : null;
            unitClass.SetEquipment(jaffa.Weapon, jaffa.Armor, zat != null ? zat : jaffa.Sidearm);
            int health = 0;
            int aim = 0;
            for (int i = 0; i < Mathf.Min(EnemyForceRules.ClampLevel(Plan.threatLevel), jaffa.Promotions.Length); i++)
            {
                health += jaffa.Promotions[i].healthBonus;
                aim += jaffa.Promotions[i].aimBonus;
            }
            unitClass.SetRankBonus(health, aim);
            if (ally.TryGetComponent(out UnitGrenades grenades))
            {
                grenades.SetLoadout(null);
            }
            ally.SetActive(true);
        }

        /// <summary>M.A.L.P. armé de l'équipe (étape 106) ; null s'il n'est pas venu.</summary>
        public Unit Vehicle { get; private set; }

        /// <summary>Étape 106 : le véhicule, joué par le joueur à la fin de l'escouade.</summary>
        private void CreateVehicle(Transform staging, int squadSize)
        {
            SoldierClassData data = Plan.vehicle && !UsesTestMap && campaign != null ? campaign.VehicleData : null;
            if (data == null || soldierPrefab == null || squadRoot == null || !TryFindFreeStart(squadSize, out Vector2Int cell))
            {
                return;
            }
            GameObject instance = Spawn(soldierPrefab, staging, squadRoot, "Vehicle", cell.x, cell.y);
            Vehicle = instance.GetComponent<Unit>();
            Vehicle.Configure("M.A.L.P.", vehicleColor, gridManager);
            UnitVehicle vehicle = UnitVehicle.Setup(instance);
            instance.GetComponent<Combatant>().Configure(data.Weapon, soldierAim);
            instance.GetComponent<UnitClass>().Configure(data);
            campaign.PrepareVehicle(Vehicle);
            MalpView.Attach(instance);
            if (interactions != null)
            {
                interactions.Register(new RepairInteraction(vehicle));
            }
            instance.SetActive(true);
        }

        /// <summary>Cases de départ déjà données au guerrier allié et au véhicule.</summary>
        private readonly HashSet<Vector2Int> extraStarts = new HashSet<Vector2Int>();

        /// <summary>Case libre de la zone de départ, la plus proche de la première position de l'escouade.</summary>
        private bool TryFindFreeStart(int squadSize, out Vector2Int cell)
        {
            cell = default;
            if (Layout.SoldierStarts.Count == 0)
            {
                return false;
            }
            var center = new Vector2(Layout.SoldierStarts[0].X, Layout.SoldierStarts[0].Z);
            float best = float.MaxValue;
            foreach (Vector2Int candidate in Layout.StartCells)
            {
                bool taken = extraStarts.Contains(candidate);
                for (int i = 0; i < Mathf.Min(squadSize, Layout.SoldierStarts.Count); i++)
                {
                    taken |= Layout.SoldierStarts[i].X == candidate.x && Layout.SoldierStarts[i].Z == candidate.y;
                }
                float distance = (candidate - center).sqrMagnitude;
                if (!taken && distance < best)
                {
                    best = distance;
                    cell = candidate;
                }
            }
            if (best >= float.MaxValue)
            {
                return false;
            }
            extraStarts.Add(cell);
            return true;
        }

        /// <summary>Étape 83 : les Asgard ramènent un soldat qui allait mourir, une fois dans la mission.</summary>
        private void PrepareEmergencyBeam()
        {
            if (Plan.emergencyBeam && mission != null && !MissionConditionRules.CutsTransmissions(Plan.condition))
            {
                GetOrAdd<EmergencyBeam>(mission.gameObject).Exclude(guards);
            }
        }

        /// <summary>
        /// Le prisonnier : un soldat de la carte, à la fin de la liste de l'escouade, armé d'une arme de poing une fois libre.
        /// Une fois sur deux un Jaffa rebelle, sinon un membre d'une équipe disparue ; nom et classe tirés d'après la graine.
        /// </summary>
        private void CreateCaptive(CaptiveObjective rescue, Transform staging, Vector2Int cell)
        {
            if (soldierPrefab == null || squadRoot == null)
            {
                return;
            }
            SoldierClassData captiveClass = CaptivePlanner.ChooseClass(defaultClasses, Seed, Plan.captiveClassId);
            SoldierRecord ownSoldier = CaptivePlanner.FindSoldier(Plan, CampaignSession.Current); // étape 63 : un des nôtres, capturé plus tôt
            CaptiveIdentity identity = ownSoldier != null ? CaptivePlanner.CreateIdentity(ownSoldier)
                : CaptivePlanner.CreateIdentity(captiveClass, Seed, CampaignSession.Current);
            GameObject captive = Spawn(soldierPrefab, staging, squadRoot, "Captive", cell.x, cell.y);
            var unit = captive.GetComponent<Unit>();
            unit.Configure(identity.Name, captiveColor, gridManager);
            if (captiveClass != null)
            {
                captive.GetComponent<UnitClass>().Configure(captiveClass);
                captive.GetComponent<Combatant>().Configure(captiveClass.Weapon, soldierAim);
            }
            if (captiveWeapon != null)
            {
                captive.GetComponent<UnitClass>().SetEquipment(captiveWeapon, null);
            }
            if (captive.TryGetComponent(out UnitGrenades grenades))
            {
                grenades.SetLoadout(null);
            }
            if (campaign != null)
            {
                campaign.PrepareCaptive(unit, ownSoldier);
            }
            rescue.SetCaptive(unit, identity);
            captive.SetActive(true);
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
                int group = Layout.GetEnemyGroup(start.Letter);
                EnemyGroupBehavior behavior = Plan.type == MissionType.Capture && group == LeaderGroup
                    ? EnemyGroupBehavior.Post // étape 81 : le chef et sa garde ne quittent pas le site
                    : Layout.GetGroupBehavior(group);
                GameObject enemy = CreateEnemy(staging, Layout.GetEnemyTypeKey(start.Letter), start, group, behavior);
                if (enemy != null)
                {
                    enemies.Add(enemy);
                }
            }
            return enemies;
        }

        /// <summary>Un ennemi désactivé, avec son type, son nom et son groupe (les membres passent en alerte ensemble). Null si le type est inconnu.</summary>
        private GameObject CreateEnemy(Transform staging, string key, EnemyStart start, int group, EnemyGroupBehavior behavior)
        {
            EnemyTypeEntry entry = FindEnemyType(key);
            if (entry == null)
            {
                Debug.LogError(LogPrefix + $"Type d'ennemi « {key} » inconnu pour '{start.Letter}' : ennemi ignoré.", this);
                return null;
            }
            GameObject prefab = entry.prefab != null ? entry.prefab : defaultEnemyPrefab;
            if (prefab == null)
            {
                return null;
            }
            string letter = char.ToUpperInvariant(start.Letter).ToString();
            GameObject enemy = Spawn(prefab, staging, enemiesRoot, "Enemy_" + letter, start.X, start.Z);
            int building = start.Level > 0 ? Layout.GetStructureAt(start.X, start.Z) : -1;
            if (building >= 0)
            {
                enemy.transform.position += Vector3.up * Layout.Structures[building].WallHeight; // étape 103 : sur le toit
            }
            enemy.GetComponent<Unit>().Configure(entry.type.IsUnique ? entry.type.DisplayName : entry.type.DisplayName + " " + letter, enemyColor, gridManager, UnitTeam.Enemy);
            enemy.GetComponent<UnitEnemyType>().Configure(entry.type, Plan.enemyAimBonus,
                Plan.enemyHealthBonus + (entry.type.IsCloaked ? AshrakSpawn.GetHealthBonus(Plan.threatLevel) : 0));
            CampaignFinale.WeakenShield(enemy, entry.type.IsUnique, Plan); // étape 165
            GetOrAdd<EnemyGroupMember>(enemy).Configure(group, behavior, new GridPosition(start.X, start.Z, start.Level));
            return enemy;
        }

        /// <summary>
        /// Étape 43 : ennemis en réserve, qui arriveront par les anneaux de transport. Créés tout de suite, sous la carte et hors de la
        /// grille, pour que tous les systèmes les connaissent. Tirés d'après la graine et le niveau de menace.
        /// </summary>
        private void CreateReserves(Transform staging, int squadSize)
        {
            EnemyAwareness awareness = enemyAwareness != null ? enemyAwareness : FindAnyObjectByType<EnemyAwareness>();
            bool isSwarmAssault = Plan.infested && Plan.type == MissionType.BaseDefense; // étape 129 : l'essaim passe notre porte
            int waveCount = UsesTestMap || Plan.shipCover || MissionConditionRules.CutsTransmissions(Plan.condition) ? 0 : Plan.infested && !isSwarmAssault ? InfestationRules.GetWaveCount(Plan.threatLevel, Plan.swarm)
                : ReinforcementRules.GetWaveCount(Plan.type, Plan.threatLevel);
            if (waveCount == 0 || enemiesRoot == null || awareness == null || !awareness.TryGetComponent(out ReinforcementController reinforcements))
            {
                return;
            }
            char letter = 'a';
            foreach (EnemyStart start in Layout.EnemyStarts)
            {
                letter = (char)Mathf.Max(letter, start.Letter + 1);
            }
            var random = new MapRandom(unchecked(Seed * 29 + 17));
            EnemyForceTable table = CreateForceTable();
            var waves = new List<List<Unit>>();
            var assaulters = new List<Unit>();
            for (int wave = 0; wave < waveCount; wave++)
            {
                var units = new List<Unit>();
                List<string> keys = isSwarmAssault ? InfestationRules.CreateAssault(Plan.threatLevel, Plan.swarm, wave, waveCount, squadSize) : Plan.infested ? CreateCopies() : new List<string>(ReinforcementRules.DrawWave(table, Plan.threatLevel, squadSize, random,
                    ReinforcementRules.GetMaxWaveSize(Plan.type, Plan.threatLevel)));
                for (int extra = Plan.type == MissionType.BaseDefense && !isSwarmAssault ? BaseDefenseRules.GetExtraEnemies(Plan.threatLevel, wave, squadSize) : 0; extra > 0; extra--)
                {
                    keys.Add(MapLayout.DefaultEnemyType); // étape 56 : l'attaque de la base est plus massive
                }
                foreach (string key in keys)
                {
                    GameObject enemy = CreateEnemy(staging, key, new EnemyStart(letter++, 0, 0), ReserveGroupBase + wave, EnemyGroupBehavior.Assault);
                    if (enemy == null)
                    {
                        continue;
                    }
                    enemy.transform.position = new Vector3(2f * (letter - 'a'), ReserveHeight, 0f);
                    var unit = enemy.GetComponent<Unit>();
                    unit.SetInReserve();
                    enemy.SetActive(true);
                    if (DefenseRules.IsAttacker(units.Count))
                    {
                        assaulters.Add(unit); // utile seulement pour une défense
                    }
                    units.Add(unit);
                }
                waves.Add(units);
            }
            if (Plan.infested)
            {
                awareness.SetSharedMind(true);
            }
            if (Plan.infested && !isSwarmAssault)
            {
                // Étape 85 : la Mère fabrique une série tous les deux tours dès que l'alerte est donnée, tant qu'elle est debout.
                reinforcements.SetWaves(waves, null, unchecked(Seed * 31 + 7), () => awareness.IsAlerted, InfestationRules.RestTurns);
                Unit mother = FindMother();
                if (mother != null)
                {
                    reinforcements.SetSpawner(mother);
                }
                return;
            }
            MissionObjective objective = Objective;
            if (objective is DefenseObjective defended)
            {
                if (defended.IsBase)
                {
                    // Étape 56 : toutes les vagues passent la porte, que le générateur tienne ou non.
                    reinforcements.SetWaves(waves, null, unchecked(Seed * 31 + 7), () => true, BaseDefenseRules.RestTurns, defended.Cell);
                    Vector2Int arrival = BaseMapPlanner.GetArrivalCell(Layout);
                    reinforcements.SetGate(stargate, new GridPosition(arrival.x, arrival.y), isSwarmAssault ? null : explosives,
                        BaseDefenseRules.ShockRadius); // étape 129 : les Réplicateurs ne lancent pas de grenade assommante
                    reinforcements.SetVortex(Vortex);
                    CreateIrisConsole(reinforcements);
                }
                else
                {
                    // Étape 49 : les vagues se suivent dès le premier tour, autour du générateur ; plus aucune une fois qu'il est détruit.
                    reinforcements.SetWaves(waves, null, unchecked(Seed * 31 + 7), () => !defended.IsOver,
                        DefenseRules.GetRestTurns(Plan.threatLevel), defended.Cell);
                    defended.Changed += () =>
                    {
                        if (defended.IsDestroyed)
                        {
                            reinforcements.StopWaves();
                        }
                    };
                }
                if (awareness.TryGetComponent(out EnemyTurnController enemyTurn))
                {
                    enemyTurn.SetAssault(defended, assaulters);
                }
                return;
            }
            if (objective is AmbushObjective)
            {
                // Étape 122 : ils se posent autour du point de départ de l'équipe, derrière elle, jamais devant la porte.
                reinforcements.SetWaves(waves, Layout.DeploymentCells, unchecked(Seed * 31 + 7),
                    () => awareness.IsAlerted, AmbushRules.RestTurns, objective.Cell);
                return;
            }
            reinforcements.SetWaves(waves, Layout.DeploymentCells, unchecked(Seed * 31 + 7), () => objective != null
                ? objective.ShouldLeave && (mission == null || !mission.IsObjectiveFailed) // l'escouade tient son objectif : il faut rentrer
                : awareness.IsAlerted);                                                     // élimination : l'alerte est donnée
        }

        /// <summary>Étape 85 : une série de petits Réplicateurs fabriqués par la Mère.</summary>
        private List<string> CreateCopies()
        {
            var keys = new List<string>();
            for (int i = 0; i < InfestationRules.GetCopiesPerWave(Plan.threatLevel, Plan.swarm); i++)
            {
                keys.Add(InfestationRules.ReplicatorKey);
            }
            return keys;
        }

        /// <summary>La Mère des Réplicateurs (null : aucune sur la carte).</summary>
        private Unit FindMother()
        {
            foreach (UnitEnemyType enemy in enemiesRoot.GetComponentsInChildren<UnitEnemyType>(true))
            {
                if (enemy.Data != null && enemy.Data.Key == InfestationRules.MotherKey)
                {
                    return enemy.Unit;
                }
            }
            Debug.LogWarning(LogPrefix + "Monde envahi sans Mère : aucun Réplicateur ne sera fabriqué.", this);
            return null;
        }

        /// <summary>Commande de l'iris de la base (étape 72) ; null sans poste de sécurité.</summary>
        public IrisConsole Iris { get; private set; }

        private void CreateIrisConsole(ReinforcementController reinforcements)
        {
            GameObject prefab = structureKit != null ? structureKit.IrisConsole : null;
            if (!Plan.securityPost || interactions == null || prefab == null)
            {
                return;
            }
            Vector2Int cell = BaseMapPlanner.GetConsoleCell(Layout);
            GameObject console = Instantiate(prefab, MapWorldBuilder.CellCenter(Layout, cell.x, cell.y), Quaternion.identity);
            console.name = "IrisConsole";
            Iris = console.GetComponent<IrisConsole>();
            Iris.Initialize(reinforcements, gridManager, mission, new GridPosition(cell.x, cell.y));
            interactions.Register(Iris);
        }

        /// <summary>Groupes d'ennemis de cette mission : ceux des Goa'uld, ou ceux du Trust (étape 145). null : valeurs de départ.</summary>
        private EnemyForceTable CreateForceTable()
        {
            return enemyForces == null ? null : Plan.trust ? enemyForces.CreateTrustTable() : enemyForces.CreateTable();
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
            // Réplicateurs (étape 85) et Ashrak (étape 89) viennent d'EnemyForces : une scène construite avant eux les connaît donc aussi.
            EnemyTypeData special = enemyForces != null ? enemyForces.FindSpecial(key) : null;
            return special != null ? new EnemyTypeEntry { type = special } : null;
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
