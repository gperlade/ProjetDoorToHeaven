using System;
using System.Collections.Generic;
using System.IO;
using DoorToHeaven.AI;
using DoorToHeaven.Audio;
using DoorToHeaven.Campaign;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Deployment;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Skills;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Outil d'éditeur qui construit la scène de mission CombatTest : caméra, grille, gestion des tours, contrôles,
    /// intelligence artificielle et interface. Depuis l'étape 40, la carte (relief, arbres, rochers, porte des étoiles),
    /// les soldats et les ennemis ne sont plus dans la scène : MissionMapBuilder les crée au lancement de la mission
    /// (carte générée d'après la graine de la mission, ou carte de test Assets/Data/Maps/ForestTest.txt).
    ///
    /// Utilisation :
    /// - dans Unity : menu "Door to Heaven > Build Combat Test Scene" ;
    /// - sans fenêtre : Unity.exe -batchmode -quit -projectPath . -executeMethod
    ///   DoorToHeaven.EditorTools.CombatTestSceneBuilder.Build
    ///
    /// Par sécurité, l'outil refuse de s'exécuter si la scène existe déjà :
    /// il n'écrase jamais une scène. Les matériaux, maillages et prefabs déjà présents
    /// sont réutilisés, pas remplacés.
    /// </summary>
    public static class CombatTestSceneBuilder
    {
        private const string LogPrefix = "[CombatTestSceneBuilder] ";

        // Emplacements des fichiers
        internal const string MapPath = "Assets/Data/Maps/ForestTest.txt";
        internal const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
        private const string ScenePath = "Assets/Scenes/CombatTest/CombatTest.unity";
        private const string ForestArtFolder = "Assets/Art/Environments/Forest";
        private const string MaterialsFolder = "Assets/Materials";
        private const string EnvironmentPrefabsFolder = "Assets/Prefabs/Environment";
        private const string UnitPrefabsFolder = "Assets/Prefabs/Units";
        private const string WeaponsDataFolder = "Assets/Data/Weapons";
        private const string StandardRiflePath = WeaponsDataFolder + "/Weapon_StandardRifle.asset";
        private const string GuardRiflePath = WeaponsDataFolder + "/Weapon_GuardRifle.asset";
        private const string AssaultRiflePath = WeaponsDataFolder + "/Weapon_AssaultRifle.asset";
        private const string JaffaStaffPath = WeaponsDataFolder + "/Weapon_JaffaStaff.asset";
        private const string SidearmPath = WeaponsDataFolder + "/Weapon_Sidearm.asset";
        private const string GrenadePath = WeaponsDataFolder + "/Grenade.asset";
        private const string ArmorsDataFolder = "Assets/Data/Armors";
        private const string ClassesDataFolder = "Assets/Data/Classes";
        private const string SkillsDataFolder = "Assets/Data/Skills";
        private const string EnemiesDataFolder = "Assets/Data/Enemies";
        private const string SoldiersDataFolder = "Assets/Data/Soldiers";
        private const string OverwatchSettingsPath = SoldiersDataFolder + "/OverwatchSettings.asset";
        private const string HunkerSettingsPath = SoldiersDataFolder + "/HunkerSettings.asset";
        private const string MoraleSettingsPath = SoldiersDataFolder + "/MoraleSettings.asset";
        private const string SuppressionFireSettingsPath = SkillsDataFolder + "/SuppressionFireSettings.asset";
        private const string GuardBehaviorPath = EnemiesDataFolder + "/EnemyBehavior_Guard.asset";
        private const string EffectsArtFolder = "Assets/Art/Effects";

        // Calques utilisés par la grille tactique et la sélection
        private const string GroundLayerName = "Ground";
        private const string ObstacleLayerName = "Obstacle";
        private const string UnitLayerName = "Unit";
        private const int FirstUserLayerIndex = 6;

        // Cartes d'actions nécessaires aux scripts de la scène
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private static readonly string[] RequiredActionMaps = { "Camera", "Tactical" };

        // Soldats hors campagne : noms et couleurs provisoires, dans l'ordre des numéros du plan (1, 2, 3, 4) ;
        // une carte générée hors campagne en place autant que de noms.
        private static readonly string[] SoldierNames = { "Alpha", "Bravo", "Charlie", "Delta" };
        private static readonly Color[] SoldierColors =
        {
            new Color(0.20f, 0.45f, 0.95f), // bleu
            new Color(0.25f, 0.75f, 0.30f), // vert
            new Color(0.95f, 0.55f, 0.15f), // orange
            new Color(0.60f, 0.30f, 0.85f)  // violet
        };

        // Ennemis : nom provisoire suivi de la lettre du plan (Garde A, Garde B…), couleur rouge

        // Précision de base (GameDesign) : soldats 70, gardes 65.
        private const int SoldierAim = 70;
        private const int GuardAim = 55; // 65 jusqu'au 2026-12-23
        private static readonly Color EnemyColor = new Color(0.80f, 0.12f, 0.10f);

        // Cercle de sélection (anneau au sol)
        private const float RingInnerRadius = 0.38f;
        private const float RingOuterRadius = 0.48f;
        private const int RingSegments = 48;
        private static readonly Color RingColor = new Color(0.35f, 1.2f, 1.5f); // cyan, au-delà de 1 pour briller
        private static readonly Color TargetMarkerColor = new Color(1.6f, 0.22f, 0.15f); // rouge lumineux
        private static readonly Color OverwatchMarkerColor = new Color(0.45f, 1.9f, 0.75f); // vert lumineux, au-delà de 1 pour briller
        private static readonly Color SuppressionMarkerColor = new Color(1.9f, 0.85f, 0.2f); // orange lumineux
        private static readonly Color SkillTargetMarkerColor = new Color(0.3f, 1.8f, 0.5f); // vert lumineux
        private static readonly Color SkillButtonColor = new Color(0.12f, 0.32f, 0.30f, 0.95f);
        private static readonly Color SpeedButtonColor = new Color(0.12f, 0.16f, 0.20f, 0.9f);
        private static readonly Color SpeedButtonSelectedColor = new Color(0.20f, 0.55f, 0.75f, 0.95f);
        private static readonly Color CoverShieldColor = new Color(0.55f, 0.95f, 1.6f);   // bleu clair lumineux
        private static readonly Color GrenadeBlastColor = new Color(1f, 0.45f, 0.1f, 0.42f);          // orange translucide : lancer possible
        private static readonly Color GrenadeBlastInvalidColor = new Color(0.6f, 0.6f, 0.6f, 0.28f);  // gris : lancer impossible
        private static readonly Color GrenadeCoverMarkerColor = new Color(1.9f, 0.35f, 0.2f);         // rouge lumineux : rocher détruit
        private static readonly Color GrenadeProjectileColor = new Color(0.22f, 0.26f, 0.18f);         // vert kaki
        private static readonly Color GrenadeFlashColor = new Color(2.4f, 1.1f, 0.3f, 0.6f);           // éclair orange
        private static readonly Color GrenadeButtonColor = new Color(0.40f, 0.20f, 0.10f, 0.95f);
        private const float TargetMarkerScale = 1.3f;

        // Déplacements : zone accessible (semi-transparente) et aperçu du trajet
        private static readonly Color OneActionColor = new Color(0.20f, 0.55f, 1.00f, 0.35f);  // bleu
        private static readonly Color TwoActionsColor = new Color(1.00f, 0.80f, 0.15f, 0.35f); // jaune
        private static readonly Color OverwatchPreviewColor = new Color(0.30f, 1.00f, 0.50f, 0.28f); // vert, choix de la vigilance
        private static readonly Color OverwatchActiveColor = new Color(0.30f, 1.00f, 0.50f, 0.12f);  // même vert, plus pâle
        private static readonly Color OverwatchHiddenPreviewColor = new Color(0.02f, 0.14f, 0.06f, 0.55f); // vert très sombre : pas de ligne de vue
        private static readonly Color OverwatchHiddenActiveColor = new Color(0.02f, 0.14f, 0.06f, 0.25f);
        private static readonly Color OverwatchEnemyColor = new Color(1.00f, 0.22f, 0.12f, 0.16f); // rouge pâle : ennemi en vigilance (étape 42)
        private static readonly Color PathColor = new Color(1f, 1f, 1f);
        private const float PathLineWidth = 0.08f;

        // Interface : résolution de référence (elle s'adapte aux autres tailles d'écran), marges et couleurs
        internal static readonly Vector2 HudReferenceResolution = new Vector2(1920f, 1080f);
        private const float HudMargin = 24f;
        private const int ActionButtonFontSize = 22; // texte réduit : les 5 actions tiennent sur une ligne
        internal const string BuiltinFontName = "LegacyRuntime.ttf";
        internal static readonly Color HudPanelColor = new Color(0f, 0f, 0f, 0.55f);
        internal static readonly Color HudTextColor = new Color(0.92f, 0.94f, 0.96f);
        internal static readonly Color EndTurnButtonColor = new Color(0.12f, 0.30f, 0.42f, 0.95f);
        private static readonly Color EnemyBannerColor = new Color(0.45f, 0.05f, 0.04f, 0.80f);
        private static readonly Color AimButtonColor = new Color(0.42f, 0.14f, 0.10f, 0.95f);
        private static readonly Color OverwatchButtonColor = new Color(0.10f, 0.32f, 0.20f, 0.95f);
        private static readonly Color HunkerButtonColor = new Color(0.20f, 0.27f, 0.36f, 0.95f);
        private static readonly Color ReloadButtonColor = new Color(0.34f, 0.28f, 0.14f, 0.95f);
        private static readonly Color StabilizeButtonColor = new Color(0.45f, 0.14f, 0.14f, 0.95f);
        private static readonly Color MeleeButtonColor = new Color(0.42f, 0.24f, 0.08f, 0.95f);
        private static readonly Color StunMarkerColor = new Color(0.35f, 0.75f, 2.2f); // bleu électrique lumineux (zat)
        private static readonly Color MoraleMarkerColor = new Color(1.3f, 0.55f, 2.1f); // violet lumineux (secoué, étape 66)
        private static readonly Color ShieldMarkerColor = new Color(2f, 1.6f, 0.35f); // or lumineux (bouclier goa'uld)
        private static readonly Color HitChanceTextColor = new Color(1.00f, 0.85f, 0.30f);
        internal static readonly Color HintTextColor = new Color(0.70f, 0.72f, 0.75f);
        private static readonly Color MissionResultOverlayColor = new Color(0f, 0f, 0f, 0.70f);
        private static readonly Color DetailsVeilColor = new Color(0f, 0f, 0f, 0.55f);       // voile de la fenêtre de détail (F1)
        private static readonly Color DetailsWindowColor = new Color(0.06f, 0.08f, 0.11f, 0.96f); // fond de la fenêtre de détail
        private static readonly Color InspectedEnemyRingColor = new Color(1.5f, 0.25f, 0.15f);     // rouge, au-delà de 1 pour briller

        // Trait lumineux des tirs (couleur au-delà de 1 pour briller)
        private static readonly Color ShotTracerColor = new Color(2.2f, 1.6f, 0.6f);
        private const float ShotTracerWidth = 0.05f;
        private static readonly Color SightLineColor = new Color(1.3f, 1.3f, 1.3f); // blanc légèrement lumineux
        private static readonly Color FogColor = new Color(0.02f, 0.03f, 0.05f, 0.5f);   // voile sombre : cases non vues
        private static readonly Color GhostColor = new Color(0.65f, 0.67f, 0.72f, 0.35f); // silhouette grise translucide
        private static readonly Color InteractButtonColor = new Color(0.10f, 0.34f, 0.52f, 0.95f);
        private static readonly Color ObjectiveMarkerColor = new Color(1f, 0.80f, 0.30f);
        private static readonly Color ExitMarkerColor = new Color(0.50f, 0.80f, 1f);
        private static readonly Color ExtractionZoneColor = new Color(0.30f, 0.65f, 1.0f, 0.34f); // bleu translucide
        private static readonly Color DeploymentZoneColor = new Color(0.25f, 1.0f, 0.45f, 0.32f); // vert translucide
        private static readonly Color StartMissionButtonColor = new Color(0.12f, 0.40f, 0.20f, 0.95f);
        private static readonly Color SquadTileColor = new Color(0.10f, 0.13f, 0.17f, 0.85f);   // vignette neutre
        private static readonly Color SquadTileSelectedColor = new Color(0.45f, 0.95f, 1.0f, 1f); // contour cyan du soldat sélectionné
        private static readonly Color TargetIconColor = new Color(0.45f, 0.10f, 0.08f, 0.90f);   // icône de cible (ciblage rapide)
        private static readonly Color TargetIconSelectedColor = new Color(1.0f, 0.85f, 0.30f, 1f); // contour de la cible choisie
        private const float SightLineWidth = 0.025f;
        private static readonly Color SuppressionBoltColor = new Color(2.4f, 0.9f, 0.25f); // orange vif (tir de la lance Jaffa)

        [MenuItem("Door to Heaven/Build Combat Test Scene")]
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                Debug.LogError(LogPrefix + "La scène " + ScenePath + " existe déjà. Rien n'a été modifié.");
                ExitIfBatchMode(1);
                return;
            }

            try
            {
                BuildScene();
                Debug.Log(LogPrefix + "Scène créée : " + ScenePath);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                ExitIfBatchMode(1);
            }
        }

        private static void BuildScene()
        {
            // Le plan de la carte de test est lu et vérifié en premier : s'il contient une erreur, rien n'est créé.
            MapLayout layout = MapLayout.Parse(File.ReadAllLines(MapPath), MapPath);
            CheckInputActionMaps();

            int groundLayer = EnsureLayer(GroundLayerName);
            int obstacleLayer = EnsureLayer(ObstacleLayerName);
            int unitLayer = EnsureLayer(UnitLayerName);

            EnsureFolder(ForestArtFolder);
            EnsureFolder(EnvironmentPrefabsFolder);
            EnsureFolder(UnitPrefabsFolder);
            EnsureFolder(EffectsArtFolder);
            EnsureFolder(WeaponsDataFolder);
            EnsureFolder(EnemiesDataFolder);
            EnsureFolder(SoldiersDataFolder);
            EnsureFolder(ClassesDataFolder);
            EnsureFolder(SkillsDataFolder);
            EnsureFolder(ArmorsDataFolder);

            Shader litShader = FindShaderOrThrow("Universal Render Pipeline/Lit");
            var materials = new ReliefMaterials
            {
                Cliff = GetOrCreateMaterial("M_Cliff", litShader, new Color(0.42f, 0.38f, 0.33f)),
                Grass = GetOrCreateMaterial("M_Grass", litShader, new Color(0.24f, 0.34f, 0.15f)),
                Ramp = GetOrCreateMaterial("M_Ramp", litShader, new Color(0.40f, 0.33f, 0.24f))
            };
            Material trunkMaterial = GetOrCreateMaterial("M_TreeTrunk", litShader, new Color(0.30f, 0.20f, 0.12f));
            Material foliageMaterial = GetOrCreateMaterial("M_TreeFoliage", litShader, new Color(0.13f, 0.32f, 0.12f));
            Material rockMaterial = GetOrCreateMaterial("M_Rock", litShader, new Color(0.45f, 0.45f, 0.43f));
            Mesh rampMesh = GetOrCreateRampMesh();

            // La nouvelle scène part d'une copie de SampleScene,
            // pour garder la lumière et le post-traitement déjà réglés.
            if (!AssetDatabase.CopyAsset(SampleScenePath, ScenePath))
            {
                throw new InvalidOperationException("Impossible de copier " + SampleScenePath);
            }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Couvertures (GameDesign) : arbre = totale, rocher = partielle. Le scan de la grille les lit.
            GameObject treePrefab = EnsureObstacleCover(GetOrCreateTreePrefab(obstacleLayer, trunkMaterial, foliageMaterial), CoverLevel.Full);
            // Les rochers peuvent être détruits par une grenade (GameDesign, « Arsenal ») ; les arbres résistent.
            GameObject rockPrefab = EnsureDestructible(EnsureObstacleCover(GetOrCreateRockPrefab(obstacleLayer, rockMaterial), CoverLevel.Partial));
            // Étape 40 : la carte n'est plus dans la scène. MissionMapBuilder la construit au lancement de la mission avec ces
            // fichiers : environnement (matériaux du relief, sol, arbres, rochers), porte des étoiles et DHD.
            MapEnvironmentData forest = MissionMapAssetsBuilder.GetOrCreateForestEnvironment(GetOrCreateForestGroundLayer(),
                GetOrCreateTerrainMaterial(), materials.Cliff, materials.Grass, materials.Ramp, rampMesh, new[] { treePrefab }, new[] { rockPrefab });
            // Étape 40c : désert et neige (choisis d'après la description de l'adresse), eau, lave et ciel des trois environnements.
            int waterLayer = LayerMask.NameToLayer("Water");
            if (waterLayer < 0)
            {
                throw new InvalidOperationException("Le calque « Water » de Unity est introuvable (Project Settings > Tags and Layers).");
            }
            EnvironmentAssetsBuilder.Result environmentAssets = EnvironmentAssetsBuilder.Build(forest, StructureAssetsBuilder.GetOrCreateKit(obstacleLayer),
                obstacleLayer);
            // Étape 40c, partie D : vraies textures de sol et de roche à la place des couleurs unies provisoires.
            GroundTexturesBuilder.Apply();
            ConfigureSceneLighting();
            GameObject stargatePrefab = MissionMapAssetsBuilder.GetOrCreateStargatePrefab(obstacleLayer);
            GameObject dialDevicePrefab = MissionMapAssetsBuilder.GetOrCreateDialDevicePrefab(obstacleLayer);
            var testMap = AssetDatabase.LoadAssetAtPath<TextAsset>(MapPath);
            if (testMap == null)
            {
                throw new InvalidOperationException("Carte de test introuvable : " + MapPath);
            }

            // Grille et caméra réglées sur la carte de test ; MissionMapBuilder les règle sur la carte construite au lancement.
            GridManager gridManager = CreateGrid(layout, groundLayer, obstacleLayer, waterLayer);
            CameraController cameraController = CreateCameraRig(layout, gridManager);
            Camera mainCamera = cameraController.GetComponentInChildren<Camera>();

            // Soldats et ennemis partagent le matériau blanc : leur couleur est appliquée par Unit.
            Material characterMaterial = GetOrCreateMaterial("M_Soldier", litShader, Color.white);
            Material healthBarMaterial = GetOrCreateMaterial("M_HealthBar", FindShaderOrThrow("Universal Render Pipeline/Unlit"), Color.white);
            WeaponData rifle = GetOrCreateStandardRifle();
            GrenadeData grenadeData = GetOrCreateGrenade();
            // Modèles 3D (Mixamo, Assets/Art/Characters) : import humanoïde et Animator Controller commun.
            CharacterModelSetup.ConfigureImports();
            RuntimeAnimatorController characterAnimator = CharacterModelSetup.GetOrCreateController();
            GameObject soldierPrefab = GetOrCreateSoldierPrefab(unitLayer, characterMaterial, healthBarMaterial, rifle, GetOrCreateHunkerSettings(), grenadeData, characterAnimator);
            // Armures (GameDesign, « Armures ») : 1 point pour le Soldat et le Jaffa (classes).
            // Les gardes portent l'armure légère (1 point, 2026-12-23) ; l'armure de garde (2 points) reste pour des ennemis plus forts.
            GetOrCreateArmor("Armor_Guard", "Armure de garde", 2, "Armure lourde des gardes.");
            ArmorData guardArmor = GetOrCreateArmor("Armor_GuardLight", "Armure légère de garde", 1, "Armure légère des gardes.");
            SoldierClassData[] soldierClasses = GetOrCreateSoldierClasses(rifle);
            // Types d'ennemis (étape 38) et leurs modèles 3D (étape 39) : un prefab par modèle, celui du garde par défaut.
            Dictionary<string, EnemyTypeData> enemyTypes = EnemyTypesBuilder.EnsureEnemyTypes();
            WeaponData guardRifle = GetOrCreateGuardRifle();
            GameObject enemyPrefab = GetOrCreateEnemyPrefab(unitLayer, characterMaterial, healthBarMaterial, guardRifle, grenadeData, guardArmor, GetOrCreateHunkerSettings(),
                characterAnimator, UnitPrefabsFolder + "/Enemy_Placeholder.prefab", CharacterModelSetup.GuardModelPath);
            var enemyPrefabsByType = new Dictionary<string, GameObject>();
            foreach (EnemyTypeData type in enemyTypes.Values)
            {
                string modelPath = type.HasOwnModel ? AssetDatabase.GetAssetPath(type.Model) : null;
                if (string.IsNullOrEmpty(modelPath) || !CharacterModelSetup.ConfigureCharacterModel(modelPath))
                {
                    continue; // pas de modèle propre, ou modèle inutilisable : modèle du garde
                }
                enemyPrefabsByType[type.Key] = GetOrCreateEnemyPrefab(unitLayer, characterMaterial, healthBarMaterial, guardRifle, grenadeData,
                    guardArmor, GetOrCreateHunkerSettings(), characterAnimator, $"{UnitPrefabsFolder}/Enemy_{Path.GetFileNameWithoutExtension(modelPath)}.prefab", modelPath);
            }
            TurnManager turnManager = new GameObject("TurnManager").AddComponent<TurnManager>();
            // Zone d'arrivée (D dans le plan) : la mission commence par le déploiement. Réglé de nouveau au lancement, d'après la carte.
            turnManager.SetStartsWithDeployment(layout.DeploymentCells.Count > 0);
            // Soldats et ennemis : créés au lancement par MissionMapBuilder, sous les objets "Squad" et "Enemies" (vides dans la scène).
            UnitSelectionController selection = CreateSquad(mainCamera, unitLayer);
            Transform enemiesRoot = new GameObject("Enemies").transform;
            // Types d'ennemis (étape 38) : section [TYPES] du plan, guerrier jaffa par défaut ; un prefab par modèle 3D (étape 39).
            MissionMapBuilder.EnemyTypeEntry[] enemyTypeEntries = CreateEnemyTypeEntries(layout, enemyTypes, enemyPrefabsByType);

            CreateSelectionRing(selection);

            // Mode tactique (déplacement ou visée), partagé par les contrôleurs de "Squad".
            selection.gameObject.AddComponent<TacticalModeState>();

            var moveController = selection.gameObject.AddComponent<UnitMoveController>();
            moveController.Configure(gridManager, turnManager, mainCamera, 1 << groundLayer);
            CreateMovementRangeView(moveController);
            CreatePathPreview(moveController);
            CreateCoverPreview(moveController, selection);
            CreateLineOfSightPreview(moveController, selection, (1 << groundLayer) | (1 << obstacleLayer));

            // Visée : clic sur les personnages (calque Unit) ; la vue est arrêtée par le relief et les obstacles.
            var targeting = selection.gameObject.AddComponent<TargetingController>();
            targeting.Configure(gridManager, turnManager, mainCamera, 1 << unitLayer, (1 << groundLayer) | (1 << obstacleLayer));
            // Sélection d'un garde pour le consulter (F1), sans jamais le contrôler.
            var inspection = selection.gameObject.AddComponent<EnemyInspectionController>();
            inspection.Configure(turnManager, mainCamera, 1 << unitLayer);
            CreateInspectedEnemyRing(inspection);
            // Vigilance : la souris oriente le cône sur le sol ; les gardes surveillés sont en ligne de vue.
            var overwatch = selection.gameObject.AddComponent<OverwatchController>();
            OverwatchSettings overwatchSettings = GetOrCreateOverwatchSettings();
            overwatch.Configure(gridManager, turnManager, mainCamera, 1 << groundLayer, (1 << groundLayer) | (1 << obstacleLayer), overwatchSettings);
            CreateOverwatchMarkers();
            CreateOverwatchConeView(overwatch, gridManager, (1 << groundLayer) | (1 << obstacleLayer));

            // Grenade (touche 5) : la souris vise une case du sol ; le lancer exige de voir la case.
            var grenadeThrower = selection.gameObject.AddComponent<GrenadeThrower>();
            grenadeThrower.Configure(gridManager, turnManager);
            var grenade = selection.gameObject.AddComponent<GrenadeController>();
            grenade.Configure(gridManager, turnManager, mainCamera, 1 << groundLayer, (1 << groundLayer) | (1 << obstacleLayer));
            CreateGrenadeViews(grenade, grenadeThrower);
            CreateTargetMarkers(targeting, overwatch, grenade);

            // Tir : le tir confirmé est résolu (tirage, dégâts), puis affiché par le trait lumineux.
            var shots = selection.gameObject.AddComponent<ShotController>();
            CreateShotTracer(shots);

            // Action « Se mettre à l'abri » (touche 3).
            var hunker = selection.gameObject.AddComponent<HunkerController>();
            hunker.Configure(gridManager, turnManager);

            // Action « Recharger » (touche 4).
            var reload = selection.gameObject.AddComponent<ReloadController>();
            reload.Configure(turnManager);

            // Action « Stabiliser » (touche 7, étape 33) : relever un soldat à terre voisin.
            var stabilize = selection.gameObject.AddComponent<StabilizeController>();
            stabilize.Configure(turnManager);

            // Action « Interagir » (touche 0, étape 40d) : artefact, prisonnier, charge, DHD, porte des étoiles.
            var interact = selection.gameObject.AddComponent<InteractController>();
            interact.Configure(turnManager);
            selection.gameObject.AddComponent<CarryController>(); // étape 45 : porter un soldat à terre (touche 0 aussi)

            // Corps à corps (touche 9, étape 38) : frapper un ennemi voisin. Aussi utilisé par les ennemis pendant leur tour.
            var melee = selection.gameObject.AddComponent<MeleeController>();
            melee.Configure(turnManager, gridManager);
            // Losanges au-dessus des personnages assommés (zat'nik'tel) et des Goa'uld protégés par leur bouclier.
            CreateStatusMarkers<StunMarkersView>("StunMarkers", "M_StunMarker", StunMarkerColor);
            CreateStatusMarkers<ShieldMarkersView>("ShieldMarkers", "M_ShieldMarker", ShieldMarkerColor);
            CreateStatusMarkers<MoraleMarkersView>("MoraleMarkers", "M_MoraleMarker", MoraleMarkerColor); // étape 66

            // Compétences actives des classes (touche 6) : cercles verts sous les alliés possibles, losange orange
            // au-dessus des gardes sous suppression.
            var skills = selection.gameObject.AddComponent<SkillController>();
            skills.Configure(gridManager, turnManager, moveController, mainCamera, 1 << unitLayer, (1 << groundLayer) | (1 << obstacleLayer));
            CreateSkillTargetMarkers(skills);
            CreateSuppressionMarkers();
            CreateSuppressionFireView();
            SoundAssetsBuilder.EnsureSounds(); // étape 54
            new GameObject("MissionSounds").AddComponent<MissionSounds>();

            // Passifs qui agissent d'eux-mêmes (Symbiote du Jaffa : +1 point de vie au début de chaque tour).
            var passiveEffects = selection.gameObject.AddComponent<PassiveEffectsController>();
            passiveEffects.Configure(turnManager);

            // Brouillard de guerre : les gardes ne sont montrés que si un soldat les voit (20 cases, ligne de vue).
            var squadVision = selection.gameObject.AddComponent<SquadVision>();
            squadVision.Configure(gridManager, (1 << groundLayer) | (1 << obstacleLayer));
            CreateFogOfWarViews(squadVision);

            // Phase de déploiement : placement des soldats dans la zone verte (symbole D du plan) avant le tour 1.
            var deployment = selection.gameObject.AddComponent<DeploymentController>();
            deployment.Configure(gridManager, turnManager, mainCamera, 1 << unitLayer, 1 << groundLayer, layout.DeploymentCells, squadVision);
            CreateDeploymentZoneView(deployment, turnManager);

            // Tirs de réaction des soldats en vigilance, pendant le déplacement des gardes.
            var reactionFire = selection.gameObject.AddComponent<ReactionFireController>();
            reactionFire.Configure(gridManager, turnManager, shots, (1 << groundLayer) | (1 << obstacleLayer), cameraController, overwatchSettings);

            // Mission : surveille les éliminations et déclare la victoire ou la défaite.
            var mission = new GameObject("Mission").AddComponent<MissionController>();
            mission.Configure(turnManager);
            // Retour par la porte (étape 40d) : DHD, zone bleue, départ des soldats.
            var extraction = mission.gameObject.AddComponent<ExtractionController>();
            extraction.Configure(deployment, gridManager);
            CreateExtractionZoneView(extraction);

            // Campagne : les soldats envoyés depuis la base remplacent ceux de la scène ; le bilan revient à la base.
            CampaignSettings campaignSettings = CampaignScenesBuilder.GetOrCreateSettings(soldierClasses, layout.SoldierStarts.Count);
            // Mission de test (provisoire, étape 40) : 4e destination de la porte, sur la carte ForestTest.
            MissionMapAssetsBuilder.EnsureTestDestination(campaignSettings);
            var campaignBridge = new GameObject("Campaign").AddComponent<CampaignMissionBridge>();
            campaignBridge.Configure(campaignSettings, selection.transform, mission, turnManager);
            campaignBridge.gameObject.AddComponent<MissionRecorder>().Configure(campaignSettings); // étape 55 : sauvegarde en plein combat

            // Intelligence artificielle des gardes : alerte collective et déroulé du tour ennemi.
            LayerMask sightBlockers = (1 << groundLayer) | (1 << obstacleLayer);
            var enemyForces = new GameObject("EnemyForces");
            EnemyBehaviorData guardBehavior = GetOrCreateGuardBehavior();
            var enemyAwareness = enemyForces.AddComponent<EnemyAwareness>();
            enemyAwareness.Configure(gridManager, shots, sightBlockers, guardBehavior);
            enemyForces.AddComponent<EnemyPatrolController>(); // étape 41 : trajets réglés au lancement par MissionMapBuilder
            enemyForces.AddComponent<EnemySkillController>().Configure(turnManager, sightBlockers); // étape 42 : compétences des ennemis
            enemyForces.AddComponent<ReinforcementController>().Configure(CreateTransportRings()); // étape 43 : renforts par les anneaux
            enemyForces.AddComponent<GliderController>().Configure(CreateGliderView()); // étape 68 : planeur de la mort
            var enemyTurn = enemyForces.AddComponent<EnemyTurnController>();
            enemyTurn.Configure(turnManager, shots, gridManager, cameraController, sightBlockers, guardBehavior, reactionFire, grenadeThrower);
            // Groupe qui passe en alerte pendant le tour du joueur : déplacement gratuit vers une couverture.
            enemyForces.AddComponent<EnemyAlertReaction>().Configure(turnManager, cameraController, selection, reactionFire, grenadeThrower);

            cameraController.gameObject.AddComponent<SelectionCameraFocus>().Configure(selection, turnManager);
            // Carte de la mission, construite au lancement avant tous les autres systèmes (étape 40).
            var mapBuilder = new GameObject("MissionMap").AddComponent<MissionMapBuilder>();
            CreateHud(turnManager, selection, targeting, overwatch, hunker, reload, grenade, grenadeThrower, shots, mission, enemyTurn, reactionFire,
                skills, passiveEffects, deployment, stabilize, melee, campaignSettings, interact, extraction, mapBuilder);

            mapBuilder.Configure(environmentAssets.Environments, testMap, stargatePrefab, dialDevicePrefab, groundLayer, soldierPrefab, enemyPrefab,
                enemyTypeEntries, soldierClasses, SoldierNames, SoldierColors, EnemyColor, SoldierAim, SoldierNames.Length);
            mapBuilder.ConfigureScene(gridManager, cameraController.transform, selection.transform, enemiesRoot, deployment, turnManager, campaignBridge);
            // Étape 40b : bâtiments des sites (matériaux et objets de décor faits avec les fichiers CC0 de Poly Haven).
            mapBuilder.ConfigureStructures(StructureAssetsBuilder.GetOrCreateKit(obstacleLayer), obstacleLayer);
            mapBuilder.ConfigureForces(EnemyTypesBuilder.EnsureEnemyForces(enemyTypes)); // étape 40e
            // Étape 40c : éclairage selon l'environnement et le moment de la journée, vue réduite la nuit, eau et lave.
            mapBuilder.ConfigureConditions(CreateLightingController(environmentAssets.Sky), squadVision, enemyAwareness, waterLayer);
            // Étape 40d : objectifs des missions (modèles provisoires) et arme du prisonnier libéré.
            mapBuilder.ConfigureObjectives(mission, extraction, interact, grenadeThrower, MissionObjectivesBuilder.GetOrCreateArtifact(obstacleLayer),
                MissionObjectivesBuilder.GetOrCreateGenerator(obstacleLayer), MissionObjectivesBuilder.GetOrCreateCage(),
                AssetDatabase.LoadAssetAtPath<WeaponData>(SidearmPath));

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                throw new InvalidOperationException("Impossible d'enregistrer la scène.");
            }

            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Vérifie, avant de construire quoi que ce soit, que les cartes de touches nécessaires existent.</summary>
        private static void CheckInputActionMaps()
        {
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            foreach (string mapName in RequiredActionMaps)
            {
                if (actions == null || actions.FindActionMap(mapName) == null)
                {
                    throw new InvalidOperationException($"Carte d'actions \"{mapName}\" introuvable dans {InputActionsPath}.");
                }
            }
        }

        private struct ReliefMaterials
        {
            public Material Cliff;
            public Material Grass;
            public Material Ramp;
        }

        // ------------------------------------------------------------------
        // Calques et dossiers
        // ------------------------------------------------------------------

        /// <summary>Retourne l'index du calque, en le créant s'il n'existe pas.</summary>
        private static int EnsureLayer(string layerName)
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");

            for (int i = 0; i < layers.arraySize; i++)
            {
                if (layers.GetArrayElementAtIndex(i).stringValue == layerName)
                {
                    return i;
                }
            }

            for (int i = FirstUserLayerIndex; i < layers.arraySize; i++)
            {
                SerializedProperty layer = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(layer.stringValue))
                {
                    layer.stringValue = layerName;
                    tagManager.ApplyModifiedPropertiesWithoutUndo();
                    return i;
                }
            }

            throw new InvalidOperationException("Aucun calque libre pour créer " + layerName);
        }

        /// <summary>Crée un dossier et ses parents s'ils n'existent pas (ex. "Assets/A/B").</summary>
        internal static void EnsureFolder(string folderPath)
        {
            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        // ------------------------------------------------------------------
        // Matériaux et maillages
        // ------------------------------------------------------------------

        internal static Shader FindShaderOrThrow(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new InvalidOperationException("Shader introuvable : " + shaderName);
            }
            return shader;
        }

        internal static Material GetOrCreateMaterial(string materialName, Shader shader, Color baseColor)
        {
            string path = MaterialsFolder + "/" + materialName + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }

            material = new Material(shader);
            material.SetColor("_BaseColor", baseColor);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>
        /// Maillage d'une rampe : un coin (prisme) de 1 × 1 × 1 m.
        /// Sa base est centrée sur l'origine et il monte vers +z (le nord avant rotation).
        /// </summary>
        private static Mesh GetOrCreateRampMesh()
        {
            string path = ForestArtFolder + "/Mesh_Ramp.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null)
            {
                return mesh;
            }

            var a = new Vector3(-0.5f, 0f, -0.5f); // bas, avant gauche
            var b = new Vector3(0.5f, 0f, -0.5f);  // bas, avant droit
            var c = new Vector3(0.5f, 0f, 0.5f);   // bas, arrière droit
            var d = new Vector3(-0.5f, 0f, 0.5f);  // bas, arrière gauche
            var e = new Vector3(-0.5f, 1f, 0.5f);  // haut, arrière gauche
            var f = new Vector3(0.5f, 1f, 0.5f);   // haut, arrière droit

            // Chaque face a ses propres sommets, pour des arêtes nettes.
            // Les triangles sont donnés dans le sens horaire vu de l'extérieur (convention Unity).
            var vertices = new[]
            {
                a, e, f, b,   // pente
                c, f, e, d,   // face arrière (verticale)
                a, b, c, d,   // dessous
                a, d, e,      // côté gauche
                b, f, c       // côté droit
            };
            var triangles = new[]
            {
                0, 1, 2, 0, 2, 3,
                4, 5, 6, 4, 6, 7,
                8, 9, 10, 8, 10, 11,
                12, 13, 14,
                15, 16, 17
            };

            mesh = new Mesh { name = "Mesh_Ramp", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // ------------------------------------------------------------------
        // Sol de la forêt (terrain construit au lancement par MapWorldBuilder)
        // ------------------------------------------------------------------

        private static TerrainLayer GetOrCreateForestGroundLayer()
        {
            string layerPath = ForestArtFolder + "/TL_ForestGround.terrainlayer";
            var terrainLayer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (terrainLayer != null)
            {
                return terrainLayer;
            }

            // Texture unie provisoire, en attendant une vraie texture de sol.
            string texturePath = ForestArtFolder + "/T_ForestGround.asset";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null)
            {
                const int textureSize = 4;
                texture = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false);
                var pixels = new Color[textureSize * textureSize];
                var groundColor = new Color(0.27f, 0.33f, 0.17f);
                for (int i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = groundColor;
                }
                texture.SetPixels(pixels);
                texture.Apply();
                AssetDatabase.CreateAsset(texture, texturePath);
            }

            terrainLayer = new TerrainLayer
            {
                diffuseTexture = texture,
                tileSize = new Vector2(2f, 2f),
                // Sol mat : par défaut Unity lit la brillance dans la transparence de l'image,
                // qui vaut 1 sur une image opaque, et le sol brillerait comme un miroir.
                smoothnessSource = TerrainLayerSmoothnessSource.ConstantOnly,
                smoothness = 0f
            };
            AssetDatabase.CreateAsset(terrainLayer, layerPath);
            return terrainLayer;
        }

        private static Material GetOrCreateTerrainMaterial()
        {
            string path = MaterialsFolder + "/M_Terrain.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }

            material = new Material(FindShaderOrThrow("Universal Render Pipeline/Terrain/Lit"));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // ------------------------------------------------------------------
        // Obstacles
        // ------------------------------------------------------------------

        private static GameObject GetOrCreateTreePrefab(int obstacleLayer, Material trunkMaterial, Material foliageMaterial)
        {
            string path = EnvironmentPrefabsFolder + "/Tree_Placeholder.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }

            var root = new GameObject("Tree_Placeholder");

            // Le tronc garde son collider : c'est lui que la grille détecte.
            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(root.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            trunk.transform.localScale = new Vector3(0.35f, 1.5f, 0.35f);
            trunk.GetComponent<Renderer>().sharedMaterial = trunkMaterial;

            // Le feuillage n'a pas de collider, pour ne pas gêner les clics de souris plus tard.
            GameObject foliage = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            foliage.name = "Foliage";
            foliage.transform.SetParent(root.transform, false);
            foliage.transform.localPosition = new Vector3(0f, 3.6f, 0f);
            foliage.transform.localScale = new Vector3(1.8f, 2.2f, 1.8f);
            foliage.GetComponent<Renderer>().sharedMaterial = foliageMaterial;
            UnityEngine.Object.DestroyImmediate(foliage.GetComponent<Collider>());

            return SaveAsPrefab(root, path, obstacleLayer);
        }

        private static GameObject GetOrCreateRockPrefab(int obstacleLayer, Material rockMaterial)
        {
            string path = EnvironmentPrefabsFolder + "/Rock_Placeholder.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }

            var root = new GameObject("Rock_Placeholder");

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.2f, 0f); // en partie enfoncé dans le sol
            body.transform.localScale = new Vector3(0.85f, 0.55f, 0.75f);
            body.GetComponent<Renderer>().sharedMaterial = rockMaterial;

            return SaveAsPrefab(root, path, obstacleLayer);
        }

        private static GameObject SaveAsPrefab(GameObject root, string path, int layer)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = layer;
            }

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            if (prefab == null)
            {
                throw new InvalidOperationException("Impossible de créer le prefab " + path);
            }
            return prefab;
        }

        // ------------------------------------------------------------------
        // Grille tactique
        // ------------------------------------------------------------------

        /// <summary>Ajoute l'objet "Grid" (scan de la grille et affichage de contrôle), réglé à la taille du plan.</summary>
        private static GridManager CreateGrid(MapLayout layout, int groundLayer, int obstacleLayer, int liquidLayer)
        {
            var gridObject = new GameObject("Grid");
            gridObject.transform.position = Vector3.zero;

            var gridManager = gridObject.AddComponent<GridManager>();
            // Étape 40c : l'eau et la lave (calque « Water ») rendent les cases infranchissables, sans arrêter la vue.
            gridManager.Configure(layout.Width, layout.Depth, 1f, Vector3.zero, 1 << groundLayer, 1 << obstacleLayer, 1 << liquidLayer);
            gridObject.AddComponent<GridDebugVisualizer>();
            return gridManager;
        }

        // ------------------------------------------------------------------
        // Éclairage (étape 40c)
        // ------------------------------------------------------------------

        /// <summary>
        /// Réglages d'éclairage enregistrés dans la scène : lumière ambiante en trois couleurs et brume légère, comme la forêt de jour.
        /// La brume activée dans la scène garde aussi, dans une version compilée du jeu, les variantes des matériaux qui l'affichent.
        /// MapLightingController les remplace au lancement selon l'environnement et le moment de la journée.
        /// </summary>
        private static void ConfigureSceneLighting()
        {
            MapLightingPreset day = MapLightingPreset.CreateDefault(EnvironmentChoice.Forest, TimeOfDay.Day);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = day.skyAmbient;
            RenderSettings.ambientEquatorColor = day.equatorAmbient;
            RenderSettings.ambientGroundColor = day.groundAmbient;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = day.fogColor;
            RenderSettings.fogDensity = day.fogDensity;
        }

        /// <summary>Contrôleur d'éclairage posé sur la lumière directionnelle de la scène (le soleil, ou la lune la nuit).</summary>
        private static MapLightingController CreateLightingController(Material skyTemplate)
        {
            Light sun = null;
            foreach (Light sceneLight in UnityEngine.Object.FindObjectsByType<Light>())
            {
                if (sceneLight.type == LightType.Directional)
                {
                    sun = sceneLight;
                    break;
                }
            }
            if (sun == null)
            {
                var sunObject = new GameObject("Directional Light");
                sun = sunObject.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.Soft;
                Debug.LogWarning(LogPrefix + "Pas de lumière directionnelle dans la scène : une lumière a été créée.");
            }
            var controller = new GameObject("MapLighting").AddComponent<MapLightingController>();
            controller.Configure(sun, skyTemplate);
            return controller;
        }

        // ------------------------------------------------------------------
        // Caméra
        // ------------------------------------------------------------------

        /// <summary>
        /// Place la caméra existante sous un pivot "CameraRig" au centre de la carte,
        /// ajoute le CameraController relié à la grille, et applique la position de départ.
        /// </summary>
        private static CameraController CreateCameraRig(MapLayout layout, GridManager gridManager)
        {
            GameObject mainCamera = GameObject.Find("Main Camera");
            if (mainCamera == null)
            {
                throw new InvalidOperationException("Objet 'Main Camera' introuvable dans la scène.");
            }

            var rig = new GameObject("CameraRig");
            rig.transform.position = new Vector3(layout.Width / 2f, 0f, layout.Depth / 2f);
            mainCamera.transform.SetParent(rig.transform, false);

            var controller = rig.AddComponent<CameraController>();
            controller.Configure(mainCamera.GetComponent<Camera>(), gridManager);
            controller.SnapToStartPose();
            return controller;
        }

        // ------------------------------------------------------------------
        // Escouade et sélection
        // ------------------------------------------------------------------

        /// <summary>
        /// Prefab provisoire d'un soldat : capsule de 1,80 m, avec déplacement, points d'action et points de vie.
        /// Un prefab créé lors d'une étape précédente est complété avec les composants qui lui manquent.
        /// </summary>
        private static GameObject GetOrCreateSoldierPrefab(int unitLayer, Material soldierMaterial, Material healthBarMaterial, WeaponData weapon,
            HunkerSettings hunkerSettings, GrenadeData grenade, RuntimeAnimatorController characterAnimator)
        {
            return GetOrCreateCharacterPrefab(UnitPrefabsFolder + "/Soldier_Placeholder.prefab", unitLayer, soldierMaterial,
                root =>
                {
                    EnsureComponent<Unit>(root);
                    EnsureComponent<UnitMovement>(root);
                    EnsureComponent<UnitActionPoints>(root);
                    EnsureComponent<Health>(root);
                    EnsureComponent<HealthBar>(root).Configure(healthBarMaterial);
                    EnsureComponent<Combatant>(root).Configure(weapon, SoldierAim);
                    EnsureComponent<EliminationHandler>(root);
                    EnsureComponent<UnitDowned>(root); // à 0 PV : à terre, 3 tours pour être secouru (étape 33)
                    EnsureComponent<UnitStun>(root); // zat'nik'tel ennemi (étape 38)
                    EnsureComponent<UnitMorale>(root).Configure(GetOrCreateMoraleSettings()); // secoué (étape 66)
                    EnsureComponent<UnitSuppression>(root); // suppression des gardes d'élite (étape 42)
                    EnsureComponent<UnitOverwatch>(root);
                    EnsureComponent<UnitHunker>(root).Configure(hunkerSettings);
                    EnsureComponent<UnitAmmo>(root);
                    EnsureComponent<UnitGrenades>(root).Configure(grenade);
                    EnsureComponent<UnitClass>(root);
                    EnsureComponent<UnitSkills>(root);
                    EnsureComponent<UnitArmor>(root); // armure donnée par la classe
                    EnsureComponent<ArmorBar>(root).Configure(healthBarMaterial);
                    CharacterModelSetup.AttachModel(root, CharacterModelSetup.SoldierModelPath, characterAnimator);
                },
                existing => CharacterModelSetup.HasModelOrNone(existing, CharacterModelSetup.SoldierModelPath, characterAnimator)
                    && existing.GetComponent<UnitMovement>() != null && existing.GetComponent<UnitActionPoints>() != null
                    && existing.GetComponent<UnitClass>() != null
                    && existing.GetComponent<UnitSkills>() != null
                    && existing.GetComponent<UnitArmor>() != null && existing.GetComponent<ArmorBar>() != null
                    && existing.GetComponent<Health>() != null && existing.GetComponent<HealthBar>() != null
                    && existing.GetComponent<EliminationHandler>() != null
                    && existing.GetComponent<UnitDowned>() != null
                    && existing.GetComponent<UnitStun>() != null
                    && HasMorale(existing)
                    && existing.GetComponent<UnitSuppression>() != null
                    && existing.GetComponent<UnitOverwatch>() != null
                    && existing.TryGetComponent(out UnitHunker hunker) && hunker.Settings == hunkerSettings
                    && existing.GetComponent<UnitAmmo>() != null
                    && existing.TryGetComponent(out UnitGrenades grenades) && grenades.Grenade == grenade
                    && HasWeapon(existing));
        }

        /// <summary>
        /// Prefab provisoire d'un garde : même capsule, avec déplacement, points de vie, 2 points d'action, fusil de garde
        /// et précision propre (GameDesign).
        /// </summary>
        private static GameObject GetOrCreateEnemyPrefab(int unitLayer, Material bodyMaterial, Material healthBarMaterial, WeaponData weapon,
            GrenadeData grenade, ArmorData armor, HunkerSettings hunkerSettings, RuntimeAnimatorController characterAnimator, string prefabPath, string modelPath)
        {
            return GetOrCreateCharacterPrefab(prefabPath, unitLayer, bodyMaterial,
                root =>
                {
                    EnsureComponent<Unit>(root);
                    EnsureComponent<UnitMovement>(root);
                    EnsureComponent<UnitActionPoints>(root);
                    EnsureComponent<Health>(root);
                    EnsureComponent<HealthBar>(root).Configure(healthBarMaterial);
                    EnsureComponent<Combatant>(root).Configure(weapon, GuardAim);
                    EnsureComponent<EliminationHandler>(root);
                    EnsureComponent<UnitAmmo>(root);
                    EnsureComponent<UnitGrenades>(root).Configure(grenade);
                    EnsureComponent<UnitSuppression>(root);
                    EnsureComponent<UnitVisibility>(root);
                    EnsureComponent<UnitArmor>(root).Configure(armor);
                    EnsureComponent<ArmorBar>(root).Configure(healthBarMaterial);
                    // Étape 38 : type d'ennemi (choisi par ennemi dans la scène), zat'nik'tel et bouclier personnel.
                    EnsureComponent<UnitEnemyType>(root);
                    EnsureComponent<UnitStun>(root);
                    EnsureComponent<UnitMorale>(root).Configure(GetOrCreateMoraleSettings()); // secoué (étape 66)
                    EnsureComponent<UnitEnergyShield>(root);
                    // Étape 42 : les ennemis se mettent aussi en vigilance et à l'abri.
                    EnsureComponent<UnitOverwatch>(root);
                    EnsureComponent<UnitHunker>(root).Configure(hunkerSettings);
                    CharacterModelSetup.AttachModel(root, modelPath, characterAnimator);
                },
                existing => CharacterModelSetup.HasModelOrNone(existing, modelPath, characterAnimator)
                    && existing.GetComponent<UnitMovement>() != null && existing.GetComponent<Health>() != null && existing.GetComponent<HealthBar>() != null
                    && existing.GetComponent<EliminationHandler>() != null && existing.GetComponent<UnitActionPoints>() != null
                    && existing.GetComponent<UnitSuppression>() != null
                    && existing.GetComponent<UnitVisibility>() != null
                    && existing.GetComponent<UnitEnemyType>() != null
                    && existing.GetComponent<UnitStun>() != null
                    && HasMorale(existing)
                    && existing.GetComponent<UnitEnergyShield>() != null
                    && existing.GetComponent<UnitOverwatch>() != null
                    && existing.TryGetComponent(out UnitHunker hunker) && hunker.Settings == hunkerSettings
                    && existing.TryGetComponent(out UnitArmor unitArmor) && unitArmor.Data == armor && existing.GetComponent<ArmorBar>() != null
                    && existing.GetComponent<UnitAmmo>() != null
                    && existing.TryGetComponent(out UnitGrenades grenades) && grenades.Grenade == grenade
                    && existing.TryGetComponent(out Combatant combatant) && combatant.Weapon == weapon && combatant.Aim == GuardAim);
        }

        /// <summary>Fichier de réglages d'équilibrage des gardes, créé avec les valeurs par défaut s'il n'existe pas.</summary>
        private static EnemyBehaviorData GetOrCreateGuardBehavior()
        {
            var behavior = AssetDatabase.LoadAssetAtPath<EnemyBehaviorData>(GuardBehaviorPath);
            if (behavior != null)
            {
                return behavior; // fichier existant : ses réglages (peut-être modifiés à la main) sont gardés
            }

            behavior = ScriptableObject.CreateInstance<EnemyBehaviorData>(); // valeurs par défaut : celles validées en 10b
            AssetDatabase.CreateAsset(behavior, GuardBehaviorPath);
            return behavior;
        }

        /// <summary>Fichier de réglages de la vigilance, créé avec les valeurs par défaut (validées) s'il n'existe pas.</summary>
        private static OverwatchSettings GetOrCreateOverwatchSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<OverwatchSettings>(OverwatchSettingsPath);
            if (settings != null)
            {
                return settings; // fichier existant : ses réglages (peut-être modifiés à la main) sont gardés
            }

            settings = ScriptableObject.CreateInstance<OverwatchSettings>();
            AssetDatabase.CreateAsset(settings, OverwatchSettingsPath);
            return settings;
        }

        /// <summary>Fichier de réglages de l'animation du tir de suppression, créé avec les valeurs par défaut s'il n'existe pas.</summary>
        private static SuppressionFireSettings GetOrCreateSuppressionFireSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<SuppressionFireSettings>(SuppressionFireSettingsPath);
            if (settings != null)
            {
                return settings; // fichier existant : ses réglages (peut-être modifiés à la main) sont gardés
            }

            settings = ScriptableObject.CreateInstance<SuppressionFireSettings>();
            AssetDatabase.CreateAsset(settings, SuppressionFireSettingsPath);
            return settings;
        }

        /// <summary>Fichier de réglages de l'abri, créé avec la valeur par défaut (validée) s'il n'existe pas.</summary>
        private static HunkerSettings GetOrCreateHunkerSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<HunkerSettings>(HunkerSettingsPath);
            if (settings != null)
            {
                return settings; // fichier existant : ses réglages (peut-être modifiés à la main) sont gardés
            }

            settings = ScriptableObject.CreateInstance<HunkerSettings>();
            AssetDatabase.CreateAsset(settings, HunkerSettingsPath);
            return settings;
        }

        /// <summary>Réglages du moral (étape 66), créés avec les valeurs par défaut s'ils n'existent pas.</summary>
        private static MoraleSettings GetOrCreateMoraleSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<MoraleSettings>(MoraleSettingsPath);
            if (settings != null)
            {
                return settings; // fichier existant : ses réglages (peut-être modifiés à la main) sont gardés
            }

            settings = ScriptableObject.CreateInstance<MoraleSettings>();
            AssetDatabase.CreateAsset(settings, MoraleSettingsPath);
            return settings;
        }

        private static bool HasMorale(GameObject prefab)
        {
            return prefab.TryGetComponent(out UnitMorale morale) && morale.Settings != null && morale.Settings == GetOrCreateMoraleSettings();
        }

        /// <summary>Fichier de données du fusil de garde (dégâts 1 à 2, portée 20 cases), créé s'il n'existe pas.</summary>
        private static WeaponData GetOrCreateGuardRifle()
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(GuardRiflePath);
            if (weapon != null)
            {
                return weapon;
            }

            weapon = ScriptableObject.CreateInstance<WeaponData>();
            weapon.Configure("Fusil de garde", 1, 2, 20f);
            AssetDatabase.CreateAsset(weapon, GuardRiflePath);
            return weapon;
        }

        private static bool HasWeapon(GameObject character)
        {
            return character.TryGetComponent(out Combatant combatant) && combatant.Weapon != null;
        }

        /// <summary>Fichier de données du fusil standard (dégâts 2 à 4, portée 20 cases), créé s'il n'existe pas.</summary>
        private static WeaponData GetOrCreateStandardRifle()
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(StandardRiflePath);
            if (weapon != null)
            {
                return weapon;
            }

            weapon = ScriptableObject.CreateInstance<WeaponData>();
            weapon.Configure("Fusil standard", 2, 4, 20f);
            AssetDatabase.CreateAsset(weapon, StandardRiflePath);
            return weapon;
        }

        /// <summary>
        /// Arme de classe : fichier créé avec les valeurs validées (GameDesign, « Classes et compétences ») s'il n'existe
        /// pas. Un fichier existant est gardé tel quel (ses réglages ont peut-être été modifiés à la main).
        /// </summary>
        private static WeaponData GetOrCreateClassWeapon(string path, string weaponName, int minDamage, int maxDamage, float range,
            int magazine, int criticalChance, bool infiniteAmmo, int aimModifier, int closeRangeBonus, float closeRangeCells, bool destroysArmor = false)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(path);
            if (weapon != null)
            {
                return weapon;
            }

            weapon = ScriptableObject.CreateInstance<WeaponData>();
            weapon.Configure(weaponName, minDamage, maxDamage, range);
            weapon.ConfigureTraits(magazine, criticalChance, infiniteAmmo, aimModifier, closeRangeBonus, closeRangeCells);
            weapon.SetDestroysArmor(destroysArmor);
            AssetDatabase.CreateAsset(weapon, path);
            return weapon;
        }

        /// <summary>Fichier d'une classe de soldat, créé s'il n'existe pas (un fichier existant est gardé tel quel).</summary>
        private static SoldierClassData GetOrCreateSoldierClass(string fileName, string className, int maxHealth, WeaponData weapon)
        {
            string path = ClassesDataFolder + "/" + fileName + ".asset";
            var soldierClass = AssetDatabase.LoadAssetAtPath<SoldierClassData>(path);
            if (soldierClass != null)
            {
                return soldierClass;
            }

            soldierClass = ScriptableObject.CreateInstance<SoldierClassData>();
            soldierClass.Configure(className, maxHealth, weapon);
            AssetDatabase.CreateAsset(soldierClass, path);
            return soldierClass;
        }

        /// <summary>
        /// Les 4 classes validées, dans l'ordre des soldats : Alpha Soldat, Bravo Scientifique, Charlie Jaffa,
        /// Delta Archéologue. Crée aussi les armes de classe qui manquent.
        /// </summary>
        private static SoldierClassData[] GetOrCreateSoldierClasses(WeaponData standardRifle)
        {
            WeaponData assaultRifle = GetOrCreateClassWeapon(AssaultRiflePath, "Fusil d'assaut", 3, 5, 20f,
                magazine: 4, criticalChance: 20, infiniteAmmo: false, aimModifier: 0, closeRangeBonus: 0, closeRangeCells: 6f);
            WeaponData jaffaStaff = GetOrCreateClassWeapon(JaffaStaffPath, "Lance Jaffa", 4, 6, 15f,
                magazine: 1, criticalChance: 10, infiniteAmmo: true, aimModifier: -10, closeRangeBonus: 0, closeRangeCells: 6f, destroysArmor: true);
            WeaponData sidearm = GetOrCreateClassWeapon(SidearmPath, "Arme de poing", 2, 3, 12f,
                magazine: 6, criticalChance: 10, infiniteAmmo: false, aimModifier: 0, closeRangeBonus: 10, closeRangeCells: 6f);

            // Compétences actives validées (GameDesign, « Classes et compétences »).
            SkillData assault = GetOrCreateSkill("Skill_AssaultMove", "Assaut éclair", SkillKind.AssaultMove, cost: 1, cooldown: 2,
                uses: 0, power: 0, range: 0f, "Se déplacer dans la zone bleue puis tirer, le tout pour 1 point.");
            SkillData heal = GetOrCreateSkill("Skill_Heal", "Soins", SkillKind.Heal, cost: 1, cooldown: 0,
                uses: 2, power: 3, range: 0f, "Rend 3 points de vie à un soldat voisin ou à soi-même (2 fois par mission).");
            SkillData suppression = GetOrCreateSkill("Skill_Suppression", "Tir de suppression", SkillKind.Suppression, cost: 1, cooldown: 1,
                uses: 0, power: 30, range: 0f, "La cible a −30 % pour toucher jusqu'à la fin de son prochain tour, sans dégâts.");
            SkillData coordination = GetOrCreateSkill("Skill_Coordination", "Coordination", SkillKind.Coordination, cost: 0, cooldown: 3,
                uses: 0, power: 1, range: 5f, "Un allié en vue, à 5 cases ou moins, regagne 1 point d'action.");

            // Armure de départ des classes qui en portent une (1 point) ; plus tard, l'équipement choisi avant la mission.
            ArmorData tacticalVest = GetOrCreateArmor("Armor_TacticalVest", "Gilet tactique", 1, "Gilet de protection du Soldat.");
            ArmorData jaffaArmor = GetOrCreateArmor("Armor_Jaffa", "Armure Jaffa", 1, "Armure de métal du Jaffa.");

            // Passifs validés (livraison 14c).
            PassiveData discipline = GetOrCreatePassive("Passive_Discipline", "Discipline", PassiveKind.Discipline, 0f,
                "Son tir de réaction en vigilance n'a pas le malus de −15 %.");
            PassiveData gadgets = GetOrCreatePassive("Passive_Gadgets", "Gadgets", PassiveKind.Gadgets, 2f, "2 grenades au lieu d'1.");
            PassiveData symbiote = GetOrCreatePassive("Passive_Symbiote", "Symbiote", PassiveKind.Symbiote, 1f,
                "+1 point de vie au début de chaque tour.");
            PassiveData observer = GetOrCreatePassive("Passive_Observer", "Observateur", PassiveKind.Observer, 120f,
                "Cône de vigilance de 120° au lieu de 90°.");

            return new[]
            {
                EnsureSidearm(EnsureArmor(EnsurePassive(EnsureActiveSkill(GetOrCreateSoldierClass("Class_Soldat", "Soldat", 5, assaultRifle), assault), discipline), tacticalVest), sidearm),
                EnsureSidearm(EnsurePassive(EnsureActiveSkill(GetOrCreateSoldierClass("Class_Scientifique", "Scientifique", 5, standardRifle), heal), gadgets), sidearm),
                EnsureSidearm(EnsureArmor(EnsurePassive(EnsureActiveSkill(GetOrCreateSoldierClass("Class_Jaffa", "Jaffa", 7, jaffaStaff), suppression), symbiote), jaffaArmor), sidearm),
                EnsurePassive(EnsureActiveSkill(GetOrCreateSoldierClass("Class_Archeologue", "Archéologue", 5, sidearm), coordination), observer)
            };
        }

        /// <summary>Fichier d'une compétence active, créé avec les valeurs validées s'il n'existe pas (un fichier existant est gardé).</summary>
        private static SkillData GetOrCreateSkill(string fileName, string skillName, SkillKind kind, int cost, int cooldown, int uses,
            int power, float range, string description)
        {
            string path = SkillsDataFolder + "/" + fileName + ".asset";
            var skill = AssetDatabase.LoadAssetAtPath<SkillData>(path);
            if (skill != null)
            {
                return skill;
            }

            skill = ScriptableObject.CreateInstance<SkillData>();
            skill.Configure(skillName, kind, cost, cooldown, uses, power, range, description);
            AssetDatabase.CreateAsset(skill, path);
            return skill;
        }

        /// <summary>Donne sa compétence active à une classe qui n'en a pas encore (une compétence déjà choisie est gardée).</summary>
        private static SoldierClassData EnsureActiveSkill(SoldierClassData soldierClass, SkillData skill)
        {
            if (soldierClass.ActiveSkill == null)
            {
                soldierClass.SetActiveSkill(skill);
                EditorUtility.SetDirty(soldierClass);
            }
            return soldierClass;
        }

        /// <summary>Fichier d'un passif, créé avec les valeurs validées s'il n'existe pas (un fichier existant est gardé).</summary>
        private static PassiveData GetOrCreatePassive(string fileName, string passiveName, PassiveKind kind, float value, string description)
        {
            string path = SkillsDataFolder + "/" + fileName + ".asset";
            var passive = AssetDatabase.LoadAssetAtPath<PassiveData>(path);
            if (passive != null)
            {
                return passive;
            }

            passive = ScriptableObject.CreateInstance<PassiveData>();
            passive.Configure(passiveName, kind, value, description);
            AssetDatabase.CreateAsset(passive, path);
            return passive;
        }

        /// <summary>Donne son passif à une classe qui n'en a pas encore (un passif déjà choisi est gardé).</summary>
        private static SoldierClassData EnsurePassive(SoldierClassData soldierClass, PassiveData passive)
        {
            if (soldierClass.Passive == null)
            {
                soldierClass.SetPassive(passive);
                EditorUtility.SetDirty(soldierClass);
            }
            return soldierClass;
        }

        /// <summary>Fichier d'une armure, créé avec les valeurs validées s'il n'existe pas (un fichier existant est gardé).</summary>
        private static ArmorData GetOrCreateArmor(string fileName, string armorName, int points, string description)
        {
            string path = ArmorsDataFolder + "/" + fileName + ".asset";
            var armor = AssetDatabase.LoadAssetAtPath<ArmorData>(path);
            if (armor != null)
            {
                return armor;
            }

            armor = ScriptableObject.CreateInstance<ArmorData>();
            armor.Configure(armorName, points, description);
            AssetDatabase.CreateAsset(armor, path);
            return armor;
        }

        /// <summary>Donne son armure de départ à une classe qui n'en a pas encore (une armure déjà choisie est gardée).</summary>
        private static SoldierClassData EnsureArmor(SoldierClassData soldierClass, ArmorData armor)
        {
            if (soldierClass.Armor == null)
            {
                soldierClass.SetArmor(armor);
                EditorUtility.SetDirty(soldierClass);
            }
            return soldierClass;
        }

        /// <summary>Donne sa seconde arme à une classe qui n'en a pas encore (étape 82 ; une arme déjà choisie est gardée).</summary>
        private static SoldierClassData EnsureSidearm(SoldierClassData soldierClass, WeaponData sidearm)
        {
            if (soldierClass.Sidearm == null)
            {
                soldierClass.SetSidearm(sidearm);
                EditorUtility.SetDirty(soldierClass);
            }
            return soldierClass;
        }

        /// <summary>Ajoute DestructibleCover à un prefab d'obstacle (rocher) s'il ne l'a pas, et retourne le prefab à jour.</summary>
        private static GameObject EnsureDestructible(GameObject prefab)
        {
            if (prefab.GetComponent<DestructibleCover>() != null)
            {
                return prefab;
            }

            string path = AssetDatabase.GetAssetPath(prefab);
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            EnsureComponent<DestructibleCover>(contents);
            PrefabUtility.SaveAsPrefabAsset(contents, path);
            PrefabUtility.UnloadPrefabContents(contents);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>Fichier de la grenade, créé avec les valeurs par défaut (validées) s'il n'existe pas.</summary>
        private static GrenadeData GetOrCreateGrenade()
        {
            var grenade = AssetDatabase.LoadAssetAtPath<GrenadeData>(GrenadePath);
            if (grenade != null)
            {
                return grenade; // fichier existant : ses réglages (peut-être modifiés à la main) sont gardés
            }

            grenade = ScriptableObject.CreateInstance<GrenadeData>();
            AssetDatabase.CreateAsset(grenade, GrenadePath);
            return grenade;
        }

        /// <summary>
        /// Affichages de la grenade : zone d'explosion sous la souris (avec les croix des rochers détruits),
        /// et effet du lancer (grenade en vol, éclair de l'explosion).
        /// </summary>
        private static void CreateGrenadeViews(GrenadeController grenade, GrenadeThrower thrower)
        {
            var area = new GameObject("GrenadeBlastArea");
            area.AddComponent<MeshFilter>();
            area.AddComponent<MeshRenderer>();
            GameObject coverMarker = CreateMeshTemplate("CoverDestroyedMarkerTemplate", area.transform, GetOrCreateCrossMesh(),
                GetOrCreateDoubleSidedUnlitMaterial("M_GrenadeCoverMarker", GrenadeCoverMarkerColor));
            area.AddComponent<GrenadeTargetView>().Configure(grenade,
                GetOrCreateTransparentUnlitMaterial("M_GrenadeBlast", GrenadeBlastColor),
                GetOrCreateTransparentUnlitMaterial("M_GrenadeBlast_Invalid", GrenadeBlastInvalidColor),
                coverMarker);

            var effect = new GameObject("GrenadeEffect");
            Transform projectile = CreateEffectSphere("GrenadeProjectile", effect.transform, 0.18f,
                GetOrCreateMaterial("M_GrenadeProjectile", FindShaderOrThrow("Universal Render Pipeline/Unlit"), GrenadeProjectileColor));
            Transform flash = CreateEffectSphere("GrenadeFlash", effect.transform, 1f,
                GetOrCreateTransparentUnlitMaterial("M_GrenadeFlash", GrenadeFlashColor));
            effect.AddComponent<GrenadeEffectView>().Configure(thrower, projectile, flash);
        }

        /// <summary>Sphère d'effet (sans collider ni ombre), enfant désactivé de parent.</summary>
        private static Transform CreateEffectSphere(string objectName, Transform parent, float diameter, Material material)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = objectName;
            UnityEngine.Object.DestroyImmediate(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(parent, false);
            sphere.transform.localScale = Vector3.one * diameter;
            var sphereRenderer = sphere.GetComponent<MeshRenderer>();
            sphereRenderer.sharedMaterial = material;
            sphereRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sphereRenderer.receiveShadows = false;
            sphere.SetActive(false);
            return sphere.transform;
        }

        /// <summary>Maillage d'une croix plate (horizontale, 0,5 m), centrée sur l'origine : rocher qui sera détruit.</summary>
        private static Mesh GetOrCreateCrossMesh()
        {
            string path = EffectsArtFolder + "/Mesh_GrenadeCoverMarker.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null)
            {
                return mesh;
            }

            const float halfLength = 0.25f;
            const float halfWidth = 0.05f;
            var vertices = new Vector3[8];
            var triangles = new int[12];
            for (int bar = 0; bar < 2; bar++)
            {
                // Deux barres tournées de +45° et −45° autour de l'axe vertical.
                Quaternion rotation = Quaternion.Euler(0f, bar == 0 ? 45f : -45f, 0f);
                int v = bar * 4;
                vertices[v] = rotation * new Vector3(-halfWidth, 0f, -halfLength);
                vertices[v + 1] = rotation * new Vector3(-halfWidth, 0f, halfLength);
                vertices[v + 2] = rotation * new Vector3(halfWidth, 0f, halfLength);
                vertices[v + 3] = rotation * new Vector3(halfWidth, 0f, -halfLength);
                int t = bar * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }

            mesh = new Mesh { name = "Mesh_GrenadeCoverMarker", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>Ajoute ou règle la couverture (CoverProvider) d'un prefab d'obstacle, et retourne le prefab à jour.</summary>
        private static GameObject EnsureObstacleCover(GameObject prefab, CoverLevel cover)
        {
            if (prefab.TryGetComponent(out CoverProvider provider) && provider.Cover == cover)
            {
                return prefab;
            }

            string path = AssetDatabase.GetAssetPath(prefab);
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            EnsureComponent<CoverProvider>(contents).Configure(cover);
            PrefabUtility.SaveAsPrefabAsset(contents, path);
            PrefabUtility.UnloadPrefabContents(contents);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>
        /// Crée un prefab de personnage (capsule de 1,80 m × 0,6 m posée au sol), ou complète un prefab existant
        /// auquel il manque des composants (isComplete = false). addComponents ajoute les composants manquants.
        /// </summary>
        private static GameObject GetOrCreateCharacterPrefab(string path, int unitLayer, Material bodyMaterial,
            Action<GameObject> addComponents, Func<GameObject, bool> isComplete)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                if (!isComplete(existing))
                {
                    GameObject contents = PrefabUtility.LoadPrefabContents(path);
                    addComponents(contents);
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                    PrefabUtility.UnloadPrefabContents(contents);
                    existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                }
                return existing;
            }

            var root = new GameObject(Path.GetFileNameWithoutExtension(path));

            // La capsule Unity fait 2 m de haut et 1 m de large : réduite à 1,80 m × 0,6 m.
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);
            body.GetComponent<Renderer>().sharedMaterial = bodyMaterial;

            addComponents(root);
            return SaveAsPrefab(root, path, unitLayer);
        }

        private static T EnsureComponent<T>(GameObject target) where T : Component
        {
            return target.TryGetComponent(out T component) ? component : target.AddComponent<T>();
        }

        /// <summary>
        /// Crée l'objet "Squad" (contrôleur de sélection), vide : MissionMapBuilder y crée les soldats au lancement,
        /// dans l'ordre des numéros du plan (c'est l'ordre de la touche Tab).
        /// </summary>
        private static UnitSelectionController CreateSquad(Camera mainCamera, int unitLayer)
        {
            var squad = new GameObject("Squad");
            var selection = squad.AddComponent<UnitSelectionController>();
            selection.Configure(mainCamera, 1 << unitLayer);
            return selection;
        }

        /// <summary>
        /// Types d'ennemis donnés à MissionMapBuilder, chacun avec son prefab (son propre modèle 3D, sinon celui du garde).
        /// Vérifie aussi que les types de la carte de test existent (section [TYPES]).
        /// </summary>
        private static MissionMapBuilder.EnemyTypeEntry[] CreateEnemyTypeEntries(MapLayout testLayout, Dictionary<string, EnemyTypeData> types,
            Dictionary<string, GameObject> prefabsByType)
        {
            foreach (EnemyStart start in testLayout.EnemyStarts)
            {
                string typeKey = testLayout.GetEnemyTypeKey(start.Letter);
                if (!types.ContainsKey(typeKey))
                {
                    throw new InvalidOperationException($"L'ennemi '{start.Letter}' a un type inconnu « {typeKey} » "
                        + $"(types possibles : {string.Join(", ", types.Keys)}).");
                }
            }

            var entries = new List<MissionMapBuilder.EnemyTypeEntry>();
            foreach (EnemyTypeData type in types.Values)
            {
                entries.Add(new MissionMapBuilder.EnemyTypeEntry
                {
                    type = type,
                    prefab = prefabsByType.TryGetValue(type.Key, out GameObject prefab) ? prefab : null
                });
            }
            return entries.ToArray();
        }

        /// <summary>Anneau lumineux posé au sol sous le soldat sélectionné (piloté par SelectionIndicator).</summary>
        private static void CreateSelectionRing(UnitSelectionController selection)
        {
            var ring = new GameObject("SelectionRing");
            ring.AddComponent<MeshFilter>().sharedMesh = GetOrCreateRingMesh();

            var ringRenderer = ring.AddComponent<MeshRenderer>();
            ringRenderer.sharedMaterial = GetOrCreateMaterial("M_SelectionRing", FindShaderOrThrow("Universal Render Pipeline/Unlit"), RingColor);
            ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringRenderer.receiveShadows = false;

            ring.AddComponent<SelectionIndicator>().Configure(selection);
        }

        /// <summary>Anneau rouge posé au sol sous le garde consulté (piloté par InspectedEnemyIndicator).</summary>
        private static void CreateInspectedEnemyRing(EnemyInspectionController inspection)
        {
            var ring = new GameObject("InspectedEnemyRing");
            ring.AddComponent<MeshFilter>().sharedMesh = GetOrCreateRingMesh();

            var ringRenderer = ring.AddComponent<MeshRenderer>();
            ringRenderer.sharedMaterial = GetOrCreateMaterial("M_InspectedEnemyRing", FindShaderOrThrow("Universal Render Pipeline/Unlit"), InspectedEnemyRingColor);
            ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringRenderer.receiveShadows = false;
            ringRenderer.enabled = false;

            ring.AddComponent<InspectedEnemyIndicator>().Configure(inspection);
        }

        /// <summary>Objet qui affiche la zone accessible : bleu (1 action) et jaune (2 actions).</summary>
        private static void CreateMovementRangeView(UnitMoveController moveController)
        {
            var range = new GameObject("MovementRange");
            range.AddComponent<MeshFilter>();

            var rangeRenderer = range.AddComponent<MeshRenderer>();
            rangeRenderer.sharedMaterials = new[]
            {
                GetOrCreateTransparentUnlitMaterial("M_MoveRange_OneAction", OneActionColor),
                GetOrCreateTransparentUnlitMaterial("M_MoveRange_TwoActions", TwoActionsColor)
            };
            rangeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rangeRenderer.receiveShadows = false;

            range.AddComponent<MovementRangeView>().Configure(moveController);
        }

        /// <summary>Objet qui affiche l'aperçu du trajet : une ligne et un repère sur la case visée.</summary>
        private static void CreatePathPreview(UnitMoveController moveController)
        {
            Material pathMaterial = GetOrCreateMaterial("M_PathPreview", FindShaderOrThrow("Universal Render Pipeline/Unlit"), PathColor);

            var preview = new GameObject("PathPreview");
            var line = preview.AddComponent<LineRenderer>();
            line.sharedMaterial = pathMaterial;
            line.useWorldSpace = true;
            line.widthMultiplier = PathLineWidth;
            line.numCornerVertices = 2;
            line.numCapVertices = 2;
            line.positionCount = 0;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;

            // Le repère réutilise l'anneau du cercle de sélection, en blanc.
            var marker = new GameObject("DestinationMarker");
            marker.transform.SetParent(preview.transform, false);
            marker.AddComponent<MeshFilter>().sharedMesh = GetOrCreateRingMesh();
            var markerRenderer = marker.AddComponent<MeshRenderer>();
            markerRenderer.sharedMaterial = pathMaterial;
            markerRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            markerRenderer.receiveShadows = false;

            preview.AddComponent<PathPreview>().Configure(moveController, line, marker.transform);
        }

        /// <summary>
        /// Objet qui affiche un cercle rouge sous chaque ennemi qu'on peut viser.
        /// Le modèle de cercle (réutilisant l'anneau du cercle de sélection) est un enfant désactivé, copié à la demande.
        /// </summary>
        private static void CreateTargetMarkers(TargetingController targeting, OverwatchController overwatch, GrenadeController grenade)
        {
            var markers = new GameObject("TargetMarkers");

            var template = new GameObject("TargetMarkerTemplate");
            template.transform.SetParent(markers.transform, false);
            template.AddComponent<MeshFilter>().sharedMesh = GetOrCreateRingMesh();
            var templateRenderer = template.AddComponent<MeshRenderer>();
            templateRenderer.sharedMaterial = GetOrCreateMaterial("M_TargetMarker", FindShaderOrThrow("Universal Render Pipeline/Unlit"), TargetMarkerColor);
            templateRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            templateRenderer.receiveShadows = false;
            // Plus grand que le cercle de sélection (rayon 0,49 à 0,62 m au lieu de 0,38 à 0,48 m) : bien visible de loin.
            template.transform.localScale = new Vector3(TargetMarkerScale, 1f, TargetMarkerScale);
            template.SetActive(false);

            markers.AddComponent<TargetMarkersView>().Configure(targeting, template, overwatch, grenade);
        }

        /// <summary>
        /// Objet qui affiche un losange lumineux au-dessus de chaque soldat en vigilance.
        /// Le modèle de losange est un enfant désactivé, copié à la demande.
        /// </summary>
        private static void CreateOverwatchMarkers()
        {
            var markers = new GameObject("OverwatchMarkers");
            Material material = GetOrCreateMaterial("M_OverwatchMarker", FindShaderOrThrow("Universal Render Pipeline/Unlit"), OverwatchMarkerColor);
            GameObject template = CreateMeshTemplate("OverwatchMarkerTemplate", markers.transform, GetOrCreateDiamondMesh(), material);
            markers.AddComponent<OverwatchMarkersView>().Configure(template);
        }

        /// <summary>Cercles verts sous les alliés qu'on peut choisir pour une compétence (Soins, Coordination).</summary>
        private static void CreateSkillTargetMarkers(SkillController skills)
        {
            var markers = new GameObject("SkillTargetMarkers");
            Material material = GetOrCreateMaterial("M_SkillTargetMarker", FindShaderOrThrow("Universal Render Pipeline/Unlit"), SkillTargetMarkerColor);
            GameObject template = CreateMeshTemplate("SkillTargetMarkerTemplate", markers.transform, GetOrCreateRingMesh(), material);
            template.transform.localScale = new Vector3(TargetMarkerScale, 1f, TargetMarkerScale);
            markers.AddComponent<SkillTargetMarkersView>().Configure(skills, template);
        }

        /// <summary>Losange orange au-dessus de chaque garde sous suppression (même forme que la vigilance).</summary>
        /// <summary>Losanges d'un état (assommé, bouclier…) : même gabarit que ceux de la suppression, couleur propre.</summary>
        private static void CreateStatusMarkers<TView>(string objectName, string materialName, Color color) where TView : UnitStatusMarkersView
        {
            var markers = new GameObject(objectName);
            Material material = GetOrCreateMaterial(materialName, FindShaderOrThrow("Universal Render Pipeline/Unlit"), color);
            GameObject template = CreateMeshTemplate(objectName + "Template", markers.transform, GetOrCreateDiamondMesh(), material);
            markers.AddComponent<TView>().Configure(template);
        }

        private static void CreateSuppressionMarkers()
        {
            var markers = new GameObject("SuppressionMarkers");
            Material material = GetOrCreateMaterial("M_SuppressionMarker", FindShaderOrThrow("Universal Render Pipeline/Unlit"), SuppressionMarkerColor);
            GameObject template = CreateMeshTemplate("SuppressionMarkerTemplate", markers.transform, GetOrCreateDiamondMesh(), material);
            markers.AddComponent<SuppressionMarkersView>().Configure(template);
        }

        /// <summary>Boucliers de couverture : case survolée pendant l'aperçu d'un déplacement, sinon case du soldat sélectionné.</summary>
        private static void CreateCoverPreview(UnitMoveController moveController, UnitSelectionController selection)
        {
            var shields = new GameObject("CoverPreview");
            Material shieldMaterial = GetOrCreateDoubleSidedUnlitMaterial("M_CoverShield", CoverShieldColor);
            Mesh fullShield = GetOrCreateShieldMesh(false);
            GameObject shieldTemplate = CreateMeshTemplate("CoverShieldTemplate", shields.transform, fullShield, shieldMaterial);
            shields.AddComponent<CoverPreviewView>().Configure(moveController, shieldTemplate, fullShield, GetOrCreateShieldMesh(true), selection);
        }

        /// <summary>Zone de déploiement : carrés verts sur les cases de la zone, visibles seulement pendant le déploiement.</summary>
        private static void CreateDeploymentZoneView(DeploymentController deployment, TurnManager turnManager)
        {
            var zone = new GameObject("DeploymentZone");
            zone.AddComponent<MeshFilter>();
            var zoneRenderer = zone.AddComponent<MeshRenderer>();
            zoneRenderer.sharedMaterial = GetOrCreateTransparentUnlitMaterial("M_DeploymentZone", DeploymentZoneColor);
            zoneRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            zoneRenderer.receiveShadows = false;
            zone.AddComponent<DeploymentZoneView>().Configure(deployment, turnManager);
        }

        /// <summary>Zone de retour (étape 40d) : la zone d'arrivée en bleu, une fois la porte rouverte au DHD.</summary>
        private static void CreateExtractionZoneView(ExtractionController extraction)
        {
            var zone = new GameObject("ExtractionZone");
            zone.AddComponent<MeshFilter>();
            var zoneRenderer = zone.AddComponent<MeshRenderer>();
            zoneRenderer.sharedMaterial = GetOrCreateTransparentUnlitMaterial("M_ExtractionZone", ExtractionZoneColor);
            zoneRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            zoneRenderer.receiveShadows = false;
            zone.AddComponent<ExtractionZoneView>().Configure(extraction);
        }

        /// <summary>Repère : un texte du Canvas avec un contour noir, placé au-dessus d'un point de la scène par ObjectiveHud.</summary>
        private static Text CreateObjectiveMarker(string objectName, Transform root, int uiLayer, Font font, Color color)
        {
            Text marker = CreateUiText(objectName, root, uiLayer, font, 24, FontStyle.Bold, TextAnchor.LowerCenter, string.Empty);
            marker.color = color;
            marker.lineSpacing = 0.85f;
            marker.rectTransform.pivot = new Vector2(0.5f, 0f);
            marker.rectTransform.sizeDelta = new Vector2(220f, 60f);
            var outline = marker.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(2f, -2f);
            marker.gameObject.SetActive(false);
            return marker;
        }

        /// <summary>Brouillard de guerre : voile sombre sur les cases non vues et silhouettes grises des gardes sortis de la vue.</summary>
        private static void CreateFogOfWarViews(SquadVision squadVision)
        {
            var fog = new GameObject("FogOfWar");
            fog.AddComponent<MeshFilter>();
            var fogRenderer = fog.AddComponent<MeshRenderer>();
            fogRenderer.sharedMaterial = GetOrCreateTransparentUnlitMaterial("M_FogOfWar", FogColor);
            fogRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fogRenderer.receiveShadows = false;
            fog.AddComponent<FogOverlayView>().Configure(squadVision);

            // Silhouette : même capsule que le corps des personnages (1,80 m × 0,6 m), sans collider (on ne clique pas dessus).
            var ghosts = new GameObject("EnemyGhosts");
            var template = new GameObject("GhostTemplate");
            template.transform.SetParent(ghosts.transform, false);
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(template.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);
            var bodyRenderer = body.GetComponent<MeshRenderer>();
            bodyRenderer.sharedMaterial = GetOrCreateTransparentUnlitMaterial("M_EnemyGhost", GhostColor);
            bodyRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bodyRenderer.receiveShadows = false;
            template.SetActive(false);
            ghosts.AddComponent<EnemyGhostView>().Configure(squadVision, template);
        }

        /// <summary>Traits blancs entre la case de destination survolée et les gardes visibles depuis cette case.</summary>
        private static void CreateLineOfSightPreview(UnitMoveController moveController, UnitSelectionController selection, LayerMask sightBlockers)
        {
            var view = new GameObject("LineOfSightPreview");
            var template = new GameObject("SightLineTemplate");
            template.transform.SetParent(view.transform, false);
            var line = template.AddComponent<LineRenderer>();
            line.sharedMaterial = GetOrCreateMaterial("M_SightLine", FindShaderOrThrow("Universal Render Pipeline/Unlit"), SightLineColor);
            line.useWorldSpace = true;
            line.widthMultiplier = SightLineWidth;
            line.numCapVertices = 2;
            line.positionCount = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            template.SetActive(false);
            view.AddComponent<LineOfSightPreviewView>().Configure(moveController, selection, line, sightBlockers);
        }

        /// <summary>Modèle désactivé (maillage + matériau, sans ombre), enfant de parent, copié à la demande par un affichage.</summary>
        private static GameObject CreateMeshTemplate(string objectName, Transform parent, Mesh mesh, Material material)
        {
            var template = new GameObject(objectName);
            template.transform.SetParent(parent, false);
            template.AddComponent<MeshFilter>().sharedMesh = mesh;
            var templateRenderer = template.AddComponent<MeshRenderer>();
            templateRenderer.sharedMaterial = material;
            templateRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            templateRenderer.receiveShadows = false;
            template.SetActive(false);
            return template;
        }

        /// <summary>Objet qui affiche les éventails de vigilance au sol (choix de la direction, puis soldats en vigilance) ; cases sans ligne de vue plus sombres.</summary>
        private static void CreateOverwatchConeView(OverwatchController overwatch, GridManager gridManager, LayerMask sightBlockers)
        {
            var view = new GameObject("OverwatchCones");
            view.AddComponent<OverwatchConeView>().Configure(overwatch, gridManager, sightBlockers,
                GetOrCreateTransparentUnlitMaterial("M_OverwatchCone", OverwatchPreviewColor),
                GetOrCreateTransparentUnlitMaterial("M_OverwatchCone_NoSight", OverwatchHiddenPreviewColor),
                GetOrCreateTransparentUnlitMaterial("M_OverwatchConeActive", OverwatchActiveColor),
                GetOrCreateTransparentUnlitMaterial("M_OverwatchConeActive_NoSight", OverwatchHiddenActiveColor),
                GetOrCreateTransparentUnlitMaterial("M_OverwatchConeEnemy", OverwatchEnemyColor));
        }

        /// <summary>Anneaux de transport (étape 43) : cercles au sol pendant le tour d'avertissement, puis arrivée des renforts.</summary>
        private static TransportRingsView CreateTransportRings()
        {
            var view = new GameObject("TransportRings").AddComponent<TransportRingsView>();
            view.Configure(GetOrCreateMaterial("M_TransportRings", FindShaderOrThrow("Universal Render Pipeline/Unlit"), new Color(1f, 0.82f, 0.45f)));
            return view;
        }

        /// <summary>Planeur de la mort (étape 68) : zone rouge au sol, planeur provisoire et ses tirs.</summary>
        private static GliderView CreateGliderView()
        {
            var glider = new GameObject("DeathGlider");
            glider.AddComponent<MeshFilter>();
            var zoneRenderer = glider.AddComponent<MeshRenderer>();
            zoneRenderer.sharedMaterial = GetOrCreateTransparentUnlitMaterial("M_GliderZone", new Color(1f, 0.12f, 0.08f, 0.7f));
            zoneRenderer.sortingOrder = 1; // par-dessus les cases bleues et jaunes du déplacement
            zoneRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            zoneRenderer.receiveShadows = false;
            var view = glider.AddComponent<GliderView>();
            view.Configure(GetOrCreateMaterial("M_DeathGlider", FindShaderOrThrow("Universal Render Pipeline/Lit"), new Color(0.20f, 0.17f, 0.13f)),
                GetOrCreateMaterial("M_GliderBolt", FindShaderOrThrow("Universal Render Pipeline/Unlit"), new Color(2.4f, 1.1f, 0.3f)));
            return view;
        }

        /// <summary>Objet qui affiche le trait lumineux d'un tir (LineRenderer, invisible entre deux tirs).</summary>
        private static void CreateShotTracer(ShotController shots)
        {
            var tracer = new GameObject("ShotTracer");
            var line = tracer.AddComponent<LineRenderer>();
            line.sharedMaterial = GetOrCreateMaterial("M_ShotTracer", FindShaderOrThrow("Universal Render Pipeline/Unlit"), ShotTracerColor);
            line.useWorldSpace = true;
            line.widthMultiplier = ShotTracerWidth;
            line.numCapVertices = 2;
            line.positionCount = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;

            tracer.AddComponent<ShotTracer>().Configure(shots);
        }

        /// <summary>Animation du tir de suppression : traits orange répétés vers le garde, sans dégâts.</summary>
        private static void CreateSuppressionFireView()
        {
            var view = new GameObject("SuppressionFire");
            var template = new GameObject("SuppressionBoltTemplate");
            template.transform.SetParent(view.transform, false);
            var line = template.AddComponent<LineRenderer>();
            line.sharedMaterial = GetOrCreateMaterial("M_SuppressionBolt", FindShaderOrThrow("Universal Render Pipeline/Unlit"), SuppressionBoltColor);
            line.useWorldSpace = true;
            line.widthMultiplier = ShotTracerWidth * 1.4f;
            line.numCapVertices = 2;
            line.positionCount = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            template.SetActive(false);
            view.AddComponent<SuppressionFireView>().Configure(line, GetOrCreateSuppressionFireSettings());
        }

        /// <summary>Matériau URP Unlit opaque, visible des deux côtés (boucliers, icônes plates).</summary>
        private static Material GetOrCreateDoubleSidedUnlitMaterial(string materialName, Color color)
        {
            string path = MaterialsFolder + "/" + materialName + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }

            material = new Material(FindShaderOrThrow("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off); // « Render Face : Both » dans l'Inspector
            material.doubleSidedGI = true;
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>
        /// Matériau URP Unlit semi-transparent. Les réglages ci-dessous sont ceux qu'applique
        /// l'Inspector quand on choisit "Surface Type : Transparent" et "Blending Mode : Alpha".
        /// </summary>
        internal static Material GetOrCreateTransparentUnlitMaterial(string materialName, Color color)
        {
            string path = MaterialsFolder + "/" + materialName + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }

            material = new Material(FindShaderOrThrow("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Surface", 1f); // transparent
            material.SetFloat("_Blend", 0f);   // alpha
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>Maillage d'un losange (octaèdre) : 0,36 m de large, 0,6 m de haut, centré sur l'origine.</summary>
        private static Mesh GetOrCreateDiamondMesh()
        {
            string path = EffectsArtFolder + "/Mesh_OverwatchDiamond.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null)
            {
                return mesh;
            }

            const float halfWidth = 0.18f;
            const float halfHeight = 0.3f;
            var vertices = new[]
            {
                new Vector3(0f, halfHeight, 0f),  // 0 : pointe du haut
                new Vector3(0f, -halfHeight, 0f), // 1 : pointe du bas
                new Vector3(halfWidth, 0f, 0f),   // 2 à 5 : tour du milieu
                new Vector3(0f, 0f, halfWidth),
                new Vector3(-halfWidth, 0f, 0f),
                new Vector3(0f, 0f, -halfWidth),
            };
            // Faces tournées vers l'extérieur (sens horaire vu de dehors).
            var triangles = new[]
            {
                0, 3, 2,  0, 4, 3,  0, 5, 4,  0, 2, 5,
                1, 2, 3,  1, 3, 4,  1, 4, 5,  1, 5, 2,
            };

            mesh = new Mesh { name = "Mesh_OverwatchDiamond", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>
        /// Maillage d'un bouclier (écu à pointe basse), vertical, centré sur l'origine : 0,5 m de large, 0,6 m de haut.
        /// Le demi-bouclier n'en garde que la moitié gauche. Matériau double face : le sens des faces importe peu.
        /// </summary>
        private static Mesh GetOrCreateShieldMesh(bool half)
        {
            string meshName = half ? "Mesh_CoverShieldHalf" : "Mesh_CoverShieldFull";
            string path = EffectsArtFolder + "/" + meshName + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null)
            {
                return mesh;
            }

            const float halfWidth = 0.25f;
            const float halfHeight = 0.3f;
            Vector3[] vertices;
            int[] triangles;
            if (half)
            {
                vertices = new[]
                {
                    new Vector3(-halfWidth, halfHeight, 0f), new Vector3(0f, halfHeight, 0f),
                    new Vector3(0f, -halfHeight, 0f), new Vector3(-halfWidth, 0f, 0f),
                };
                triangles = new[] { 0, 1, 2, 0, 2, 3 };
            }
            else
            {
                vertices = new[]
                {
                    new Vector3(-halfWidth, halfHeight, 0f), new Vector3(halfWidth, halfHeight, 0f),
                    new Vector3(halfWidth, 0f, 0f), new Vector3(0f, -halfHeight, 0f), new Vector3(-halfWidth, 0f, 0f),
                };
                triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 3, 4 };
            }

            mesh = new Mesh { name = meshName, vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>Maillage d'un anneau plat, centré sur l'origine, face visible vers le haut.</summary>
        private static Mesh GetOrCreateRingMesh()
        {
            string path = EffectsArtFolder + "/Mesh_SelectionRing.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null)
            {
                return mesh;
            }

            var vertices = new Vector3[RingSegments * 2];
            var normals = new Vector3[RingSegments * 2];
            var triangles = new int[RingSegments * 6];

            for (int i = 0; i < RingSegments; i++)
            {
                float angle = i * 2f * Mathf.PI / RingSegments;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                vertices[i * 2] = direction * RingOuterRadius;
                vertices[i * 2 + 1] = direction * RingInnerRadius;
                normals[i * 2] = Vector3.up;
                normals[i * 2 + 1] = Vector3.up;

                int outer = i * 2;
                int inner = i * 2 + 1;
                int nextOuter = ((i + 1) % RingSegments) * 2;
                int nextInner = nextOuter + 1;

                // Deux triangles par segment, dans le sens horaire vu du dessus (face vers le haut).
                int t = i * 6;
                triangles[t] = outer;
                triangles[t + 1] = inner;
                triangles[t + 2] = nextOuter;
                triangles[t + 3] = inner;
                triangles[t + 4] = nextInner;
                triangles[t + 5] = nextOuter;
            }

            mesh = new Mesh { name = "Mesh_SelectionRing", vertices = vertices, normals = normals, triangles = triangles };
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // ------------------------------------------------------------------
        // Interface (HUD)
        // ------------------------------------------------------------------

        /// <summary>
        /// Crée l'EventSystem (indispensable pour que les boutons réagissent) et le Canvas "TacticalHud" :
        /// numéro du tour en haut, soldat sélectionné en bas à gauche, boutons "Abri", "Vigilance", "Tirer" et "Fin de tour" en bas à droite,
        /// panneaux de visée et de vigilance en bas au centre.
        /// </summary>
        private static void CreateHud(TurnManager turnManager, UnitSelectionController selection, TargetingController targeting,
            OverwatchController overwatch, HunkerController hunker, ReloadController reload, GrenadeController grenade, GrenadeThrower grenadeThrower,
            ShotController shots, MissionController mission, EnemyTurnController enemyTurn, ReactionFireController reactionFire, SkillController skills, PassiveEffectsController passiveEffects, DeploymentController deployment,
            StabilizeController stabilize, MeleeController melee, CampaignSettings campaignSettings, InteractController interact,
            ExtractionController extraction, MissionMapBuilder mapBuilder)
        {
            // Le projet n'utilise que le nouvel Input System : il faut son module d'interface,
            // pas le StandaloneInputModule classique (qui provoquerait des erreurs).
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            Font font = Resources.GetBuiltinResource<Font>(BuiltinFontName);
            if (font == null)
            {
                throw new InvalidOperationException("Police intégrée introuvable : " + BuiltinFontName);
            }
            int uiLayer = LayerMask.NameToLayer("UI");

            var canvasObject = new GameObject("TacticalHud", typeof(RectTransform)) { layer = uiLayer };
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = HudReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // étape 127 : tout tient à l'écran, quel que soit son format
            canvasObject.AddComponent<GraphicRaycaster>();
            Transform root = canvasObject.transform;

            // Haut, au centre : numéro du tour
            RectTransform turnPanel = CreateUiPanel("TurnPanel", root, uiLayer, new Vector2(0.5f, 1f),
                new Vector2(0f, -HudMargin), new Vector2(260f, 64f), HudPanelColor);
            Text turnText = CreateUiText("TurnLabel", turnPanel, uiLayer, font, 36, FontStyle.Bold, TextAnchor.MiddleCenter, "TOUR 1");
            StretchInParent(turnText.rectTransform, Vector2.zero, Vector2.zero);

            // Bas, à gauche : soldat sélectionné
            RectTransform unitPanel = CreateUiPanel("UnitPanel", root, uiLayer, new Vector2(0f, 0f),
                new Vector2(HudMargin, HudMargin), new Vector2(480f, 150f), HudPanelColor);
            Text unitNameText = CreateUiText("UnitNameLabel", unitPanel, uiLayer, font, 32, FontStyle.Bold, TextAnchor.LowerLeft, "—");
            StretchInParent(unitNameText.rectTransform, new Vector2(22f, 92f), new Vector2(-22f, -10f));
            // Nom long suivi de la classe : le texte rétrécit au lieu de dépasser du panneau.
            unitNameText.horizontalOverflow = HorizontalWrapMode.Wrap;
            unitNameText.verticalOverflow = VerticalWrapMode.Truncate;
            unitNameText.resizeTextForBestFit = true;
            unitNameText.resizeTextMinSize = 16;
            unitNameText.resizeTextMaxSize = 32;
            Text actionPointsText = CreateUiText("ActionPointsLabel", unitPanel, uiLayer, font, 26, FontStyle.Normal, TextAnchor.UpperLeft, "Points d'action : —");
            StretchInParent(actionPointsText.rectTransform, new Vector2(22f, 50f), new Vector2(-22f, -64f));
            Text ammoText = CreateUiText("AmmoLabel", unitPanel, uiLayer, font, 26, FontStyle.Normal, TextAnchor.UpperLeft, "Munitions : —");
            StretchInParent(ammoText.rectTransform, new Vector2(22f, 10f), new Vector2(-22f, -104f));


            // Centre, sous le numéro du tour : bandeau "TOUR ENNEMI", caché hors de la phase ennemie
            RectTransform enemyBanner = CreateUiPanel("EnemyPhaseBanner", root, uiLayer, new Vector2(0.5f, 1f),
                new Vector2(0f, -HudMargin - 64f - 40f), new Vector2(560f, 84f), EnemyBannerColor);
            enemyBanner.GetComponent<Image>().raycastTarget = false; // simple message : il ne bloque pas les clics
            Text enemyBannerText = CreateUiText("Label", enemyBanner, uiLayer, font, 44, FontStyle.Bold, TextAnchor.MiddleCenter, "TOUR ENNEMI");
            StretchInParent(enemyBannerText.rectTransform, Vector2.zero, Vector2.zero);
            enemyBanner.gameObject.SetActive(false);

            // Sous le bandeau "TOUR ENNEMI" : annonce des tirs des gardes, cachée hors annonce
            RectTransform announcePanel = CreateUiPanel("EnemyActionPanel", root, uiLayer, new Vector2(0.5f, 1f),
                new Vector2(0f, -HudMargin - 64f - 40f - 84f - 12f), new Vector2(900f, 60f), HudPanelColor);
            announcePanel.GetComponent<Image>().raycastTarget = false;
            Text announceText = CreateUiText("Label", announcePanel, uiLayer, font, 30, FontStyle.Bold, TextAnchor.MiddleCenter, string.Empty);
            StretchInParent(announceText.rectTransform, Vector2.zero, Vector2.zero);
            announcePanel.gameObject.SetActive(false);

            // Bas, à droite : bouton "Fin de tour"
            const float endTurnButtonHeight = 96f;
            Button endTurnButton = CreateUiButton("EndTurnButton", root, uiLayer, font, new Vector2(1f, 0f),
                new Vector2(-HudMargin, HudMargin), new Vector2(300f, endTurnButtonHeight), EndTurnButtonColor,
                string.Empty, out Text endTurnText);
            SetKeyText(endTurnText, "FIN DE TOUR\n<size=20>({Tactical/EndTurn})</size>");
            // Même place, pendant le déploiement : « COMMENCER LA MISSION », et un panneau d'aide au-dessus.
            Button startMissionButton = CreateUiButton("StartMissionButton", root, uiLayer, font, new Vector2(1f, 0f),
                new Vector2(-HudMargin, HudMargin), new Vector2(300f, endTurnButtonHeight), StartMissionButtonColor,
                string.Empty, out Text startMissionText, 26);
            SetKeyText(startMissionText, "COMMENCER\nLA MISSION <size=20>({Tactical/EndTurn})</size>");
            const float deploymentHelpHeight = 150f;
            RectTransform deploymentHelp = CreateUiPanel("DeploymentHelpPanel", root, uiLayer, new Vector2(1f, 0f),
                new Vector2(-HudMargin, HudMargin + endTurnButtonHeight + 12f), new Vector2(520f, deploymentHelpHeight), HudPanelColor);
            Text deploymentTitle = CreateUiText("TitleLabel", deploymentHelp, uiLayer, font, 28, FontStyle.Bold, TextAnchor.UpperLeft, "DÉPLOIEMENT");
            StretchInParent(deploymentTitle.rectTransform, new Vector2(22f, deploymentHelpHeight - 50f), new Vector2(-22f, -12f));
            Text deploymentHint = CreateUiText("HintLabel", deploymentHelp, uiLayer, font, 20, FontStyle.Normal, TextAnchor.UpperLeft,
                string.Empty);
            SetKeyText(deploymentHint, "Clic sur un soldat, puis sur une case verte.\nClic droit sur un autre soldat : échange.\n{Tactical/UnitDetails} : détail du soldat.");
            deploymentHint.horizontalOverflow = HorizontalWrapMode.Wrap;
            StretchInParent(deploymentHint.rectTransform, new Vector2(22f, 10f), new Vector2(-22f, -52f));
            // Bas, au centre : les actions en ligne, dans l'ordre de leurs touches (1 à 5). Texte réduit en attendant des icônes.
            const float actionButtonHeight = 64f;
            const float actionButtonSpacing = 10f;
            Vector2 shortActionSize = new Vector2(120f, actionButtonHeight); // TIRER, ABRI
            Vector2 actionSize = new Vector2(150f, actionButtonHeight);
            Vector2 skillActionSize = new Vector2(220f, actionButtonHeight);
            Vector2 contextActionSize = new Vector2(300f, actionButtonHeight);
            // Rangée automatique : un bouton caché (ex. Recharger avec la lance Jaffa) ne laisse pas de trou, les autres se recentrent.
            RectTransform actionBar = CreateActionBar(root, uiLayer, actionButtonHeight, actionButtonSpacing);
            Button aimButton = CreateUiButton("AimButton", actionBar, uiLayer, font, new Vector2(0.5f, 0f),
                Vector2.zero, shortActionSize, AimButtonColor,
                "TIRER", out Text aimButtonText, ActionButtonFontSize);
            Button overwatchButton = CreateUiButton("OverwatchButton", actionBar, uiLayer, font, new Vector2(0.5f, 0f),
                Vector2.zero, actionSize, OverwatchButtonColor,
                "VIGILANCE", out Text overwatchButtonText, ActionButtonFontSize);
            Button hunkerButton = CreateUiButton("HunkerButton", actionBar, uiLayer, font, new Vector2(0.5f, 0f),
                Vector2.zero, shortActionSize, HunkerButtonColor,
                string.Empty, out Text hunkerButtonText, ActionButtonFontSize);
            SetKeyText(hunkerButtonText, "ABRI\n<size=16>({Tactical/HunkerDown})</size>");
            Button reloadButton = CreateUiButton("ReloadButton", actionBar, uiLayer, font, new Vector2(0.5f, 0f),
                Vector2.zero, actionSize, ReloadButtonColor,
                string.Empty, out Text reloadButtonText, ActionButtonFontSize);
            SetKeyText(reloadButtonText, "RECHARGER\n<size=16>({Tactical/Reload})</size>");
            Button grenadeButton = CreateUiButton("GrenadeButton", actionBar, uiLayer, font, new Vector2(0.5f, 0f),
                Vector2.zero, actionSize, GrenadeButtonColor,
                GrenadeHud.FormatButtonLabel(1), out Text grenadeButtonText, ActionButtonFontSize);
            // Compétence de la classe (touche 6), à la fin de la ligne : plus large, son nom est plus long.
            Button skillButton = CreateUiButton("SkillButton", actionBar, uiLayer, font, new Vector2(0.5f, 0f),
                Vector2.zero, skillActionSize, SkillButtonColor,
                SkillHud.FormatButtonLabel("Compétence", -1, 0), out Text skillButtonText, ActionButtonFontSize - 2);
            // Compétence de la spécialisation (touche 8, étape 37) : visible seulement si le soldat en a une.
            Button specialSkillButton = CreateUiButton("SpecialSkillButton", actionBar, uiLayer, font, new Vector2(0.5f, 0f),
                Vector2.zero, skillActionSize, SkillButtonColor,
                SkillHud.FormatButtonLabel("Spécialisation", -1, 0, "8"), out Text specialSkillButtonText, ActionButtonFontSize - 2);
            specialSkillButton.gameObject.SetActive(false);
            // Actions du moment, empilées au-dessus de FIN DE TOUR : elles n'apparaissent que si elles sont possibles.
            RectTransform contextBar = CreateContextBar(root, uiLayer, HudMargin + endTurnButtonHeight + 12f, contextActionSize.x, actionButtonSpacing);
            // Stabiliser (touche 7, étape 33) : visible seulement quand un soldat est à terre.
            Button stabilizeButton = CreateUiButton("StabilizeButton", contextBar, uiLayer, font, new Vector2(0.5f, 0f),
                Vector2.zero, contextActionSize, StabilizeButtonColor,
                string.Empty, out Text stabilizeButtonText, ActionButtonFontSize - 2);
            SetKeyText(stabilizeButtonText, "STABILISER\n<size=16>({Tactical/Stabilize})</size>");
            stabilizeButton.gameObject.SetActive(false);
            // Corps à corps (touche 9, étape 38) : visible seulement quand un ennemi visible est à portée de coup.
            Button meleeButton = CreateUiButton("MeleeButton", contextBar, uiLayer, font, new Vector2(0.5f, 0f),
                Vector2.zero, contextActionSize, MeleeButtonColor,
                string.Empty, out Text meleeButtonText, ActionButtonFontSize - 2);
            SetKeyText(meleeButtonText, "CORPS À CORPS\n<size=16>({Tactical/Melee})</size>");
            meleeButton.gameObject.SetActive(false);
            // Interagir (touche 0, étape 40d) : visible seulement à côté d'un objectif, du DHD ou devant la porte ouverte.
            Button interactButton = CreateUiButton("InteractButton", contextBar, uiLayer, font, new Vector2(0.5f, 0f),
                Vector2.zero, contextActionSize, InteractButtonColor,
                InteractHud.FormatLabel("INTERAGIR"), out Text interactButtonText, ActionButtonFontSize - 2);
            interactButton.gameObject.SetActive(false);
            // Ciblage rapide : rangée d'icônes de cibles juste au-dessus de la ligne d'actions (visible pendant la visée).
            const float targetIconsBottom = HudMargin + actionButtonHeight + 10f;
            TargetIcon targetIconTemplate = CreateTargetIconsTemplate(root, uiLayer, font, targetIconsBottom, out float targetIconsHeight);
            // Les panneaux d'aide (visée, vigilance, grenade, compétence) s'affichent au-dessus de la rangée d'icônes.
            float helpPanelBottom = targetIconsBottom + targetIconsHeight + 8f;

            // Bas, au centre : panneau de visée, caché hors du mode visée
            const float panelHeight = 300f; // assez haut pour le détail complet (abri, flanc, critique)
            RectTransform aimPanel = CreateUiPanel("TargetingPanel", root, uiLayer, new Vector2(0.5f, 0f),
                new Vector2(0f, helpPanelBottom), new Vector2(580f, panelHeight), HudPanelColor);
            Text aimTitle = CreateUiText("TitleLabel", aimPanel, uiLayer, font, 30, FontStyle.Bold, TextAnchor.UpperLeft, "VISÉE");
            StretchInParent(aimTitle.rectTransform, new Vector2(22f, panelHeight - 56f), new Vector2(-170f, -14f));
            Text hitChance = CreateUiText("HitChanceLabel", aimPanel, uiLayer, font, 54, FontStyle.Bold, TextAnchor.UpperRight, string.Empty);
            hitChance.color = HitChanceTextColor;
            StretchInParent(hitChance.rectTransform, new Vector2(380f, panelHeight - 76f), new Vector2(-22f, -8f));
            Text aimDetails = CreateUiText("DetailsLabel", aimPanel, uiLayer, font, 24, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            StretchInParent(aimDetails.rectTransform, new Vector2(22f, 46f), new Vector2(-22f, -66f));
            Text aimHint = CreateUiText("HintLabel", aimPanel, uiLayer, font, 19, FontStyle.Normal, TextAnchor.MiddleLeft, string.Empty);
            aimHint.color = HintTextColor;
            StretchInParent(aimHint.rectTransform, new Vector2(22f, 8f), new Vector2(-22f, -(panelHeight - 40f)));
            aimPanel.gameObject.SetActive(false);

            // Bas, au centre (même place que le panneau de visée) : aide pendant le choix de la vigilance
            const float overwatchPanelHeight = 190f;
            RectTransform overwatchPanel = CreateUiPanel("OverwatchPanel", root, uiLayer, new Vector2(0.5f, 0f),
                new Vector2(0f, helpPanelBottom), new Vector2(580f, overwatchPanelHeight), HudPanelColor);
            Text overwatchTitle = CreateUiText("TitleLabel", overwatchPanel, uiLayer, font, 30, FontStyle.Bold, TextAnchor.UpperLeft, "VIGILANCE");
            StretchInParent(overwatchTitle.rectTransform, new Vector2(22f, overwatchPanelHeight - 56f), new Vector2(-22f, -14f));
            Text overwatchDetails = CreateUiText("DetailsLabel", overwatchPanel, uiLayer, font, 24, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            StretchInParent(overwatchDetails.rectTransform, new Vector2(22f, 46f), new Vector2(-22f, -66f));
            Text overwatchHint = CreateUiText("HintLabel", overwatchPanel, uiLayer, font, 19, FontStyle.Normal, TextAnchor.MiddleLeft, string.Empty);
            overwatchHint.color = HintTextColor;
            StretchInParent(overwatchHint.rectTransform, new Vector2(22f, 8f), new Vector2(-22f, -(overwatchPanelHeight - 40f)));
            overwatchPanel.gameObject.SetActive(false);

            // Bas, au centre (même place) : aide pendant la visée de la grenade
            const float grenadePanelHeight = 210f;
            RectTransform grenadePanel = CreateUiPanel("GrenadePanel", root, uiLayer, new Vector2(0.5f, 0f),
                new Vector2(0f, helpPanelBottom), new Vector2(580f, grenadePanelHeight), HudPanelColor);
            Text grenadeTitle = CreateUiText("TitleLabel", grenadePanel, uiLayer, font, 30, FontStyle.Bold, TextAnchor.UpperLeft, "GRENADE");
            StretchInParent(grenadeTitle.rectTransform, new Vector2(22f, grenadePanelHeight - 56f), new Vector2(-22f, -14f));
            Text grenadeDetails = CreateUiText("DetailsLabel", grenadePanel, uiLayer, font, 24, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            StretchInParent(grenadeDetails.rectTransform, new Vector2(22f, 46f), new Vector2(-22f, -66f));
            Text grenadeHint = CreateUiText("HintLabel", grenadePanel, uiLayer, font, 19, FontStyle.Normal, TextAnchor.MiddleLeft, string.Empty);
            grenadeHint.color = HintTextColor;
            StretchInParent(grenadeHint.rectTransform, new Vector2(22f, 8f), new Vector2(-22f, -(grenadePanelHeight - 40f)));
            grenadePanel.gameObject.SetActive(false);

            // Bas, au centre (même place) : aide pendant l'Assaut éclair et le choix d'un allié
            const float skillPanelHeight = 250f;
            RectTransform skillPanel = CreateUiPanel("SkillPanel", root, uiLayer, new Vector2(0.5f, 0f),
                new Vector2(0f, helpPanelBottom), new Vector2(620f, skillPanelHeight), HudPanelColor);
            Text skillTitle = CreateUiText("TitleLabel", skillPanel, uiLayer, font, 30, FontStyle.Bold, TextAnchor.UpperLeft, "COMPÉTENCE");
            StretchInParent(skillTitle.rectTransform, new Vector2(22f, skillPanelHeight - 56f), new Vector2(-22f, -14f));
            Text skillDetails = CreateUiText("DetailsLabel", skillPanel, uiLayer, font, 22, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            skillDetails.horizontalOverflow = HorizontalWrapMode.Wrap;
            StretchInParent(skillDetails.rectTransform, new Vector2(22f, 46f), new Vector2(-22f, -66f));
            Text skillHint = CreateUiText("HintLabel", skillPanel, uiLayer, font, 19, FontStyle.Normal, TextAnchor.MiddleLeft, string.Empty);
            skillHint.color = HintTextColor;
            StretchInParent(skillHint.rectTransform, new Vector2(22f, 8f), new Vector2(-22f, -(skillPanelHeight - 40f)));
            skillPanel.gameObject.SetActive(false);

            // Textes flottants des tirs (« −4 », « Raté ») : modèle désactivé, copié à chaque tir.
            Text floatingTemplate = CreateUiText("FloatingTextTemplate", root, uiLayer, font, 40, FontStyle.Bold, TextAnchor.MiddleCenter, string.Empty);
            floatingTemplate.rectTransform.sizeDelta = new Vector2(200f, 60f);
            var outline = floatingTemplate.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(2f, -2f);
            floatingTemplate.gameObject.SetActive(false);

            // Soldats à terre (étape 33) : « À TERRE » et les tours restants au-dessus du corps, anneau rouge sur sa case.
            Text downedTemplate = CreateUiText("DownedLabelTemplate", root, uiLayer, font, 30, FontStyle.Bold, TextAnchor.MiddleCenter, string.Empty);
            downedTemplate.rectTransform.sizeDelta = new Vector2(220f, 80f);
            downedTemplate.lineSpacing = 0.9f;
            var downedOutline = downedTemplate.gameObject.AddComponent<Outline>();
            downedOutline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            downedOutline.effectDistance = new Vector2(2f, -2f);
            downedTemplate.gameObject.SetActive(false);
            // Repères de l'objectif (doré) et de la sortie (bleu), étape 40d.
            Text objectiveMarker = CreateObjectiveMarker("ObjectiveMarker", root, uiLayer, font, ObjectiveMarkerColor);
            Text exitMarker = CreateObjectiveMarker("ExitMarker", root, uiLayer, font, ExitMarkerColor);
            // Haut, à droite, sous le bouton MENU : panneau OBJECTIF (type de mission, consigne, tours restants, porte).
            RectTransform objectivePanel = CreateUiPanel("ObjectivePanel", root, uiLayer, new Vector2(1f, 1f),
                new Vector2(-HudMargin, -HudMargin - 52f - 10f - 48f - 12f), new Vector2(430f, 206f), HudPanelColor); // 206 : place pour l'alerte des anneaux
            objectivePanel.GetComponent<Image>().raycastTarget = false;
            Text objectiveTitle = CreateUiText("TitleLabel", objectivePanel, uiLayer, font, 26, FontStyle.Bold, TextAnchor.UpperLeft, "OBJECTIF");
            objectiveTitle.color = ObjectiveMarkerColor;
            StretchInParent(objectiveTitle.rectTransform, new Vector2(18f, 0f), new Vector2(-18f, -12f));
            Text objectiveBody = CreateUiText("BodyLabel", objectivePanel, uiLayer, font, 21, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            objectiveBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            StretchInParent(objectiveBody.rectTransform, new Vector2(18f, 8f), new Vector2(-18f, -48f));
            // Conseils (étape 60) : sous le panneau OBJECTIF.
            TipHud tips = TipsBuilder.BuildMissionCard(root, uiLayer, font, new Vector2(-HudMargin, -HudMargin - 52f - 10f - 48f - 12f - 206f - 12f));
            canvasObject.AddComponent<MissionTips>().Configure(tips);
            Material downedRingMaterial = GetOrCreateMaterial("M_HealthBar", FindShaderOrThrow("Universal Render Pipeline/Unlit"), Color.white);

            // Haut, à gauche : colonne de la liste des personnages (avant l'écran de fin, qui doit rester par-dessus).
            SquadListTile squadTileTemplate = CreateSquadListTemplate(root, uiLayer, font);

            // Pendant la réaction des gardes à une alerte : écran invisible qui bloque tous les clics.
            var interruptionBlocker = new GameObject("InterruptionBlocker", typeof(RectTransform)) { layer = uiLayer };
            var interruptionRect = (RectTransform)interruptionBlocker.transform;
            interruptionRect.SetParent(root, false);
            StretchInParent(interruptionRect, Vector2.zero, Vector2.zero);
            interruptionBlocker.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            interruptionBlocker.SetActive(false);

            // Fenêtre de détail (F1) : voile plein écran et fenêtre centrée, par-dessus le reste de l'interface (sauf l'écran de fin).
            GameObject detailsRoot = CreateUnitDetailsWindow(root, uiLayer, font, out Text detailsTitle, out Text detailsLeft, out Text detailsRight);

            // Écran de fin de mission : voile sombre sur tout l'écran (il bloque les clics vers le jeu), caché au départ.
            // Créé en dernier pour s'afficher par-dessus le reste de l'interface.
            var resultPanel = new GameObject("MissionResultPanel", typeof(RectTransform)) { layer = uiLayer };
            var resultRect = (RectTransform)resultPanel.transform;
            resultRect.SetParent(root, false);
            StretchInParent(resultRect, Vector2.zero, Vector2.zero);
            resultPanel.AddComponent<Image>().color = MissionResultOverlayColor;
            Text resultTitle = CreateUiText("TitleLabel", resultRect, uiLayer, font, 110, FontStyle.Bold, TextAnchor.MiddleCenter, "VICTOIRE");
            resultTitle.rectTransform.anchoredPosition = new Vector2(0f, 120f);
            Text resultSubtitle = CreateUiText("SubtitleLabel", resultRect, uiLayer, font, 34, FontStyle.Normal, TextAnchor.MiddleCenter, string.Empty);
            resultSubtitle.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            Button restartButton = CreateUiButton("RestartButton", resultRect, uiLayer, font, new Vector2(0.5f, 0.5f),
                new Vector2(0f, -110f), new Vector2(360f, 90f), EndTurnButtonColor, "RECOMMENCER", out _);
            // En campagne, ce bouton remplace « Recommencer » (même place).
            Button returnToBaseButton = CreateUiButton("ReturnToBaseButton", resultRect, uiLayer, font, new Vector2(0.5f, 0.5f),
                new Vector2(0f, -110f), new Vector2(420f, 90f), EndTurnButtonColor, "RETOUR À LA BASE", out _);
            returnToBaseButton.gameObject.SetActive(false);
            resultPanel.SetActive(false);

            canvasObject.AddComponent<TacticalHud>().Configure(turnManager, selection, turnText, unitNameText, actionPointsText, endTurnButton, enemyBanner.gameObject, ammoText);
            canvasObject.AddComponent<TargetingHud>().Configure(targeting, aimPanel.gameObject, aimTitle, hitChance, aimDetails, aimHint, aimButton, aimButtonText);
            canvasObject.AddComponent<TargetIconsHud>().Configure(targeting, targetIconTemplate);
            canvasObject.AddComponent<HunkerHud>().Configure(hunker, hunkerButton);
            canvasObject.AddComponent<ReloadHud>().Configure(reload, reloadButton);
            canvasObject.AddComponent<StabilizeHud>().Configure(stabilize, stabilizeButton);
            canvasObject.AddComponent<MeleeHud>().Configure(melee, meleeButton);
            canvasObject.AddComponent<InteractHud>().Configure(interact, interactButton, interactButtonText);
            canvasObject.AddComponent<ObjectiveHud>().Configure(mapBuilder, mission, extraction, turnManager, objectiveTitle, objectiveBody,
                objectiveMarker, exitMarker);
            canvasObject.AddComponent<GrenadeHud>().Configure(grenade, grenadePanel.gameObject, grenadeTitle, grenadeDetails, grenadeHint,
                grenadeButton, grenadeButtonText);
            canvasObject.AddComponent<OverwatchHud>().Configure(overwatch, overwatchPanel.gameObject, overwatchTitle, overwatchDetails, overwatchHint,
                overwatchButton, overwatchButtonText);
            canvasObject.AddComponent<DownedMarkersView>().Configure(downedTemplate, downedRingMaterial);
            canvasObject.AddComponent<FloatingTextView>().Configure(shots, floatingTemplate, grenadeThrower, skills, passiveEffects);
            SkillHud skillHud = canvasObject.AddComponent<SkillHud>();
            skillHud.Configure(skills, skillPanel.gameObject, skillTitle, skillDetails, skillHint, skillButton, skillButtonText);
            skillHud.ConfigureSpecial(specialSkillButton, specialSkillButtonText);
            canvasObject.AddComponent<UnitDetailsHud>().Configure(selection, targeting, selection.GetComponent<EnemyInspectionController>(), turnManager,
                selection.GetComponent<SquadVision>(), GetOrCreateOverwatchSettings(), detailsRoot, detailsTitle, detailsLeft, detailsRight);
            // Haut, à gauche : liste des personnages (une vignette par soldat, portrait plus tard).
            canvasObject.AddComponent<SquadListHud>().Configure(selection, squadTileTemplate);
            canvasObject.AddComponent<DeploymentHud>().Configure(deployment, turnManager, startMissionButton, endTurnButton.gameObject,
                actionBar.gameObject, deploymentHelp.gameObject, deploymentHint, UnityEngine.Object.FindAnyObjectByType<EnemyGhostView>());

            // Haut, à droite : vitesse du jeu (×1, ×2, ×4).
            var gameSpeed = new GameObject("GameSpeed").AddComponent<GameSpeedController>();
            const float speedButtonSize = 64f;
            const float speedButtonSpacing = 8f;
            var speedButtons = new Button[GameSpeedRules.Speeds.Length];
            for (int i = 0; i < speedButtons.Length; i++)
            {
                int fromRight = speedButtons.Length - 1 - i;
                speedButtons[i] = CreateUiButton("SpeedButton_x" + Mathf.RoundToInt(GameSpeedRules.Speeds[i]), root, uiLayer, font, new Vector2(1f, 1f),
                    new Vector2(-HudMargin - fromRight * (speedButtonSize + speedButtonSpacing), -HudMargin), new Vector2(speedButtonSize, 52f),
                    SpeedButtonColor, GameSpeedHud.FormatSpeedLabel(GameSpeedRules.Speeds[i]), out _, 26);
            }
            Text speedTitle = CreateUiText("SpeedLabel", root, uiLayer, font, 22, FontStyle.Bold, TextAnchor.MiddleRight, "VITESSE");
            speedTitle.rectTransform.anchorMin = speedTitle.rectTransform.anchorMax = speedTitle.rectTransform.pivot = new Vector2(1f, 1f);
            speedTitle.rectTransform.anchoredPosition = new Vector2(-HudMargin - speedButtons.Length * (speedButtonSize + speedButtonSpacing) - 4f, -HudMargin);
            speedTitle.rectTransform.sizeDelta = new Vector2(140f, 52f);
            canvasObject.AddComponent<GameSpeedHud>().Configure(gameSpeed, speedButtons, SpeedButtonColor, SpeedButtonSelectedColor);
            canvasObject.AddComponent<MissionResultView>().Configure(mission, turnManager, resultPanel, resultTitle, resultSubtitle, restartButton, returnToBaseButton);
            canvasObject.AddComponent<EnemyActionAnnouncer>().Configure(enemyTurn, turnManager, announcePanel.gameObject, announceText, reactionFire,
                enemyTurn.GetComponent<EnemyAlertReaction>());
            canvasObject.AddComponent<InterruptionBlocker>().Configure(enemyTurn.GetComponent<EnemyAlertReaction>(), interruptionBlocker);

            // Haut, à droite, sous la vitesse : menu pause (étape 36), aussi ouvert par Échap. Combat figé pendant le menu.
            Button menuButton = CreateUiButton("MenuButton", root, uiLayer, font, new Vector2(1f, 1f), new Vector2(-HudMargin, -HudMargin - 52f - 10f),
                new Vector2(240f, 48f), SpeedButtonColor, "MENU (Échap)", out _, 22);
            SaveLoadPanel saveLoad = SaveMenusBuilder.BuildSaveLoadPanel(root, uiLayer, font, campaignSettings);
            OptionsPanel options = OptionsMenuBuilder.Build(root, uiLayer, font);
            SaveMenusBuilder.BuildPauseMenu(root, uiLayer, font, campaignSettings, saveLoad, options, menuButton, null, true, true);
        }

        /// <summary>Bouton : panneau coloré cliquable avec un texte centré (texte enrichi accepté, ex. &lt;size=20&gt;).</summary>
        /// <summary>
        /// Rangée des boutons d'action, en bas au centre. Les boutons y sont placés côte à côte dans l'ordre de création
        /// (HorizontalLayoutGroup) ; un bouton caché est ignoré, la rangée reste centrée.
        /// </summary>
        /// <summary>
        /// Colonne de la liste des personnages (en haut à gauche, rangée automatique) et son modèle de vignette désactivé :
        /// fond neutre, portrait (vide pour l'instant), initiale, contour lumineux de sélection, voile « ÉLIMINÉ ».
        /// </summary>
        private static SquadListTile CreateSquadListTemplate(Transform parent, int layer, Font font)
        {
            const float tileSize = 96f;
            var column = new GameObject("SquadList", typeof(RectTransform)) { layer = layer };
            var columnRect = (RectTransform)column.transform;
            columnRect.SetParent(parent, false);
            columnRect.anchorMin = new Vector2(0f, 1f);
            columnRect.anchorMax = new Vector2(0f, 1f);
            columnRect.pivot = new Vector2(0f, 1f);
            columnRect.anchoredPosition = new Vector2(HudMargin, -HudMargin);
            columnRect.sizeDelta = new Vector2(tileSize, 0f);
            var layout = column.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.spacing = 10f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            column.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Button tileButton = CreateUiButton("SquadTileTemplate", columnRect, layer, font, new Vector2(0f, 1f), Vector2.zero,
                new Vector2(tileSize, tileSize), SquadTileColor, "?", out Text initial, 48);
            var portrait = new GameObject("Portrait", typeof(RectTransform)) { layer = layer };
            var portraitRect = (RectTransform)portrait.transform;
            portraitRect.SetParent(tileButton.transform, false);
            portraitRect.SetSiblingIndex(0); // sous l'initiale
            StretchInParent(portraitRect, new Vector2(6f, 6f), new Vector2(-6f, -6f));
            var portraitImage = portrait.AddComponent<Image>();
            portraitImage.preserveAspect = true;
            portraitImage.raycastTarget = false;
            portraitImage.enabled = false;

            var outline = tileButton.gameObject.AddComponent<Outline>();
            outline.effectColor = SquadTileSelectedColor;
            outline.effectDistance = new Vector2(4f, -4f);
            outline.enabled = false;

            // Insigne de grade (étape 34), en haut à droite, sous le voile « ÉLIMINÉ ».
            var insignia = new GameObject("RankInsignia", typeof(RectTransform)) { layer = layer };
            var insigniaRect = (RectTransform)insignia.transform;
            insigniaRect.SetParent(tileButton.transform, false);
            insigniaRect.anchorMin = insigniaRect.anchorMax = insigniaRect.pivot = new Vector2(1f, 1f);
            insigniaRect.anchoredPosition = new Vector2(-5f, -5f);
            insigniaRect.sizeDelta = new Vector2(30f, 30f);
            var rankInsignia = insignia.AddComponent<RankInsignia>();
            rankInsignia.raycastTarget = false;
            rankInsignia.SetRank(0, false);

            var eliminated = new GameObject("EliminatedOverlay", typeof(RectTransform)) { layer = layer };
            var eliminatedRect = (RectTransform)eliminated.transform;
            eliminatedRect.SetParent(tileButton.transform, false);
            StretchInParent(eliminatedRect, Vector2.zero, Vector2.zero);
            var veil = eliminated.AddComponent<Image>();
            veil.color = new Color(0.08f, 0.08f, 0.08f, 0.75f);
            veil.raycastTarget = false;
            Text eliminatedText = CreateUiText("Label", eliminatedRect, layer, font, 15, FontStyle.Bold, TextAnchor.MiddleCenter, "ÉLIMINÉ");
            StretchInParent(eliminatedText.rectTransform, Vector2.zero, Vector2.zero);
            eliminatedText.color = new Color(0.85f, 0.3f, 0.25f);
            eliminated.SetActive(false);

            var tile = tileButton.gameObject.AddComponent<SquadListTile>();
            tile.Configure(portraitImage, initial, outline, eliminated, rankInsignia);
            tileButton.gameObject.SetActive(false);
            return tile;
        }

        /// <summary>
        /// Rangée du ciblage rapide (en bas au centre, juste au-dessus des boutons d'action, rangée automatique) et son
        /// modèle d'icône désactivé : carré cliquable avec la lettre du garde, chance de toucher en dessous, contour de la
        /// cible choisie. La rangée n'a pas d'image : entre les icônes, les clics vont au jeu.
        /// </summary>
        private static TargetIcon CreateTargetIconsTemplate(Transform parent, int layer, Font font, float bottom, out float rowHeight)
        {
            const float iconSize = 64f;
            const float chanceHeight = 28f;
            const float tileWidth = 84f;
            rowHeight = iconSize + chanceHeight;

            var row = new GameObject("TargetIcons", typeof(RectTransform)) { layer = layer };
            var rowRect = (RectTransform)row.transform;
            rowRect.SetParent(parent, false);
            rowRect.anchorMin = new Vector2(0f, 0f);
            rowRect.anchorMax = new Vector2(1f, 0f);
            rowRect.pivot = new Vector2(0.5f, 0f);
            rowRect.anchoredPosition = new Vector2(0f, bottom);
            rowRect.sizeDelta = new Vector2(0f, rowHeight);
            var layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 10f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var tile = new GameObject("TargetIconTemplate", typeof(RectTransform)) { layer = layer };
            var tileRect = (RectTransform)tile.transform;
            tileRect.SetParent(rowRect, false);
            tileRect.sizeDelta = new Vector2(tileWidth, rowHeight);

            // En haut : le carré cliquable avec la lettre du garde.
            Button iconButton = CreateUiButton("Icon", tileRect, layer, font, new Vector2(0.5f, 1f), Vector2.zero,
                new Vector2(iconSize, iconSize), TargetIconColor, "?", out Text letter, 36);
            var outline = iconButton.gameObject.AddComponent<Outline>();
            outline.effectColor = TargetIconSelectedColor;
            outline.effectDistance = new Vector2(4f, -4f);
            outline.enabled = false;

            // En dessous : la chance de toucher.
            Text chance = CreateUiText("HitChanceLabel", tileRect, layer, font, 22, FontStyle.Bold, TextAnchor.MiddleCenter, "0 %");
            chance.color = HitChanceTextColor;
            chance.raycastTarget = false;
            StretchInParent(chance.rectTransform, Vector2.zero, new Vector2(0f, -iconSize));
            var chanceOutline = chance.gameObject.AddComponent<Outline>();
            chanceOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            chanceOutline.effectDistance = new Vector2(1.5f, -1.5f);

            var icon = tile.AddComponent<TargetIcon>();
            icon.Configure(iconButton, letter, chance, outline);
            tile.SetActive(false);
            return icon;
        }

        /// <summary>
        /// Fenêtre de détail (F1), cachée au départ : voile plein écran (il bloque les clics vers le jeu) et fenêtre au centre,
        /// avec un titre, deux colonnes de texte (état et caractéristiques ; armes, compétence, passif, effets) et l'aide des touches.
        /// </summary>
        private static GameObject CreateUnitDetailsWindow(Transform parent, int layer, Font font, out Text title, out Text leftColumn, out Text rightColumn)
        {
            var veil = new GameObject("UnitDetailsWindow", typeof(RectTransform)) { layer = layer };
            var veilRect = (RectTransform)veil.transform;
            veilRect.SetParent(parent, false);
            StretchInParent(veilRect, Vector2.zero, Vector2.zero);
            veil.AddComponent<Image>().color = DetailsVeilColor;

            const float width = 1240f;
            const float height = 700f;
            const float padding = 32f;
            RectTransform window = CreateUiPanel("Window", veilRect, layer, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(width, height), DetailsWindowColor);

            title = CreateUiText("TitleLabel", window, layer, font, 36, FontStyle.Bold, TextAnchor.UpperLeft, "SOLDAT");
            StretchInParent(title.rectTransform, new Vector2(padding, height - 72f), new Vector2(-padding, -24f));

            const float columnTop = 92f;   // sous le titre
            const float columnBottom = 56f; // au-dessus de l'aide
            float columnWidth = (width - padding * 3f) * 0.5f;
            leftColumn = CreateUiText("LeftColumnLabel", window, layer, font, 23, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            leftColumn.horizontalOverflow = HorizontalWrapMode.Wrap;
            leftColumn.verticalOverflow = VerticalWrapMode.Truncate;
            StretchInParent(leftColumn.rectTransform, new Vector2(padding, columnBottom), new Vector2(-(padding * 2f + columnWidth), -columnTop));
            rightColumn = CreateUiText("RightColumnLabel", window, layer, font, 23, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            rightColumn.horizontalOverflow = HorizontalWrapMode.Wrap;
            rightColumn.verticalOverflow = VerticalWrapMode.Truncate;
            StretchInParent(rightColumn.rectTransform, new Vector2(padding * 2f + columnWidth, columnBottom), new Vector2(-padding, -columnTop));

            Text hint = CreateUiText("HintLabel", window, layer, font, 20, FontStyle.Normal, TextAnchor.MiddleLeft,
                string.Empty);
            SetKeyText(hint, "{Tactical/NextUnit} : soldat suivant      {Tactical/UnitDetails} ou Échap : fermer");
            hint.color = HintTextColor;
            StretchInParent(hint.rectTransform, new Vector2(padding, 14f), new Vector2(-padding, -(height - 48f)));

            veil.SetActive(false);
            return veil;
        }


        private static RectTransform CreateActionBar(Transform parent, int layer, float height, float spacing)
        {
            var bar = new GameObject("ActionBar", typeof(RectTransform)) { layer = layer };
            var rect = (RectTransform)bar.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(50f, HudMargin); // décalée : le panneau du soldat est plus large que FIN DE TOUR
            rect.sizeDelta = new Vector2(0f, height);

            var layout = bar.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = spacing;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            return rect;
        }

        /// <summary>Pile de boutons en bas à droite, qui grandit vers le haut ; un bouton caché ne laisse pas de trou.</summary>
        private static RectTransform CreateContextBar(Transform parent, int layer, float bottom, float width, float spacing)
        {
            var bar = new GameObject("ContextActionBar", typeof(RectTransform)) { layer = layer };
            var rect = (RectTransform)bar.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-HudMargin, bottom);
            rect.sizeDelta = new Vector2(width, 240f);

            var layout = bar.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.LowerRight;
            layout.spacing = spacing;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            return rect;
        }

        internal static Button CreateUiButton(string objectName, Transform parent, int layer, Font font, Vector2 anchor, Vector2 position,
            Vector2 size, Color color, string label, out Text labelText, int fontSize = 30)
        {
            RectTransform rect = CreateUiPanel(objectName, parent, layer, anchor, position, size, color);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f); // teinte multipliée : plus clair au survol
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f);
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.6f);
            button.colors = colors;
            // Pas de navigation au clavier entre éléments : les touches sont gérées par les actions du jeu.
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            labelText = CreateUiText("Label", rect, layer, font, fontSize, FontStyle.Bold, TextAnchor.MiddleCenter, label);
            StretchInParent(labelText.rectTransform, Vector2.zero, Vector2.zero);
            return button;
        }

        /// <summary>
        /// Panneau rectangulaire de couleur unie. L'ancre et le pivot sont au même coin (ou bord) de l'écran :
        /// la position est alors simplement le décalage depuis ce coin.
        /// </summary>
        internal static RectTransform CreateUiPanel(string objectName, Transform parent, int layer, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var panel = new GameObject(objectName, typeof(RectTransform)) { layer = layer };
            var rect = (RectTransform)panel.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            panel.AddComponent<Image>().color = color; // l'image capte aussi les clics : ils ne traversent pas vers le jeu
            return rect;
        }

        internal static Text CreateUiText(string objectName, Transform parent, int layer, Font font, int fontSize, FontStyle style, TextAnchor alignment, string content)
        {
            var textObject = new GameObject(objectName, typeof(RectTransform)) { layer = layer };
            textObject.transform.SetParent(parent, false);

            var text = textObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.alignment = alignment;
            text.color = HudTextColor;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false; // le panneau parent capte déjà les clics
            text.text = content;
            return text;
        }

        /// <summary>Texte qui cite des touches (« ({Tactical/Reload}) ») : il suivra celles choisies par le joueur (étape 62).</summary>
        internal static void SetKeyText(Text text, string format)
        {
            text.gameObject.AddComponent<KeyLabel>().Configure(format);
        }

        /// <summary>Étire l'élément sur tout son parent, avec des marges (offsetMin : gauche/bas, offsetMax : droite/haut).</summary>
        internal static void StretchInParent(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        // ------------------------------------------------------------------
        // Build settings
        // ------------------------------------------------------------------

        internal static void AddSceneToBuildSettings(string scenePath)
        {
            // Une scène régénérée reçoit un nouvel identifiant (GUID). Unity ne détecte pas le changement
            // si on remplace l'entrée par une autre au même chemin : on la retire d'abord, puis on
            // la rajoute à sa place avec son identifiant explicite.
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int index = scenes.FindIndex(buildScene => buildScene.path == scenePath);
            if (index >= 0)
            {
                scenes.RemoveAt(index);
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            else
            {
                index = scenes.Count;
            }

            var sceneGuid = new GUID(AssetDatabase.AssetPathToGUID(scenePath));
            scenes.Insert(index, new EditorBuildSettingsScene(sceneGuid, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void ExitIfBatchMode(int exitCode)
        {
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(exitCode);
            }
        }
    }
}
