using System;
using System.Collections.Generic;
using System.IO;
using DoorToHeaven.Audio;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Outil d'éditeur : construit les scènes de la campagne (menu principal et base en 3D isométrique)
    /// et le fichier de réglages de campagne. Une scène existante n'est jamais écrasée.
    /// Lancement : Unity.exe -batchmode -quit -projectPath . -executeMethod DoorToHeaven.EditorTools.CampaignScenesBuilder.Build
    /// (après CombatTestSceneBuilder, qui crée les classes de soldats).
    /// </summary>
    public static class CampaignScenesBuilder
    {
        private const string LogPrefix = "[CampaignScenesBuilder] ";
        private const string MainMenuScenePath = "Assets/Scenes/MainMenu/MainMenu.unity";
        private const string BaseScenePath = "Assets/Scenes/Base/Base.unity";
        private const string SettingsFolder = "Assets/Data/Campaign";
        private const string SettingsPath = SettingsFolder + "/CampaignSettings.asset";
        private const string ClassesFolder = "Assets/Data/Classes";

        private static readonly Color BackgroundColor = new Color(0.05f, 0.07f, 0.09f);
        private static readonly Color OverlayColor = new Color(0.02f, 0.03f, 0.04f, 0.97f);
        private static readonly Color MenuButtonColor = new Color(0.12f, 0.30f, 0.42f, 0.95f);
        private static readonly Color SecondaryButtonColor = new Color(0.22f, 0.24f, 0.27f, 0.95f);
        private static readonly Color DemolishButtonColor = new Color(0.45f, 0.14f, 0.10f, 0.95f);
        private static readonly Color PromotionButtonColor = new Color(0.55f, 0.40f, 0.10f, 0.95f);
        // Violet : réservé aux outils de test provisoires, pour les distinguer des vrais boutons du jeu.
        private static readonly Color DebugButtonColor = new Color(0.38f, 0.18f, 0.48f, 0.95f);
        private static readonly Color ActiveSpeedColor = new Color(0.85f, 0.62f, 0.18f, 0.95f);

        /// <summary>
        /// Soldats de départ (validé le 2026-12-22) : un de chaque classe, plus un Soldat (Assaut éclair) et un Scientifique.
        /// Les noms ci-dessous ne servent plus en jeu : chaque nouvelle partie tire un nom et une nationalité au hasard.
        /// </summary>
        private static readonly (string name, string classAsset)[] StartingSoldiers =
        {
            ("Alpha", "Class_Soldat"),
            ("Bravo", "Class_Scientifique"),
            ("Charlie", "Class_Jaffa"),
            ("Delta", "Class_Archeologue"),
            ("Echo", "Class_Soldat"),
            ("Foxtrot", "Class_Scientifique")
        };

        public static void Build()
        {
            try
            {
                SoldierClassData[] classes = LoadClasses();
                if (classes.Length == 0)
                {
                    throw new InvalidOperationException("Aucune classe de soldat dans " + ClassesFolder + " : lancez d'abord CombatTestSceneBuilder.");
                }
                EnsureClassOrigins(classes);

                string mapPath = CombatTestSceneBuilder.MapPath;
                int squadSize = MapLayout.Parse(File.ReadAllLines(mapPath), mapPath).SoldierStarts.Count;
                CampaignSettings settings = GetOrCreateSettings(classes, squadSize);
                EnsureArmoryCatalog(settings, classes);
                EnsureDestinations(settings);
                MissionMapAssetsBuilder.EnsureTestDestination(settings); // mission de test provisoire (étape 40)
                EnsureProgression(settings, classes);
                ResearchBuilder.EnsureResearch(settings, classes); // étape 46
                SkillTreesBuilder.EnsureAncientPowers(settings); // étape 91
                WorkshopBuilder.EnsureWorkshop(settings); // étape 47
                SoundAssetsBuilder.EnsureSounds(); // étape 54
                StoryBuilder.EnsureStory(settings); // étape 48
                DecisionsBuilder.EnsureDecisions(settings); // étape 65
                TrailsBuilder.EnsureTrails(settings); // étape 74
                // Calculé avant d'ouvrir une scène : Unity décharge alors les fichiers qui viennent d'être créés, et la liste paraît vide.
                int squadSlotCount = settings.TechnologyRules.GetMaxSquadSize(settings.MissionSquadSize);
                int invasionSegments = settings.StoryRules.SegmentCount;

                bool built = false;
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuScenePath) == null)
                {
                    BuildMainMenu(settings);
                    built = true;
                }
                else
                {
                    Debug.Log(LogPrefix + "La scène " + MainMenuScenePath + " existe déjà : gardée telle quelle.");
                }

                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(BaseScenePath) == null)
                {
                    BuildBase(settings, squadSlotCount, invasionSegments);
                    built = true;
                }
                else
                {
                    Debug.Log(LogPrefix + "La scène " + BaseScenePath + " existe déjà : gardée telle quelle.");
                }

                // Ordre de la liste de build : le menu principal en premier (c'est la scène lancée au démarrage du jeu).
                PlaceSceneInBuildSettings(MainMenuScenePath, 0);
                PlaceSceneInBuildSettings(BaseScenePath, 1);
                AssetDatabase.SaveAssets();
                Debug.Log(LogPrefix + (built ? "Scènes de campagne créées." : "Rien à créer."));
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
            }
        }

        /// <summary>
        /// Fichier de réglages de campagne, créé avec les valeurs validées s'il n'existe pas
        /// (un fichier existant, peut-être modifié à la main, est gardé).
        /// </summary>
        internal static CampaignSettings GetOrCreateSettings(SoldierClassData[] classes, int squadSize)
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>(SettingsPath);
            if (settings != null)
            {
                EnsureRooms(settings);
                EnsureRecruitableClasses(settings, classes);
                return settings;
            }

            var soldiers = new List<CampaignSettings.StartingSoldier>();
            foreach ((string name, string classAsset) in StartingSoldiers)
            {
                SoldierClassData classData = Array.Find(classes, candidate => candidate != null && candidate.name == classAsset);
                if (classData == null)
                {
                    Debug.LogWarning(LogPrefix + $"Classe {classAsset} introuvable : {name} n'est pas ajouté aux soldats de départ.");
                    continue;
                }
                soldiers.Add(new CampaignSettings.StartingSoldier(name, classData));
            }

            if (!AssetDatabase.IsValidFolder(SettingsFolder))
            {
                AssetDatabase.CreateFolder("Assets/Data", "Campaign");
            }
            settings = ScriptableObject.CreateInstance<CampaignSettings>();
            settings.Configure(1000000, 2027, 1, 1, soldiers.ToArray(), classes, squadSize);
            AssetDatabase.CreateAsset(settings, SettingsPath);
            EnsureRooms(settings);
            EnsureRecruitableClasses(settings, classes);
            AssetDatabase.SaveAssets();
            Debug.Log(LogPrefix + "Réglages de campagne créés : " + SettingsPath);
            return settings;
        }

        /// <summary>Fiches des salles de la base (ajoutées aux réglages s'il n'y en a pas encore).</summary>
        private static void EnsureRooms(CampaignSettings settings)
        {
            // Toujours appelé : complète les fiches existantes (prix de construction ajoutés à l'étape 28).
            RoomData[] rooms = BaseVisualsBuilder.GetOrCreateRooms();
            if (settings.Rooms != null && settings.Rooms.Length > 0)
            {
                // Types de salles ajoutés depuis (super-ordinateur, étape 35) : ajoutés à la liste, les fiches présentes sont gardées.
                var list = new List<RoomData>(settings.Rooms);
                foreach (RoomData room in rooms)
                {
                    if (room != null && settings.FindRoom(room.Type) == null)
                    {
                        list.Add(room);
                        Debug.Log(LogPrefix + "Salle ajoutée aux réglages de campagne : " + room.DisplayName);
                    }
                }
                if (list.Count != settings.Rooms.Length)
                {
                    settings.SetRooms(list.ToArray());
                    EditorUtility.SetDirty(settings);
                }
                AssetDatabase.SaveAssets();
                return;
            }
            settings.SetRooms(rooms);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Classe exclue du recrutement (validé le 2026-12-22) : le Jaffa s'obtiendra par des missions ou des événements.</summary>
        private const string NonRecruitableClass = "Class_Jaffa";

        /// <summary>Classes des candidats au recrutement (étape 30) : toutes sauf le Jaffa, si la liste est encore vide.</summary>
        private static void EnsureRecruitableClasses(CampaignSettings settings, SoldierClassData[] classes)
        {
            if (settings.RecruitableClasses != null && settings.RecruitableClasses.Length > 0)
            {
                return;
            }
            var recruitable = new List<SoldierClassData>();
            foreach (SoldierClassData classData in classes)
            {
                if (classData != null && classData.name != NonRecruitableClass)
                {
                    recruitable.Add(classData);
                }
            }
            settings.SetRecruitableClasses(recruitable.ToArray());
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        private const string ArmoryCatalogPath = SettingsFolder + "/ArmoryCatalog.asset";
        private const string ProgressionPath = SettingsFolder + "/ProgressionSettings.asset";

        /// <summary>
        /// Progression (étape 34) : fichier de réglages créé s'il manque (expérience, seuils, noms des grades), relié aux réglages
        /// de campagne ; promotions des classes qui n'en ont pas encore (améliorations proposées, compétences réservées).
        /// Un fichier ou une liste déjà remplis sont gardés.
        /// </summary>
        private static void EnsureProgression(CampaignSettings settings, SoldierClassData[] classes)
        {
            var progression = AssetDatabase.LoadAssetAtPath<ProgressionSettings>(ProgressionPath);
            if (progression == null)
            {
                progression = ScriptableObject.CreateInstance<ProgressionSettings>();
                AssetDatabase.CreateAsset(progression, ProgressionPath);
                Debug.Log(LogPrefix + "Réglages de progression créés : " + ProgressionPath);
            }
            if (settings.Progression != progression)
            {
                settings.SetProgression(progression);
                EditorUtility.SetDirty(settings);
            }

            foreach (SoldierClassData classData in classes)
            {
                if (classData == null || (classData.Promotions != null && classData.Promotions.Length > 0))
                {
                    continue;
                }
                classData.SetPromotions(CreateDefaultPromotions(classData.name));
                EditorUtility.SetDirty(classData);
            }
            // Arbres de compétences des classes (étape 37).
            SkillTreesBuilder.EnsureSkillTrees(classes);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Améliorations proposées pour chaque classe (une valeur par promotion, du 2e au 6e grade) :
        /// Soldat +4 % de précision par grade et +1 PV aux 3e et 5e grades ; Scientifique +3 % et +1 PV aux 4e et 6e ;
        /// Jaffa +2 % et +1 PV aux 2e, 4e et 6e ; Archéologue +5 % et +1 PV au 5e.
        /// </summary>
        internal static PromotionStep[] CreateDefaultPromotions(string classAsset)
        {
            switch (classAsset)
            {
                case "Class_Soldat":
                    return CampaignProgression.CreatePlaceholderPromotions("soldat", new[] { 0, 1, 0, 1, 0 }, new[] { 4, 4, 4, 4, 4 });
                case "Class_Scientifique":
                    return CampaignProgression.CreatePlaceholderPromotions("scientifique", new[] { 0, 0, 1, 0, 1 }, new[] { 3, 3, 3, 3, 3 });
                case "Class_Jaffa":
                    return CampaignProgression.CreatePlaceholderPromotions("jaffa", new[] { 1, 0, 1, 0, 1 }, new[] { 2, 2, 2, 2, 2 });
                case "Class_Archeologue":
                    return CampaignProgression.CreatePlaceholderPromotions("archeologue", new[] { 0, 0, 0, 1, 0 }, new[] { 5, 5, 5, 5, 5 });
                default:
                    string key = classAsset.StartsWith("Class_") ? classAsset.Substring(6).ToLowerInvariant() : classAsset.ToLowerInvariant();
                    return CampaignProgression.CreatePlaceholderPromotions(key, new[] { 0, 1, 0, 1, 0 }, new[] { 3, 3, 3, 3, 3 });
            }
        }
        private const string DestinationsFolder = "Assets/Data/Destinations";

        /// <summary>
        /// Destinations de la porte (étape 32) : pour l'instant toujours les 3 mêmes, qui mènent à la scène CombatTest.
        /// Créées si la liste des réglages est vide (une liste remplie à la main est gardée ; un fichier existant n'est pas écrasé).
        /// </summary>
        private static void EnsureDestinations(CampaignSettings settings)
        {
            if (settings.Destinations != null && settings.Destinations.Length > 0)
            {
                return;
            }
            if (!AssetDatabase.IsValidFolder(DestinationsFolder))
            {
                AssetDatabase.CreateFolder("Assets/Data", "Destinations");
            }
            settings.SetDestinations(new[]
            {
                GetOrCreateDestination("G3X-219", "Forêt tempérée autour d'un ancien poste avancé. Les relevés de la sonde montrent des gardes qui patrouillent près de la porte.",
                    new[] { 30, 12, 25, 4, 33, 17 }, MissionType.Elimination),
                GetOrCreateDestination("G2R-604", "Toundra enneigée et brumeuse. Des ruines couvertes d'inscriptions inconnues, surveillées par une petite garnison.",
                    new[] { 19, 6, 28, 36, 11, 22 }, MissionType.Rescue),
                GetOrCreateDestination("G5C-118", "Désert de sable ; relevés d'énergie anormaux au nord de la porte. Présence ennemie probable.",
                    new[] { 39, 14, 3, 26, 31, 8 }, MissionType.Recovery)
            });
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        private static GateDestination GetOrCreateDestination(string designation, string description, int[] address, MissionType firstMission)
        {
            string path = DestinationsFolder + "/Destination_" + designation + ".asset";
            var destination = AssetDatabase.LoadAssetAtPath<GateDestination>(path);
            if (destination != null)
            {
                return destination;
            }
            destination = ScriptableObject.CreateInstance<GateDestination>();
            destination.Configure(designation, description, address, string.Empty);
            destination.SetFirstMission(firstMission); // étape 40d
            AssetDatabase.CreateAsset(destination, path);
            Debug.Log(LogPrefix + "Destination créée : " + path);
            return destination;
        }
        private const string WeaponsFolder = "Assets/Data/Weapons";
        private const string ArmorsFolder = "Assets/Data/Armors";

        /// <summary>
        /// Catalogue de l'armurerie (étape 31), créé avec les valeurs proposées s'il n'existe pas (un catalogue existant est gardé).
        /// À la création, les armes reçoivent leur catégorie. Les classes sans catégorie d'arme autorisée reçoivent celles proposées.
        /// </summary>
        private static void EnsureArmoryCatalog(CampaignSettings settings, SoldierClassData[] classes)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ArmoryCatalog>(ArmoryCatalogPath);
            if (catalog == null)
            {
                WeaponData assault = LoadWeapon("Weapon_AssaultRifle", WeaponCategory.AssaultRifle);
                WeaponData rifle = LoadWeapon("Weapon_StandardRifle", WeaponCategory.Rifle);
                WeaponData sidearm = LoadWeapon("Weapon_Sidearm", WeaponCategory.Sidearm);
                WeaponData staff = LoadWeapon("Weapon_JaffaStaff", WeaponCategory.StaffWeapon);
                var vest = AssetDatabase.LoadAssetAtPath<ArmorData>(ArmorsFolder + "/Armor_TacticalVest.asset");
                var jaffaArmor = AssetDatabase.LoadAssetAtPath<ArmorData>(ArmorsFolder + "/Armor_Jaffa.asset");
                var grenade = AssetDatabase.LoadAssetAtPath<GrenadeData>(WeaponsFolder + "/Grenade.asset");

                catalog = ScriptableObject.CreateInstance<ArmoryCatalog>();
                // Prix 0 : pas en vente (la lance et l'armure jaffa ne s'achètent pas sur Terre).
                catalog.Configure(
                    new[]
                    {
                        new ArmoryCatalog.WeaponEntry { weapon = assault, price = 40000, startingStock = 1 },
                        new ArmoryCatalog.WeaponEntry { weapon = rifle, price = 25000, startingStock = 2 },
                        new ArmoryCatalog.WeaponEntry { weapon = sidearm, price = 10000, startingStock = 2 },
                        new ArmoryCatalog.WeaponEntry { weapon = staff, price = 0, startingStock = 0 }
                    },
                    new[]
                    {
                        new ArmoryCatalog.ArmorEntry { armor = vest, price = 30000, startingStock = 1 },
                        new ArmoryCatalog.ArmorEntry { armor = jaffaArmor, price = 0, startingStock = 0 }
                    },
                    new[] { new ArmoryCatalog.ItemEntry { item = grenade, price = 5000, startingStock = 4 } },
                    grenade);
                AssetDatabase.CreateAsset(catalog, ArmoryCatalogPath);
                Debug.Log(LogPrefix + "Catalogue de l'armurerie créé : " + ArmoryCatalogPath);
            }
            // Étape 38 : le zat, récupéré sur les gardes ennemis, rejoint l'armurerie (pas en vente, aucun en stock au départ).
            if (catalog.AddWeaponIfMissing(EnemyTypesBuilder.GetOrCreateZat(), 0, 0))
            {
                EditorUtility.SetDirty(catalog);
                Debug.Log(LogPrefix + "Zat'nik'tel ajouté au catalogue de l'armurerie.");
            }
            if (settings.ArmoryCatalog == null)
            {
                settings.SetArmoryCatalog(catalog);
                settings.SetSupportArmor(AssetDatabase.LoadAssetAtPath<ArmorData>("Assets/Data/Armors/Armor_TacticalVest.asset")); // étape 50
                EditorUtility.SetDirty(settings);
            }

            // Étape 51 : la sonde annonce les ennemis d'après le même fichier que la scène de mission.
            if (settings.EnemyForces == null)
            {
                settings.SetEnemyForces(EnemyTypesBuilder.EnsureEnemyForces(EnemyTypesBuilder.EnsureEnemyTypes()));
                EditorUtility.SetDirty(settings);
            }

            // Armes autorisées par classe (validé le 2026-12-22 : catégories proposées).
            SetAllowedCategories(classes, "Class_Soldat", WeaponCategory.AssaultRifle, WeaponCategory.Rifle, WeaponCategory.Sidearm,
                WeaponCategory.SubmachineGun, WeaponCategory.SniperRifle, WeaponCategory.Shotgun, WeaponCategory.MachineGun); // étape 132
            SetAllowedCategories(classes, "Class_Scientifique", WeaponCategory.Rifle, WeaponCategory.Sidearm, WeaponCategory.SubmachineGun);
            SetAllowedCategories(classes, "Class_Archeologue", WeaponCategory.Sidearm, WeaponCategory.Rifle, WeaponCategory.SubmachineGun);
            SetAllowedCategories(classes, "Class_Jaffa", WeaponCategory.StaffWeapon, WeaponCategory.AssaultRifle, WeaponCategory.Rifle,
                WeaponCategory.MachineGun);
            AssetDatabase.SaveAssets();
        }

        private static WeaponData LoadWeapon(string assetName, WeaponCategory category)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponsFolder + "/" + assetName + ".asset");
            if (weapon == null)
            {
                Debug.LogWarning(LogPrefix + "Arme introuvable : " + assetName);
                return null;
            }
            weapon.SetCategory(category);
            EditorUtility.SetDirty(weapon);
            return weapon;
        }

        /// <summary>Catégories autorisées d'une classe, seulement si elle n'en a pas encore (une liste modifiée à la main est gardée).</summary>
        private static void SetAllowedCategories(SoldierClassData[] classes, string assetName, params WeaponCategory[] categories)
        {
            SoldierClassData classData = Array.Find(classes, candidate => candidate != null && candidate.name == assetName);
            if (classData == null || (classData.AllowedWeaponCategories != null && classData.AllowedWeaponCategories.Length > 0))
            {
                return;
            }
            classData.SetAllowedWeaponCategories(categories);
            EditorUtility.SetDirty(classData);
        }

        /// <summary>La classe Jaffa reçoit l'origine Jaffa (nom jaffa, nationalité « Jaffa ») si elle est encore sur Terre.</summary>
        private static void EnsureClassOrigins(SoldierClassData[] classes)
        {
            foreach (SoldierClassData classData in classes)
            {
                if (classData != null && classData.name == NonRecruitableClass && classData.Origin == SoldierOrigin.Earth)
                {
                    classData.SetOrigin(SoldierOrigin.Jaffa);
                    EditorUtility.SetDirty(classData);
                }
            }
            AssetDatabase.SaveAssets();
        }

        private static SoldierClassData[] LoadClasses()
        {
            var classes = new List<SoldierClassData>();
            foreach (string guid in AssetDatabase.FindAssets("t:SoldierClassData", new[] { ClassesFolder }))
            {
                var classData = AssetDatabase.LoadAssetAtPath<SoldierClassData>(AssetDatabase.GUIDToAssetPath(guid));
                if (classData != null)
                {
                    classes.Add(classData);
                }
            }
            return classes.ToArray();
        }

        // ------------------------------------------------------------------
        // Menu principal
        // ------------------------------------------------------------------

        private static void BuildMainMenu(CampaignSettings settings)
        {
            EnsureFolder(MainMenuScenePath);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera();
            Transform root = CreateCanvas("MainMenuCanvas", out Font font, out int uiLayer);

            Text title = CombatTestSceneBuilder.CreateUiText("TitleLabel", root, uiLayer, font, 84, FontStyle.Bold, TextAnchor.MiddleCenter, "PROJECT DOOR TO HEAVEN");
            title.rectTransform.anchoredPosition = new Vector2(0f, 330f);

            // Étape 36 : CONTINUER (résumé de la dernière sauvegarde dessous), NOUVELLE CAMPAGNE, CHARGER, OPTIONS, QUITTER.
            var center = new Vector2(0.5f, 0.5f);
            var buttonSize = new Vector2(520f, 80f);
            Button continueButton = CombatTestSceneBuilder.CreateUiButton("ContinueButton", root, uiLayer, font, center, new Vector2(0f, 180f), buttonSize, MenuButtonColor, "CONTINUER", out _);
            Text continueDetails = CombatTestSceneBuilder.CreateUiText("ContinueDetails", root, uiLayer, font, 20, FontStyle.Normal, TextAnchor.MiddleCenter, string.Empty);
            continueDetails.color = CombatTestSceneBuilder.HintTextColor;
            PlaceText(continueDetails, center, new Vector2(0f, 118f), new Vector2(1500f, 30f));
            Button newGameButton = CombatTestSceneBuilder.CreateUiButton("NewGameButton", root, uiLayer, font, center, new Vector2(0f, 40f), buttonSize, MenuButtonColor, "NOUVELLE CAMPAGNE", out _);
            Button loadButton = CombatTestSceneBuilder.CreateUiButton("LoadButton", root, uiLayer, font, center, new Vector2(0f, -60f), buttonSize, MenuButtonColor, "CHARGER", out _);
            Button optionsButton = CombatTestSceneBuilder.CreateUiButton("OptionsButton", root, uiLayer, font, center, new Vector2(0f, -160f), buttonSize, SecondaryButtonColor, "OPTIONS", out _);
            Button quitButton = CombatTestSceneBuilder.CreateUiButton("QuitButton", root, uiLayer, font, center, new Vector2(0f, -260f), buttonSize, SecondaryButtonColor, "QUITTER", out _);
            Text message = CombatTestSceneBuilder.CreateUiText("MessageLabel", root, uiLayer, font, 24, FontStyle.Normal, TextAnchor.MiddleCenter, string.Empty);
            message.color = SaveMenusBuilder.MessageColor;
            PlaceText(message, center, new Vector2(0f, -350f), new Vector2(1200f, 40f));

            // Nouvelle campagne : difficulté (étape 52), mode Ironman, puis COMMENCER. Fenêtre par-dessus le menu, cachée au départ.
            var newPanel = new GameObject("NewCampaignPanel", typeof(RectTransform)) { layer = uiLayer };
            var newRect = (RectTransform)newPanel.transform;
            newRect.SetParent(root, false);
            CombatTestSceneBuilder.StretchInParent(newRect, Vector2.zero, Vector2.zero);
            newPanel.AddComponent<Image>().color = new Color(OverlayColor.r, OverlayColor.g, OverlayColor.b, 0.99f); // le menu ne doit pas se lire derrière
            Text newTitle = CombatTestSceneBuilder.CreateUiText("NewCampaignTitle", newRect, uiLayer, font, 52, FontStyle.Bold, TextAnchor.MiddleCenter, "NOUVELLE CAMPAGNE");
            newTitle.rectTransform.anchoredPosition = new Vector2(0f, 400f);
            var difficultyButtons = new Button[settings.DifficultyLevels.Length];
            const float difficultyWidth = 300f;
            for (int i = 0; i < difficultyButtons.Length; i++)
            {
                float x = (i - (difficultyButtons.Length - 1) / 2f) * (difficultyWidth + 20f);
                difficultyButtons[i] = CombatTestSceneBuilder.CreateUiButton("DifficultyButton_" + settings.DifficultyLevels[i].id, newRect, uiLayer, font, center,
                    new Vector2(x, 270f), new Vector2(difficultyWidth, 84f), SecondaryButtonColor, settings.DifficultyLevels[i].name.ToUpperInvariant(), out _, 28);
            }
            Text difficultyHelp = CombatTestSceneBuilder.CreateUiText("DifficultyDescription", newRect, uiLayer, font, 24, FontStyle.Normal, TextAnchor.MiddleCenter, string.Empty);
            difficultyHelp.horizontalOverflow = HorizontalWrapMode.Wrap;
            PlaceText(difficultyHelp, center, new Vector2(0f, 165f), new Vector2(1300f, 90f));
            Button ironman = CombatTestSceneBuilder.CreateUiButton("IronmanButton", newRect, uiLayer, font, center, new Vector2(0f, 40f),
                new Vector2(640f, 84f), SecondaryButtonColor, "MODE IRONMAN : NON", out Text ironmanLabel);
            Text ironmanHelp = CombatTestSceneBuilder.CreateUiText("IronmanDescription", newRect, uiLayer, font, 24, FontStyle.Normal, TextAnchor.MiddleCenter, string.Empty);
            ironmanHelp.horizontalOverflow = HorizontalWrapMode.Wrap;
            PlaceText(ironmanHelp, center, new Vector2(0f, -75f), new Vector2(1100f, 110f));
            Button start = CombatTestSceneBuilder.CreateUiButton("StartCampaignButton", newRect, uiLayer, font, center, new Vector2(0f, -210f),
                new Vector2(460f, 84f), MenuButtonColor, "COMMENCER", out _);
            Button newBack = CombatTestSceneBuilder.CreateUiButton("NewCampaignBackButton", newRect, uiLayer, font, center, new Vector2(0f, -310f),
                new Vector2(360f, 76f), SecondaryButtonColor, "RETOUR", out _, 26);
            newPanel.SetActive(false);

            // Fenêtre des sauvegardes (CHARGER), par-dessus tout.
            SaveLoadPanel saveLoad = SaveMenusBuilder.BuildSaveLoadPanel(root, uiLayer, font, settings);

            OptionsPanel options = OptionsMenuBuilder.Build(root, uiLayer, font);
            root.gameObject.AddComponent<SceneAmbience>().Configure(SoundId.AmbienceMenu); // étape 54
            MainMenuView menu = root.gameObject.AddComponent<MainMenuView>();
            menu.ConfigureDifficulty(difficultyButtons, difficultyHelp);
            menu.Configure(settings, continueButton, continueDetails, newGameButton, loadButton,
                optionsButton, quitButton, saveLoad, options, newPanel, ironman, ironmanLabel, ironmanHelp, start, newBack, message);

            SaveScene(scene, MainMenuScenePath);
        }

        // ------------------------------------------------------------------
        // Base : vue 3D isométrique (étape 27) et panneaux d'information
        // ------------------------------------------------------------------

        private static void BuildBase(CampaignSettings settings, int squadSlotCount, int invasionSegments)
        {
            EnsureFolder(BaseScenePath);
            // Copie de SampleScene : lumière et post-traitement déjà réglés.
            if (!AssetDatabase.CopyAsset(CombatTestSceneBuilder.SampleScenePath, BaseScenePath))
            {
                throw new InvalidOperationException("Impossible de copier " + CombatTestSceneBuilder.SampleScenePath);
            }
            var scene = EditorSceneManager.OpenScene(BaseScenePath, OpenSceneMode.Single);

            // Base 3D, construite au lancement d'après la partie en cours.
            BaseVisualsBuilder.SlotPrefabs slots = BaseVisualsBuilder.GetOrCreateSlotPrefabs();
            var baseView = new GameObject("BaseView").AddComponent<BaseView>();
            baseView.Configure(settings, slots.Rock, slots.Corridor, slots.Elevator, slots.Stairs, slots.Excavated, slots.Site,
                BaseVisualsBuilder.GetOrCreateDisabledMaterial());
            Rect area = baseView.GetFloorArea();

            // Caméra : la même que en combat (ZQSD, molette, A/E), limitée à l'étage regardé.
            GameObject cameraObject = GameObject.Find("Main Camera");
            if (cameraObject == null)
            {
                throw new InvalidOperationException("Objet 'Main Camera' introuvable dans la scène.");
            }
            var rig = new GameObject("CameraRig");
            rig.transform.position = new Vector3(area.center.x, 0f, area.center.y);
            cameraObject.transform.SetParent(rig.transform, false);
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.fieldOfView = 35f; // champ étroit : rendu proche d'une vue isométrique
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = BackgroundColor;
            var cameraController = rig.AddComponent<CameraController>();
            cameraController.Configure(camera, null);
            cameraController.SetFixedArea(area, 0f);
            cameraController.ConfigureDistances(14f, 70f, 46f);
            cameraController.SnapToStartPose();

            var controllers = new GameObject("BaseControllers");
            var floors = controllers.AddComponent<BaseFloorController>();
            floors.Configure(baseView, cameraController);
            var selection = controllers.AddComponent<BaseRoomSelection>();
            selection.Configure(camera, floors, baseView, BaseVisualsBuilder.GetOrCreateSelectionMaterial());
            var clock = controllers.AddComponent<BaseClock>();
            clock.Configure(settings);
            var construction = controllers.AddComponent<BaseConstructionController>();
            (Material previewValid, Material previewInvalid) = BaseVisualsBuilder.GetOrCreatePreviewMaterials();
            construction.Configure(settings, baseView, floors, selection, clock, camera, previewValid, previewInvalid);

            Transform root = CreateCanvas("BaseCanvas", out Font font, out int uiLayer);
            const float margin = 30f;
            Color panelColor = CombatTestSceneBuilder.HudPanelColor;

            // Haut, au milieu : « COMPOSER LA PORTE » (départ en mission) et l'équipe.
            Button launch = CombatTestSceneBuilder.CreateUiButton("DialGateButton", root, uiLayer, font, new Vector2(0.5f, 1f),
                new Vector2(0f, -margin), new Vector2(520f, 86f), MenuButtonColor, "COMPOSER LA PORTE", out _, 34);
            Text squad = CombatTestSceneBuilder.CreateUiText("SquadLabel", root, uiLayer, font, 24, FontStyle.Normal, TextAnchor.UpperCenter, string.Empty);
            squad.horizontalOverflow = HorizontalWrapMode.Wrap; // six noms : sur deux lignes
            PlaceText(squad, new Vector2(0.5f, 1f), new Vector2(0f, -margin - 96f), new Vector2(860f, 64f));
            // Sous l'équipe : préparatifs de l'invasion et objectif de l'histoire (étape 48).
            RectTransform storyBanner = CombatTestSceneBuilder.CreateUiPanel("StoryBanner", root, uiLayer, new Vector2(0.5f, 1f),
                new Vector2(0f, -margin - 160f), new Vector2(790f, 80f), panelColor);

            // Haut, à gauche : base, date, budget, énergie et lits.
            RectTransform infoPanel = CombatTestSceneBuilder.CreateUiPanel("InfoPanel", root, uiLayer, new Vector2(0f, 1f),
                new Vector2(margin, -margin), new Vector2(520f, 270f), panelColor); // date, budget, énergie, lits, confiance, financement
            Text title = CombatTestSceneBuilder.CreateUiText("TitleLabel", infoPanel, uiLayer, font, 30, FontStyle.Bold, TextAnchor.UpperLeft, "BASE DE COMMANDEMENT");
            CombatTestSceneBuilder.StretchInParent(title.rectTransform, new Vector2(22f, 0f), new Vector2(-22f, -14f));
            Text date = CombatTestSceneBuilder.CreateUiText("DateLabel", infoPanel, uiLayer, font, 26, FontStyle.Normal, TextAnchor.UpperLeft, "—");
            CombatTestSceneBuilder.StretchInParent(date.rectTransform, new Vector2(22f, 0f), new Vector2(-22f, -58f));
            Text budget = CombatTestSceneBuilder.CreateUiText("BudgetLabel", infoPanel, uiLayer, font, 26, FontStyle.Bold, TextAnchor.UpperLeft, "Budget : —");
            CombatTestSceneBuilder.StretchInParent(budget.rectTransform, new Vector2(22f, 0f), new Vector2(-22f, -94f));
            Text baseStats = CombatTestSceneBuilder.CreateUiText("BaseStatsLabel", infoPanel, uiLayer, font, 24, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            CombatTestSceneBuilder.StretchInParent(baseStats.rectTransform, new Vector2(22f, 0f), new Vector2(-22f, -130f));

            // Les soldats ne sont plus affichés ici : ils sont dans la fenêtre PERSONNEL (étape 30).

            // Haut, à droite : étage regardé.
            RectTransform floorPanel = CombatTestSceneBuilder.CreateUiPanel("FloorPanel", root, uiLayer, new Vector2(1f, 1f),
                new Vector2(-margin, -margin), new Vector2(430f, 150f), panelColor);
            Text floorLabel = CombatTestSceneBuilder.CreateUiText("FloorLabel", floorPanel, uiLayer, font, 30, FontStyle.Bold, TextAnchor.UpperCenter, "ÉTAGE 1 / 3");
            CombatTestSceneBuilder.StretchInParent(floorLabel.rectTransform, Vector2.zero, new Vector2(0f, -14f));
            Button upButton = CombatTestSceneBuilder.CreateUiButton("FloorUpButton", floorPanel, uiLayer, font, new Vector2(0f, 0f),
                new Vector2(18f, 44f), new Vector2(190f, 52f), SecondaryButtonColor, "MONTER", out _, 22);
            Button downButton = CombatTestSceneBuilder.CreateUiButton("FloorDownButton", floorPanel, uiLayer, font, new Vector2(1f, 0f),
                new Vector2(-18f, 44f), new Vector2(190f, 52f), SecondaryButtonColor, "DESCENDRE", out _, 22);
            Text floorHint = CombatTestSceneBuilder.CreateUiText("FloorHint", floorPanel, uiLayer, font, 18, FontStyle.Normal, TextAnchor.LowerCenter,
                string.Empty);
            CombatTestSceneBuilder.SetKeyText(floorHint, "{Camera/FloorUp} / {Camera/FloorDown}");
            floorHint.color = CombatTestSceneBuilder.HintTextColor;
            CombatTestSceneBuilder.StretchInParent(floorHint.rectTransform, new Vector2(0f, 10f), Vector2.zero);

            // Droite : fiche de la salle sélectionnée (cachée sans sélection).
            RectTransform roomPanel = CombatTestSceneBuilder.CreateUiPanel("RoomPanel", root, uiLayer, new Vector2(1f, 1f),
                new Vector2(-margin, -margin - 166f), new Vector2(430f, 500f), panelColor); // 500 : place pour le super-ordinateur et le laboratoire
            Text roomTitle = CombatTestSceneBuilder.CreateUiText("RoomTitle", roomPanel, uiLayer, font, 26, FontStyle.Bold, TextAnchor.UpperLeft, string.Empty);
            CombatTestSceneBuilder.StretchInParent(roomTitle.rectTransform, new Vector2(22f, 0f), new Vector2(-22f, -14f));
            Text roomDetails = CombatTestSceneBuilder.CreateUiText("RoomDetails", roomPanel, uiLayer, font, 21, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            roomDetails.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(roomDetails.rectTransform, new Vector2(22f, 80f), new Vector2(-22f, -54f));
            Button openTechnology = CombatTestSceneBuilder.CreateUiButton("RoomTechnologyButton", roomPanel, uiLayer, font, new Vector2(0.5f, 0f),
                new Vector2(0f, 76f), new Vector2(390f, 54f), MenuButtonColor, "OUVRIR", out _, 22); // laboratoire et entraînement (étape 46)
            openTechnology.gameObject.SetActive(false);
            Button demolish = CombatTestSceneBuilder.CreateUiButton("DemolishButton", roomPanel, uiLayer, font, new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(390f, 54f), DemolishButtonColor, "DÉMOLIR", out Text demolishLabel, 22);

            // Bas, à droite : rapport de la dernière mission.
            RectTransform reportPanel = CombatTestSceneBuilder.CreateUiPanel("ReportPanel", root, uiLayer, new Vector2(1f, 0f),
                new Vector2(-margin, margin + 90f), new Vector2(620f, 130f), panelColor); // au-dessus du bouton RECHERCHE
            Text reportTitle = CombatTestSceneBuilder.CreateUiText("ReportTitle", reportPanel, uiLayer, font, 22, FontStyle.Bold, TextAnchor.UpperLeft, "RAPPORT");
            CombatTestSceneBuilder.StretchInParent(reportTitle.rectTransform, new Vector2(20f, 0f), new Vector2(-20f, -12f));
            Text report = CombatTestSceneBuilder.CreateUiText("ReportLabel", reportPanel, uiLayer, font, 21, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            report.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(report.rectTransform, new Vector2(20f, 10f), new Vector2(-20f, -46f));
            Text save = CombatTestSceneBuilder.CreateUiText("SaveLabel", root, uiLayer, font, 20, FontStyle.Normal, TextAnchor.LowerLeft, string.Empty);
            save.color = CombatTestSceneBuilder.HintTextColor;
            PlaceText(save, new Vector2(0f, 0f), new Vector2(margin, margin + 88f), new Vector2(560f, 58f)); // au-dessus de MENU, sur deux lignes au plus
            save.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Bas, à gauche : menu pause (étape 36 : sauvegarder, charger, menu principal…), aussi ouvert par Échap.
            Button menu = CombatTestSceneBuilder.CreateUiButton("MenuButton", root, uiLayer, font, new Vector2(0f, 0f),
                new Vector2(margin, margin), new Vector2(230f, 80f), SecondaryButtonColor, "MENU (Échap)", out _, 24);

            // Gauche, sous les informations : vitesse du temps (étape 28).
            RectTransform clockPanel = CombatTestSceneBuilder.CreateUiPanel("ClockPanel", root, uiLayer, new Vector2(0f, 1f),
                new Vector2(margin, -margin - 286f), new Vector2(520f, 76f), panelColor);
            Text clockTitle = CombatTestSceneBuilder.CreateUiText("ClockTitle", clockPanel, uiLayer, font, 22, FontStyle.Bold, TextAnchor.MiddleLeft, "TEMPS");
            CombatTestSceneBuilder.StretchInParent(clockTitle.rectTransform, new Vector2(22f, 0f), new Vector2(-22f, 0f));
            var speedButtons = new Button[BaseClock.SpeedLabels.Length];
            for (int i = 0; i < speedButtons.Length; i++)
            {
                speedButtons[i] = CombatTestSceneBuilder.CreateUiButton("SpeedButton_" + i, clockPanel, uiLayer, font, new Vector2(0f, 0.5f),
                    new Vector2(120f + i * 98f, 0f), new Vector2(90f, 50f), SecondaryButtonColor, BaseClock.SpeedLabels[i], out _, 20);
            }

            // Gauche, sous le temps : chantiers en cours.
            RectTransform projectsPanel = CombatTestSceneBuilder.CreateUiPanel("ProjectsPanel", root, uiLayer, new Vector2(0f, 1f),
                new Vector2(margin, -margin - 378f), new Vector2(520f, 400f), panelColor); // 400 : recherche et entraînement (étape 46)
            Text projectsTitle = CombatTestSceneBuilder.CreateUiText("ProjectsTitle", projectsPanel, uiLayer, font, 24, FontStyle.Bold, TextAnchor.UpperLeft, "CHANTIERS");
            CombatTestSceneBuilder.StretchInParent(projectsTitle.rectTransform, new Vector2(22f, 0f), new Vector2(-22f, -12f));
            Text projects = CombatTestSceneBuilder.CreateUiText("ProjectsLabel", projectsPanel, uiLayer, font, 20, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            projects.horizontalOverflow = HorizontalWrapMode.Wrap;
            projects.verticalOverflow = VerticalWrapMode.Truncate;
            CombatTestSceneBuilder.StretchInParent(projects.rectTransform, new Vector2(22f, 56f), new Vector2(-22f, -48f));
            Text projectMessage = CombatTestSceneBuilder.CreateUiText("ProjectMessage", projectsPanel, uiLayer, font, 20, FontStyle.Bold, TextAnchor.LowerLeft, string.Empty);
            CombatTestSceneBuilder.StretchInParent(projectMessage.rectTransform, new Vector2(22f, 8f), new Vector2(-22f, 0f));

            // Bas, au milieu : CONSTRUIRE (et la liste des constructions, cachée, au-dessus), PERSONNEL (étape 30),
            // RECHERCHE (étape 46), ATELIER (étape 47), COMPTOIR (étape 58) et EXPÉDITIONS (étape 59).
            Button build = CreateScreenButton("BuildButton", root, uiLayer, font, 0, "CONSTRUIRE", out Text buildLabel);
            Button personnelButton = CreateScreenButton("PersonnelButton", root, uiLayer, font, 1, "PERSONNEL", out _);
            Button technologyButton = CreateScreenButton("TechnologyButton", root, uiLayer, font, 2, "RECHERCHE", out _);
            Button workshopButton = CreateScreenButton("WorkshopButton", root, uiLayer, font, 3, "ATELIER", out _);
            Button tradeButton = CreateScreenButton("TradeButton", root, uiLayer, font, 4, "COMPTOIR", out _);
            Button expeditionButton = CreateScreenButton("ExpeditionButton", root, uiLayer, font, 5, "EXPÉDITIONS", out _);
            Text buildHint = CombatTestSceneBuilder.CreateUiText("BuildHint", root, uiLayer, font, 20, FontStyle.Normal, TextAnchor.LowerCenter, string.Empty);
            buildHint.color = CombatTestSceneBuilder.HintTextColor;
            PlaceText(buildHint, new Vector2(0.5f, 0f), new Vector2(0f, margin + 88f), new Vector2(900f, 30f));
            RectTransform buildList = CombatTestSceneBuilder.CreateUiPanel("BuildListPanel", root, uiLayer, new Vector2(0.5f, 0f),
                new Vector2(-242f, margin + 126f), new Vector2(600f, 600f), OverlayColor); // 600 : dix lignes au plus
            Text buildListTitle = CombatTestSceneBuilder.CreateUiText("BuildListTitle", buildList, uiLayer, font, 24, FontStyle.Bold, TextAnchor.UpperCenter, "CONSTRUCTIONS");
            CombatTestSceneBuilder.StretchInParent(buildListTitle.rectTransform, Vector2.zero, new Vector2(0f, -12f));
            var entries = new GameObject("Entries", typeof(RectTransform)) { layer = uiLayer };
            var entriesRect = (RectTransform)entries.transform;
            entriesRect.SetParent(buildList, false);
            CombatTestSceneBuilder.StretchInParent(entriesRect, new Vector2(20f, 16f), new Vector2(-20f, -52f));
            var layout = entries.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            Button entryTemplate = CombatTestSceneBuilder.CreateUiButton("EntryTemplate", entriesRect, uiLayer, font, new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(560f, 50f), SecondaryButtonColor, "—", out Text entryLabel, 22);
            entryLabel.fontStyle = FontStyle.Normal;
            entryTemplate.gameObject.AddComponent<LayoutElement>().preferredHeight = 50f;

            // Fenêtre de validation (creuser, démolir), par-dessus tout, cachée au départ.
            var confirmPanel = new GameObject("ConfirmPanel", typeof(RectTransform)) { layer = uiLayer };
            var confirmRect = (RectTransform)confirmPanel.transform;
            confirmRect.SetParent(root, false);
            CombatTestSceneBuilder.StretchInParent(confirmRect, Vector2.zero, Vector2.zero);
            confirmPanel.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            RectTransform confirmBox = CombatTestSceneBuilder.CreateUiPanel("ConfirmBox", confirmRect, uiLayer, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(820f, 300f), OverlayColor);
            Text confirmMessage = CombatTestSceneBuilder.CreateUiText("ConfirmMessage", confirmBox, uiLayer, font, 28, FontStyle.Normal, TextAnchor.MiddleCenter, string.Empty);
            confirmMessage.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(confirmMessage.rectTransform, new Vector2(30f, 100f), new Vector2(-30f, -20f));
            Button confirmButton = CombatTestSceneBuilder.CreateUiButton("ConfirmButton", confirmBox, uiLayer, font, new Vector2(0.5f, 0f),
                new Vector2(-150f, 26f), new Vector2(260f, 70f), MenuButtonColor, "VALIDER", out _, 26);
            Button cancelButton = CombatTestSceneBuilder.CreateUiButton("CancelButton", confirmBox, uiLayer, font, new Vector2(0.5f, 0f),
                new Vector2(150f, 26f), new Vector2(260f, 70f), SecondaryButtonColor, "ANNULER", out _, 26);

            // Fenêtre PERSONNEL (étape 30) : sous le bilan mensuel et la fenêtre de validation, créés après elle.
            PersonnelHud personnel = BuildPersonnelWindow(root, uiLayer, font, settings, clock, personnelButton);
            // Porte des étoiles (étape 32) : ouverte par COMPOSER LA PORTE ; elle ouvre la préparation de l'équipe (étape 31), qui lance la mission.
            SquadPreparationHud preparation = BuildPreparationWindow(root, uiLayer, font, settings, clock, null, squadSlotCount);
            GateScreenHud gate = BuildGateWindow(root, uiLayer, font, settings, clock, launch, preparation);
            preparation.ConfigureDialing(GateDialingBuilder.BuildWindow(root, uiLayer, font)); // étape 53
            root.gameObject.AddComponent<SceneAmbience>().Configure(SoundId.AmbienceBase); // étape 54
            root.gameObject.AddComponent<BaseSounds>();
            var windowColors = new ProjectWindowBuilder.WindowColors
            {
                Background = OverlayColor, Primary = MenuButtonColor, Secondary = SecondaryButtonColor, Selected = ActiveSpeedColor
            };
            TechnologyHud technology = ResearchBuilder.BuildWindow(root, uiLayer, font, settings, clock, technologyButton, windowColors);
            WorkshopHud workshop = WorkshopBuilder.BuildWindow(root, uiLayer, font, settings, clock, workshopButton, windowColors);

            TradeHud trade = TradeBuilder.BuildWindow(root, uiLayer, font, settings, clock, tradeButton, windowColors); // étape 58
            ExpeditionHud expedition = ExpeditionBuilder.BuildWindow(root, uiLayer, font, settings, clock, expeditionButton, windowColors); // étape 59

            root.gameObject.AddComponent<BaseScreenView>().Configure(settings, date, budget, baseStats, report, squad, save, launch,
                clock, construction, personnel, preparation, technology, workshop, gate, trade, expedition);
            root.gameObject.AddComponent<BaseFloorHud>().Configure(floors, floorLabel, upButton, downButton);
            RoomDetailsHud roomHud = root.gameObject.AddComponent<RoomDetailsHud>();
            roomHud.Configure(selection, roomPanel.gameObject, roomTitle, roomDetails, settings, construction, demolish, demolishLabel, clock);
            roomHud.ConfigureTechnology(technology, workshop, openTechnology);
            root.gameObject.AddComponent<ClockHud>().Configure(clock, speedButtons, SecondaryButtonColor, ActiveSpeedColor);
            root.gameObject.AddComponent<ProjectsHud>().Configure(clock, construction, baseView, projects, projectMessage, personnel, settings, technology, workshop, trade, expedition);
            root.gameObject.AddComponent<BuildMenuHud>().Configure(settings, construction, build, buildLabel, buildList.gameObject,
                entriesRect, entryTemplate, buildHint);
            root.gameObject.AddComponent<ConfirmDialogHud>().Configure(construction, confirmPanel, confirmMessage, confirmButton, cancelButton);

            // Rapport de mission (étape 33) : montré à l'arrivée à la base, avant le bilan mensuel.
            MissionReportHud missionReport = BuildMissionReportWindow(root, uiLayer, font, settings);

            // Bilan mensuel (étape 29) et fin de campagne : fenêtre par-dessus tout, cachée au départ.
            var reportWindow = new GameObject("FundingReportPanel", typeof(RectTransform)) { layer = uiLayer };
            var reportWindowRect = (RectTransform)reportWindow.transform;
            reportWindowRect.SetParent(root, false);
            CombatTestSceneBuilder.StretchInParent(reportWindowRect, Vector2.zero, Vector2.zero);
            reportWindow.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            RectTransform reportBox = CombatTestSceneBuilder.CreateUiPanel("FundingReportBox", reportWindowRect, uiLayer, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(900f, 680f), OverlayColor);
            Text fundingTitle = CombatTestSceneBuilder.CreateUiText("FundingReportTitle", reportBox, uiLayer, font, 34, FontStyle.Bold, TextAnchor.UpperCenter, string.Empty);
            CombatTestSceneBuilder.StretchInParent(fundingTitle.rectTransform, new Vector2(30f, 0f), new Vector2(-30f, -24f));
            Text fundingBody = CombatTestSceneBuilder.CreateUiText("FundingReportBody", reportBox, uiLayer, font, 24, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            fundingBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            fundingBody.lineSpacing = 1.15f;
            CombatTestSceneBuilder.StretchInParent(fundingBody.rectTransform, new Vector2(50f, 110f), new Vector2(-50f, -90f));
            Button fundingContinue = CombatTestSceneBuilder.CreateUiButton("FundingReportContinueButton", reportBox, uiLayer, font, new Vector2(0.5f, 0f),
                new Vector2(0f, 26f), new Vector2(360f, 70f), MenuButtonColor, "CONTINUER", out Text fundingContinueLabel, 26);
            reportWindow.SetActive(false);
            FundingReportHud news = root.gameObject.AddComponent<FundingReportHud>();
            news.Configure(settings, clock, reportWindow, fundingTitle, fundingBody, fundingContinue, fundingContinueLabel, missionReport);
            // Décisions (étape 65) : deux choix côte à côte, à la place de CONTINUER.
            var optionButtons = new Button[2];
            for (int i = 0; i < optionButtons.Length; i++)
            {
                optionButtons[i] = CombatTestSceneBuilder.CreateUiButton("DecisionButton_" + (i + 1), reportBox, uiLayer, font, new Vector2(0.5f, 0f),
                    new Vector2(i == 0 ? -210f : 210f, 26f), new Vector2(390f, 70f), MenuButtonColor, string.Empty, out _, 24);
                optionButtons[i].gameObject.SetActive(false);
            }
            news.ConfigureOptions(optionButtons);
            StoryBuilder.BuildInterface(root, uiLayer, font, settings, clock, news, gate, technology, storyBanner, invasionSegments, windowColors);
            reportWindowRect.SetAsLastSibling(); // les nouvelles passent par-dessus le journal
            // Conseils (étape 60).
            BaseTips baseTips = root.gameObject.AddComponent<BaseTips>();
            baseTips.Configure(TipsBuilder.BuildBaseCard(root, uiLayer, font, clock));
            baseTips.ConfigureBase(settings, construction, buildList.gameObject);
            // La fenêtre de validation doit être dessinée en dernier (par-dessus les autres panneaux).
            confirmRect.SetAsLastSibling();

            // Menu pause et fenêtre des sauvegardes (étape 36) : cachés, ils passent par-dessus tout quand ils s'ouvrent.
            SaveLoadPanel saveLoad = SaveMenusBuilder.BuildSaveLoadPanel(root, uiLayer, font, settings);
            OptionsPanel options = OptionsMenuBuilder.Build(root, uiLayer, font);
            SaveMenusBuilder.BuildPauseMenu(root, uiLayer, font, settings, saveLoad, options, menu, clock, false, true);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                throw new InvalidOperationException("Impossible d'enregistrer la scène " + BaseScenePath);
            }
            Debug.Log(LogPrefix + "Scène créée : " + BaseScenePath);
        }

        /// <summary>Fenêtre RAPPORT DE MISSION (étape 33), cachée au départ.</summary>
        private static MissionReportHud BuildMissionReportWindow(Transform root, int uiLayer, Font font, CampaignSettings settings)
        {
            var window = new GameObject("MissionReportPanel", typeof(RectTransform)) { layer = uiLayer };
            var windowRect = (RectTransform)window.transform;
            windowRect.SetParent(root, false);
            CombatTestSceneBuilder.StretchInParent(windowRect, Vector2.zero, Vector2.zero);
            window.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            RectTransform box = CombatTestSceneBuilder.CreateUiPanel("MissionReportBox", windowRect, uiLayer, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1360f, 880f), OverlayColor); // place pour 6 soldats et toutes les récompenses
            Text title = CombatTestSceneBuilder.CreateUiText("MissionReportTitle", box, uiLayer, font, 34, FontStyle.Bold, TextAnchor.UpperCenter, "RAPPORT DE MISSION");
            CombatTestSceneBuilder.StretchInParent(title.rectTransform, new Vector2(30f, 0f), new Vector2(-30f, -24f));
            Text body = CombatTestSceneBuilder.CreateUiText("MissionReportBody", box, uiLayer, font, 24, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.lineSpacing = 1.15f;
            CombatTestSceneBuilder.StretchInParent(body.rectTransform, new Vector2(50f, 110f), new Vector2(-50f, -90f));
            Button continueButton = CombatTestSceneBuilder.CreateUiButton("MissionReportContinueButton", box, uiLayer, font, new Vector2(0.5f, 0f),
                new Vector2(0f, 26f), new Vector2(360f, 70f), MenuButtonColor, "CONTINUER", out _, 26);
            window.SetActive(false);
            MissionReportHud hud = root.gameObject.AddComponent<MissionReportHud>();
            hud.Configure(settings, window, title, body, continueButton);
            return hud;
        }

        /// <summary>
        /// Fenêtre PERSONNEL (étape 30), cachée au départ : onglets SOLDATS (liste défilante : soldats, recrues en route),
        /// RECRUTEMENT (candidats du mois) et HISTORIQUE (étape 61), fenêtre de validation pour renommer ou renvoyer un soldat.
        /// </summary>
        private static PersonnelHud BuildPersonnelWindow(Transform root, int uiLayer, Font font, CampaignSettings settings, BaseClock clock, Button openButton)
        {
            var center = new Vector2(0.5f, 0.5f);
            var rowColor = new Color(0.15f, 0.16f, 0.19f, 0.95f);

            var window = new GameObject("PersonnelPanel", typeof(RectTransform)) { layer = uiLayer };
            var windowRect = (RectTransform)window.transform;
            windowRect.SetParent(root, false);
            CombatTestSceneBuilder.StretchInParent(windowRect, Vector2.zero, Vector2.zero);
            window.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            RectTransform box = CombatTestSceneBuilder.CreateUiPanel("PersonnelBox", windowRect, uiLayer, center, Vector2.zero, new Vector2(1300f, 860f), OverlayColor);

            Text title = CombatTestSceneBuilder.CreateUiText("PersonnelTitle", box, uiLayer, font, 36, FontStyle.Bold, TextAnchor.UpperLeft, "PERSONNEL");
            CombatTestSceneBuilder.StretchInParent(title.rectTransform, new Vector2(30f, 0f), new Vector2(-30f, -24f));
            Button close = CombatTestSceneBuilder.CreateUiButton("PersonnelCloseButton", box, uiLayer, font, new Vector2(1f, 1f),
                new Vector2(-24f, -20f), new Vector2(200f, 56f), SecondaryButtonColor, "FERMER", out _, 22);
            Button soldiersTab = CombatTestSceneBuilder.CreateUiButton("SoldiersTab", box, uiLayer, font, new Vector2(0f, 1f),
                new Vector2(30f, -90f), new Vector2(300f, 60f), SecondaryButtonColor, "SOLDATS", out _, 24);
            Button recruitTab = CombatTestSceneBuilder.CreateUiButton("RecruitTab", box, uiLayer, font, new Vector2(0f, 1f),
                new Vector2(346f, -90f), new Vector2(300f, 60f), SecondaryButtonColor, "RECRUTEMENT", out _, 24);

            // --- Onglet SOLDATS ---
            RectTransform soldiersPage = CreateUiGroup("SoldiersPage", box, uiLayer);
            CombatTestSceneBuilder.StretchInParent(soldiersPage, new Vector2(30f, 30f), new Vector2(-30f, -170f));
            Text soldiersHeader = CombatTestSceneBuilder.CreateUiText("SoldiersHeader", soldiersPage, uiLayer, font, 24, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            soldiersHeader.lineSpacing = 1.15f;
            CombatTestSceneBuilder.StretchInParent(soldiersHeader.rectTransform, Vector2.zero, Vector2.zero);
            RectTransform soldiersContent = CreateScrollList("SoldiersScroll", soldiersPage, uiLayer, new Vector2(0f, 0f), new Vector2(0f, -84f));
            PersonnelRow soldierRow = CreatePersonnelRow("SoldierRowTemplate", soldiersContent, uiLayer, font, rowColor,
                "RENOMMER", SecondaryButtonColor, "RENVOYER", DemolishButtonColor, 96f, 20, "PROMOTION", PromotionButtonColor,
                "FICHE", MenuButtonColor);
            Text soldiersLine = CreateListLine("SoldiersLineTemplate", soldiersContent, uiLayer, font);

            // --- Onglet RECRUTEMENT ---
            RectTransform recruitPage = CreateUiGroup("RecruitPage", box, uiLayer);
            CombatTestSceneBuilder.StretchInParent(recruitPage, new Vector2(30f, 30f), new Vector2(-30f, -170f));
            Text recruitHeader = CombatTestSceneBuilder.CreateUiText("RecruitHeader", recruitPage, uiLayer, font, 24, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            recruitHeader.lineSpacing = 1.15f;
            CombatTestSceneBuilder.StretchInParent(recruitHeader.rectTransform, Vector2.zero, Vector2.zero);
            RectTransform candidates = CreateUiGroup("Candidates", recruitPage, uiLayer);
            CombatTestSceneBuilder.StretchInParent(candidates, new Vector2(0f, 70f), new Vector2(0f, -116f));
            AddVerticalLayout(candidates, 8f);
            PersonnelRow candidateRow = CreatePersonnelRow("CandidateRowTemplate", candidates, uiLayer, font, rowColor,
                "RECRUTER", MenuButtonColor, null, Color.clear);
            Text candidatesLine = CreateListLine("CandidatesLineTemplate", candidates, uiLayer, font);
            Text recruitMessage = CombatTestSceneBuilder.CreateUiText("RecruitMessage", recruitPage, uiLayer, font, 24, FontStyle.Bold, TextAnchor.LowerLeft, string.Empty);
            CombatTestSceneBuilder.StretchInParent(recruitMessage.rectTransform, new Vector2(0f, 10f), Vector2.zero);

            // --- Onglet HISTORIQUE (étape 61) ---
            Button historyTab = CombatTestSceneBuilder.CreateUiButton("HistoryTab", box, uiLayer, font, new Vector2(0f, 1f),
                new Vector2(662f, -90f), new Vector2(300f, 60f), SecondaryButtonColor, "HISTORIQUE", out _, 24);
            RectTransform historyPage = CreateUiGroup("HistoryPage", box, uiLayer);
            CombatTestSceneBuilder.StretchInParent(historyPage, new Vector2(30f, 30f), new Vector2(-30f, -170f));
            Text historyHeader = CombatTestSceneBuilder.CreateUiText("HistoryHeader", historyPage, uiLayer, font, 22, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            historyHeader.lineSpacing = 1.15f;
            CombatTestSceneBuilder.StretchInParent(historyHeader.rectTransform, Vector2.zero, Vector2.zero);
            RectTransform historyContent = CreateScrollList("HistoryScroll", historyPage, uiLayer, new Vector2(0f, 0f), new Vector2(0f, -84f));
            Text historyTitleLine = CreateListLine("HistoryTitleTemplate", historyContent, uiLayer, font);
            Text historyLine = CreateListLine("HistoryLineTemplate", historyContent, uiLayer, font);
            historyLine.fontSize = 20;
            historyLine.horizontalOverflow = HorizontalWrapMode.Wrap;
            historyLine.GetComponent<LayoutElement>().preferredHeight = 62f;
            historyPage.gameObject.SetActive(false);

            // --- Fenêtre de validation (renommer, renvoyer), par-dessus la fenêtre ---
            var dialog = new GameObject("PersonnelDialog", typeof(RectTransform)) { layer = uiLayer };
            var dialogRect = (RectTransform)dialog.transform;
            dialogRect.SetParent(windowRect, false);
            CombatTestSceneBuilder.StretchInParent(dialogRect, Vector2.zero, Vector2.zero);
            dialog.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.5f);
            RectTransform dialogBox = CombatTestSceneBuilder.CreateUiPanel("PersonnelDialogBox", dialogRect, uiLayer, center, Vector2.zero, new Vector2(820f, 340f), OverlayColor);
            Text dialogMessage = CombatTestSceneBuilder.CreateUiText("PersonnelDialogMessage", dialogBox, uiLayer, font, 26, FontStyle.Normal, TextAnchor.UpperCenter, string.Empty);
            dialogMessage.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(dialogMessage.rectTransform, new Vector2(30f, 110f), new Vector2(-30f, -30f));
            InputField nameInput = CreateInputField("NameInput", dialogBox, uiLayer, font, new Vector2(0f, 10f), new Vector2(560f, 60f), "Nom du soldat");
            Button dialogConfirm = CombatTestSceneBuilder.CreateUiButton("PersonnelDialogConfirm", dialogBox, uiLayer, font, new Vector2(0.5f, 0f),
                new Vector2(-150f, 24f), new Vector2(260f, 66f), MenuButtonColor, "VALIDER", out _, 26);
            Button dialogCancel = CombatTestSceneBuilder.CreateUiButton("PersonnelDialogCancel", dialogBox, uiLayer, font, new Vector2(0.5f, 0f),
                new Vector2(150f, 24f), new Vector2(260f, 66f), SecondaryButtonColor, "ANNULER", out _, 26);
            dialog.SetActive(false);

            // --- Fenêtre de promotion (étape 34) : choix d'une compétence, active ou passive ---
            var promotion = new GameObject("PromotionDialog", typeof(RectTransform)) { layer = uiLayer };
            var promotionRect = (RectTransform)promotion.transform;
            promotionRect.SetParent(windowRect, false);
            CombatTestSceneBuilder.StretchInParent(promotionRect, Vector2.zero, Vector2.zero);
            promotion.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.5f);
            // Étape 37 : plus grande, pour la description des deux choix de l'arbre (spécialisation comprise).
            RectTransform promotionBox = CombatTestSceneBuilder.CreateUiPanel("PromotionDialogBox", promotionRect, uiLayer, center, Vector2.zero,
                new Vector2(1100f, 640f), OverlayColor);
            Text promotionTitle = CombatTestSceneBuilder.CreateUiText("PromotionTitle", promotionBox, uiLayer, font, 32, FontStyle.Bold, TextAnchor.UpperCenter, "PROMOTION");
            CombatTestSceneBuilder.StretchInParent(promotionTitle.rectTransform, new Vector2(30f, 0f), new Vector2(-30f, -22f));
            Text promotionMessage = CombatTestSceneBuilder.CreateUiText("PromotionMessage", promotionBox, uiLayer, font, 22, FontStyle.Normal, TextAnchor.UpperCenter, string.Empty);
            promotionMessage.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(promotionMessage.rectTransform, new Vector2(40f, 190f), new Vector2(-40f, -76f));
            Button activeChoice = CombatTestSceneBuilder.CreateUiButton("ActiveChoiceButton", promotionBox, uiLayer, font, new Vector2(0.5f, 0f),
                new Vector2(-245f, 100f), new Vector2(460f, 80f), MenuButtonColor, "ACTIVE", out _, 24);
            Button passiveChoice = CombatTestSceneBuilder.CreateUiButton("PassiveChoiceButton", promotionBox, uiLayer, font, new Vector2(0.5f, 0f),
                new Vector2(245f, 100f), new Vector2(460f, 80f), MenuButtonColor, "PASSIVE", out _, 24);
            Button promotionLater = CombatTestSceneBuilder.CreateUiButton("PromotionLaterButton", promotionBox, uiLayer, font, new Vector2(0.5f, 0f),
                new Vector2(0f, 22f), new Vector2(260f, 60f), SecondaryButtonColor, "PLUS TARD", out _, 22);
            promotion.SetActive(false);

            SoldierSheetHud sheet = BuildSoldierSheet(root, windowRect, uiLayer, font, settings);

            recruitPage.gameObject.SetActive(false);
            window.SetActive(false);

            PersonnelHud personnel = root.gameObject.AddComponent<PersonnelHud>();
            personnel.Configure(settings, clock, openButton, window, close, soldiersTab, recruitTab, SecondaryButtonColor, ActiveSpeedColor,
                soldiersPage.gameObject, recruitPage.gameObject);
            personnel.ConfigureLists(soldiersHeader, soldiersContent, soldierRow, soldiersLine, recruitHeader, candidates, candidateRow, candidatesLine, recruitMessage);
            personnel.ConfigureHistory(historyTab, historyPage.gameObject, historyHeader, historyContent, historyTitleLine, historyLine);
            personnel.ConfigureDialog(dialog, dialogMessage, nameInput, dialogConfirm, dialogCancel);
            personnel.ConfigurePromotion(promotion, promotionMessage, activeChoice, passiveChoice, promotionLater);
            personnel.ConfigureSheet(sheet);
            return personnel;
        }

        /// <summary>
        /// Fiche du soldat (étape 37), par-dessus la fenêtre PERSONNEL : identité et caractéristiques à gauche, arbre de compétences
        /// à droite (cases créées à l'ouverture d'après un modèle), détail de la compétence cliquée et bouton CHOISIR en bas.
        /// </summary>
        private static SoldierSheetHud BuildSoldierSheet(Transform root, RectTransform windowRect, int uiLayer, Font font, CampaignSettings settings)
        {
            var center = new Vector2(0.5f, 0.5f);
            var topLeft = new Vector2(0f, 1f);
            var sheetRoot = new GameObject("SoldierSheet", typeof(RectTransform)) { layer = uiLayer };
            var sheetRect = (RectTransform)sheetRoot.transform;
            sheetRect.SetParent(windowRect, false);
            CombatTestSceneBuilder.StretchInParent(sheetRect, Vector2.zero, Vector2.zero);
            sheetRoot.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);
            RectTransform box = CombatTestSceneBuilder.CreateUiPanel("SoldierSheetBox", sheetRect, uiLayer, center, Vector2.zero,
                new Vector2(1500f, 920f), OverlayColor);

            Text title = CombatTestSceneBuilder.CreateUiText("SheetTitle", box, uiLayer, font, 34, FontStyle.Bold, TextAnchor.UpperLeft, "FICHE");
            CombatTestSceneBuilder.StretchInParent(title.rectTransform, new Vector2(30f, 0f), new Vector2(-520f, -24f));
            Button close = CombatTestSceneBuilder.CreateUiButton("SheetCloseButton", box, uiLayer, font, new Vector2(1f, 1f),
                new Vector2(-24f, -20f), new Vector2(200f, 56f), SecondaryButtonColor, "FERMER", out _, 22);
            // Outil de test provisoire (à retirer avec SoldierSheetHud.ConfigureDebugXp) : +10 XP au soldat.
            Button debugXp = CombatTestSceneBuilder.CreateUiButton("DebugXpButton", box, uiLayer, font, new Vector2(1f, 1f),
                new Vector2(-240f, -20f), new Vector2(250f, 56f), DebugButtonColor, "+10 XP (TEST)", out _, 22);

            // Colonne de gauche : identité, caractéristiques, équipement, compétences de la classe.
            Text info = CombatTestSceneBuilder.CreateUiText("SheetInfo", box, uiLayer, font, 20, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
            info.lineSpacing = 1.05f;
            info.rectTransform.anchorMin = Vector2.zero;
            info.rectTransform.anchorMax = new Vector2(0f, 1f);
            info.rectTransform.pivot = topLeft;
            info.rectTransform.offsetMin = new Vector2(30f, 30f);
            info.rectTransform.offsetMax = new Vector2(470f, -96f);

            // Arbre : à droite, sous le titre.
            var treeArea = new GameObject("SkillTreeArea", typeof(RectTransform)) { layer = uiLayer };
            var treeRect = (RectTransform)treeArea.transform;
            treeRect.SetParent(box, false);
            treeRect.anchorMin = topLeft;
            treeRect.anchorMax = topLeft;
            treeRect.pivot = topLeft;
            treeRect.anchoredPosition = new Vector2(500f, -96f);
            treeRect.sizeDelta = new Vector2(970f, 560f);

            // Modèle d'une case : bouton coloré selon l'état, texte sur deux ou trois lignes, cadre clair quand elle est choisie.
            Button node = CombatTestSceneBuilder.CreateUiButton("SkillNodeTemplate", treeRect, uiLayer, font, topLeft, Vector2.zero,
                new Vector2(200f, 90f), new Color(0.22f, 0.23f, 0.26f, 1f), "Compétence", out Text nodeLabel, 17);
            nodeLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            nodeLabel.rectTransform.offsetMin = new Vector2(6f, 4f);
            nodeLabel.rectTransform.offsetMax = new Vector2(-6f, -4f);
            Outline outline = node.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(1f, 0.95f, 0.7f, 1f);
            outline.effectDistance = new Vector2(4f, -4f);
            outline.enabled = false;
            Text rankLabel = CombatTestSceneBuilder.CreateUiText("RankLabelTemplate", treeRect, uiLayer, font, 19, FontStyle.Normal, TextAnchor.MiddleLeft, "Grade");
            rankLabel.horizontalOverflow = HorizontalWrapMode.Wrap;

            // En bas à droite : détail de la compétence cliquée et bouton CHOISIR.
            Text details = CombatTestSceneBuilder.CreateUiText("SkillDetails", box, uiLayer, font, 20, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            details.horizontalOverflow = HorizontalWrapMode.Wrap;
            details.rectTransform.anchorMin = Vector2.zero;
            details.rectTransform.anchorMax = Vector2.zero;
            details.rectTransform.pivot = Vector2.zero;
            details.rectTransform.anchoredPosition = new Vector2(500f, 30f);
            details.rectTransform.sizeDelta = new Vector2(690f, 200f);
            Button choose = CombatTestSceneBuilder.CreateUiButton("ChooseSkillButton", box, uiLayer, font, new Vector2(1f, 0f),
                new Vector2(-30f, 40f), new Vector2(260f, 70f), PromotionButtonColor, "CHOISIR", out _, 24);

            sheetRoot.SetActive(false);
            SoldierSheetHud sheet = root.gameObject.AddComponent<SoldierSheetHud>();
            sheet.Configure(settings, sheetRoot, close, title, info, treeRect, node, rankLabel, details, choose);
            sheet.ConfigureDebugXp(debugXp);
            return sheet;
        }

        /// <summary>
        /// Fenêtre PRÉPARATION DE L'ÉQUIPE (étape 31), cachée au départ : emplacements de l'équipe en haut,
        /// soldats à gauche, équipement du soldat choisi à droite (ou articles de l'armurerie), LANCER LA MISSION en bas.
        /// </summary>
        private static SquadPreparationHud BuildPreparationWindow(Transform root, int uiLayer, Font font, CampaignSettings settings, BaseClock clock, Button openButton,
            int slotCount)
        {
            var rowColor = new Color(0.15f, 0.16f, 0.19f, 0.95f);
            var buyColor = new Color(0.20f, 0.45f, 0.25f, 0.95f);
            var selectedSlotColor = new Color(0.40f, 0.29f, 0.08f, 0.95f); // doré sombre : le texte gris reste lisible
            const float boxWidth = 1800f;
            const float sideMargin = 30f;

            var window = new GameObject("PreparationPanel", typeof(RectTransform)) { layer = uiLayer };
            var windowRect = (RectTransform)window.transform;
            windowRect.SetParent(root, false);
            CombatTestSceneBuilder.StretchInParent(windowRect, Vector2.zero, Vector2.zero);
            window.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            RectTransform box = CombatTestSceneBuilder.CreateUiPanel("PreparationBox", windowRect, uiLayer, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(boxWidth, 960f), OverlayColor);

            Text title = CombatTestSceneBuilder.CreateUiText("PreparationTitle", box, uiLayer, font, 36, FontStyle.Bold, TextAnchor.UpperLeft, "PRÉPARATION DE L'ÉQUIPE");
            CombatTestSceneBuilder.StretchInParent(title.rectTransform, new Vector2(sideMargin, 0f), new Vector2(-sideMargin, -24f));
            Button cancel = CombatTestSceneBuilder.CreateUiButton("PreparationCancelButton", box, uiLayer, font, new Vector2(1f, 1f),
                new Vector2(-24f, -20f), new Vector2(200f, 56f), SecondaryButtonColor, "ANNULER", out _, 22);

            // Emplacements de l'équipe, côte à côte : autant que la plus grande équipe possible (étape 46), élargis au lancement s'il y en a moins.
            const float slotSpacing = 16f;
            float slotWidth = (boxWidth - 2f * sideMargin - (slotCount - 1) * slotSpacing) / slotCount;
            var slots = new Button[slotCount];
            var slotLabels = new Text[slotCount];
            for (int i = 0; i < slotCount; i++)
            {
                slots[i] = CombatTestSceneBuilder.CreateUiButton("SquadSlot" + (i + 1), box, uiLayer, font, new Vector2(0f, 1f),
                    new Vector2(sideMargin + i * (slotWidth + slotSpacing), -96f), new Vector2(slotWidth, 150f), rowColor, "—", out Text slotLabel, 21);
                slotLabel.fontStyle = FontStyle.Normal;
                slotLabel.alignment = TextAnchor.UpperLeft;
                slotLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
                CombatTestSceneBuilder.StretchInParent(slotLabel.rectTransform, new Vector2(16f, 12f), new Vector2(-16f, -12f));
                slotLabels[i] = slotLabel;
            }

            // Gauche : soldats.
            RectTransform soldiersPanel = CombatTestSceneBuilder.CreateUiPanel("PreparationSoldiersPanel", box, uiLayer, new Vector2(0f, 1f),
                new Vector2(sideMargin, -266f), new Vector2(700f, 560f), new Color(1f, 1f, 1f, 0.03f));
            Text soldiersTitle = CombatTestSceneBuilder.CreateUiText("PreparationSoldiersTitle", soldiersPanel, uiLayer, font, 24, FontStyle.Bold, TextAnchor.UpperLeft, "SOLDATS");
            CombatTestSceneBuilder.StretchInParent(soldiersTitle.rectTransform, new Vector2(16f, 0f), new Vector2(-16f, -12f));
            RectTransform soldiersContent = CreateScrollList("PreparationSoldiersScroll", soldiersPanel, uiLayer, new Vector2(8f, 8f), new Vector2(-8f, -52f));
            PersonnelRow soldierRow = CreatePersonnelRow("PreparationSoldierRowTemplate", soldiersContent, uiLayer, font, rowColor,
                "CHOISIR", MenuButtonColor, null, Color.clear, 64f, 20);
            Text soldiersLine = CreateListLine("PreparationSoldiersLineTemplate", soldiersContent, uiLayer, font);

            // Droite : équipement du soldat de l'emplacement choisi, ou articles de l'armurerie.
            RectTransform equipmentPanel = CombatTestSceneBuilder.CreateUiPanel("PreparationEquipmentPanel", box, uiLayer, new Vector2(1f, 1f),
                new Vector2(-sideMargin, -266f), new Vector2(boxWidth - 2f * sideMargin - 700f - 16f, 560f), new Color(1f, 1f, 1f, 0.03f));
            Text equipmentHeader = CombatTestSceneBuilder.CreateUiText("PreparationEquipmentHeader", equipmentPanel, uiLayer, font, 22, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            equipmentHeader.lineSpacing = 1.1f;
            CombatTestSceneBuilder.StretchInParent(equipmentHeader.rectTransform, new Vector2(16f, 0f), new Vector2(-16f, -12f));
            RectTransform equipmentContent = CreateScrollList("PreparationEquipmentScroll", equipmentPanel, uiLayer, new Vector2(8f, 76f), new Vector2(-8f, -82f));
            PersonnelRow equipmentRow = CreatePersonnelRow("PreparationEquipmentRowTemplate", equipmentContent, uiLayer, font, rowColor,
                "ÉQUIPER", MenuButtonColor, "ACHETER", buyColor, 64f, 20);
            Text equipmentLine = CreateListLine("PreparationEquipmentLineTemplate", equipmentContent, uiLayer, font);
            Text message = CombatTestSceneBuilder.CreateUiText("PreparationMessage", equipmentPanel, uiLayer, font, 20, FontStyle.Bold, TextAnchor.MiddleLeft, string.Empty);
            message.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(message.rectTransform, new Vector2(16f, 8f), new Vector2(-330f, -490f));
            Button back = CombatTestSceneBuilder.CreateUiButton("PreparationBackButton", equipmentPanel, uiLayer, font, new Vector2(1f, 0f),
                new Vector2(-10f, 12f), new Vector2(300f, 54f), SecondaryButtonColor, "RETOUR", out Text backLabel, 20);

            // Bas : informations et lancement.
            Text info = CombatTestSceneBuilder.CreateUiText("PreparationInfo", box, uiLayer, font, 22, FontStyle.Normal, TextAnchor.MiddleLeft, string.Empty);
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(info.rectTransform, new Vector2(sideMargin, 24f), new Vector2(-520f, -846f));
            Button launchMission = CombatTestSceneBuilder.CreateUiButton("LaunchMissionButton", box, uiLayer, font, new Vector2(1f, 0f),
                new Vector2(-sideMargin, 24f), new Vector2(460f, 84f), MenuButtonColor, "LANCER LA MISSION", out _, 30);

            window.SetActive(false);

            SquadPreparationHud preparation = root.gameObject.AddComponent<SquadPreparationHud>();
            preparation.Configure(settings, clock, openButton, window, cancel, launchMission, info, slots, slotLabels, rowColor, selectedSlotColor);
            preparation.ConfigureLists(soldiersContent, soldierRow, soldiersLine, equipmentHeader, equipmentContent, equipmentRow, equipmentLine,
                message, back, backLabel);
            return preparation;
        }

        /// <summary>
        /// Fenêtre PORTE DES ÉTOILES (étape 32), cachée au départ : destinations à gauche, destination choisie à droite
        /// (désignation, description, adresse en 7 symboles dessinés), PRÉPARER L'ÉQUIPE en bas.
        /// </summary>
        private static GateScreenHud BuildGateWindow(Transform root, int uiLayer, Font font, CampaignSettings settings, BaseClock clock,
            Button openButton, SquadPreparationHud preparation)
        {
            var rowColor = new Color(0.15f, 0.16f, 0.19f, 0.95f);
            var glyphColor = new Color(0.86f, 0.80f, 0.62f);
            const float boxWidth = 1500f;
            const float sideMargin = 30f;
            const float listWidth = 440f;

            var window = new GameObject("GatePanel", typeof(RectTransform)) { layer = uiLayer };
            var windowRect = (RectTransform)window.transform;
            windowRect.SetParent(root, false);
            CombatTestSceneBuilder.StretchInParent(windowRect, Vector2.zero, Vector2.zero);
            window.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            RectTransform box = CombatTestSceneBuilder.CreateUiPanel("GateBox", windowRect, uiLayer, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(boxWidth, 860f), OverlayColor);

            Text title = CombatTestSceneBuilder.CreateUiText("GateTitle", box, uiLayer, font, 36, FontStyle.Bold, TextAnchor.UpperLeft, "PORTE DES ÉTOILES");
            CombatTestSceneBuilder.StretchInParent(title.rectTransform, new Vector2(sideMargin, 0f), new Vector2(-sideMargin, -24f));
            Button close = CombatTestSceneBuilder.CreateUiButton("GateCloseButton", box, uiLayer, font, new Vector2(1f, 1f),
                new Vector2(-24f, -20f), new Vector2(200f, 56f), SecondaryButtonColor, "FERMER", out _, 22);

            // Gauche : destinations.
            RectTransform listPanel = CombatTestSceneBuilder.CreateUiPanel("GateDestinationsPanel", box, uiLayer, new Vector2(0f, 1f),
                new Vector2(sideMargin, -100f), new Vector2(listWidth, 620f), new Color(1f, 1f, 1f, 0.03f));
            Text listTitle = CombatTestSceneBuilder.CreateUiText("GateDestinationsTitle", listPanel, uiLayer, font, 24, FontStyle.Bold, TextAnchor.UpperLeft, "DESTINATIONS");
            CombatTestSceneBuilder.StretchInParent(listTitle.rectTransform, new Vector2(16f, 0f), new Vector2(-16f, -12f));
            RectTransform destinationsContent = CreateScrollList("GateDestinationsScroll", listPanel, uiLayer, new Vector2(8f, 8f), new Vector2(-8f, -52f));
            PersonnelRow destinationRow = CreatePersonnelRow("GateDestinationRowTemplate", destinationsContent, uiLayer, font, rowColor,
                "CHOISIR", MenuButtonColor, null, Color.clear, 64f, 24);

            // Droite : destination choisie.
            float detailWidth = boxWidth - 2f * sideMargin - listWidth - 20f;
            RectTransform detail = CombatTestSceneBuilder.CreateUiPanel("GateDetailPanel", box, uiLayer, new Vector2(1f, 1f),
                new Vector2(-sideMargin, -100f), new Vector2(detailWidth, 620f), new Color(1f, 1f, 1f, 0.03f));
            Text designation = CombatTestSceneBuilder.CreateUiText("GateDesignation", detail, uiLayer, font, 40, FontStyle.Bold, TextAnchor.UpperLeft, string.Empty);
            CombatTestSceneBuilder.StretchInParent(designation.rectTransform, new Vector2(24f, 0f), new Vector2(-24f, -16f));
            Text description = CombatTestSceneBuilder.CreateUiText("GateDescription", detail, uiLayer, font, 24, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            description.horizontalOverflow = HorizontalWrapMode.Wrap;
            description.lineSpacing = 1.15f;
            CombatTestSceneBuilder.StretchInParent(description.rectTransform, new Vector2(24f, 0f), new Vector2(-24f, -80f));
            Text addressTitle = CombatTestSceneBuilder.CreateUiText("GateAddressTitle", detail, uiLayer, font, 22, FontStyle.Bold, TextAnchor.UpperLeft, "ADRESSE");
            CombatTestSceneBuilder.StretchInParent(addressTitle.rectTransform, new Vector2(24f, 0f), new Vector2(-24f, -186f));

            // 7 cases : les 6 symboles de la destination, puis le point d'origine (case dorée).
            const int cellCount = GateGlyphs.AddressLength + 1;
            const float cellSpacing = 12f;
            float cellWidth = (detailWidth - 48f - (cellCount - 1) * cellSpacing) / cellCount;
            var icons = new GlyphIcon[cellCount];
            var names = new Text[cellCount];
            for (int i = 0; i < cellCount; i++)
            {
                bool origin = i == cellCount - 1;
                float x = 24f + i * (cellWidth + cellSpacing);
                RectTransform cell = CombatTestSceneBuilder.CreateUiPanel("GlyphCell" + (i + 1), detail, uiLayer, new Vector2(0f, 1f),
                    new Vector2(x, -222f), new Vector2(cellWidth, cellWidth),
                    origin ? new Color(0.30f, 0.22f, 0.06f, 0.95f) : new Color(0.08f, 0.10f, 0.13f, 0.95f));
                GlyphIcon icon = GateDialingBuilder.CreateGlyphIcon("GlyphIcon", cell, uiLayer, glyphColor);
                CombatTestSceneBuilder.StretchInParent(icon.rectTransform, Vector2.zero, Vector2.zero);
                icons[i] = icon;

                Text glyphName = CombatTestSceneBuilder.CreateUiText("GlyphName" + (i + 1), detail, uiLayer, font, 18, FontStyle.Normal, TextAnchor.UpperCenter, string.Empty);
                glyphName.horizontalOverflow = HorizontalWrapMode.Wrap;
                PlaceText(glyphName, new Vector2(0f, 1f), new Vector2(x, -222f - cellWidth - 8f), new Vector2(cellWidth, 60f));
                names[i] = glyphName;
            }

            Text message = CombatTestSceneBuilder.CreateUiText("GateMessage", detail, uiLayer, font, 22, FontStyle.Normal, TextAnchor.LowerLeft, string.Empty);
            message.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(message.rectTransform, new Vector2(24f, 20f), new Vector2(-24f, 0f));

            Button confirm = CombatTestSceneBuilder.CreateUiButton("GateConfirmButton", box, uiLayer, font, new Vector2(1f, 0f),
                new Vector2(-sideMargin, 30f), new Vector2(460f, 84f), MenuButtonColor, "PRÉPARER L'ÉQUIPE", out _, 30);

            // Étape 51 : sonde envoyée avant l'équipe.
            Button probe = CombatTestSceneBuilder.CreateUiButton("GateProbeButton", box, uiLayer, font, new Vector2(1f, 0f),
                new Vector2(-sideMargin - 480f, 30f), new Vector2(400f, 84f), SecondaryButtonColor, "ENVOYER UNE SONDE", out Text probeLabel, 26);

            window.SetActive(false);

            GateScreenHud gate = root.gameObject.AddComponent<GateScreenHud>();
            gate.ConfigureProbe(probe, probeLabel);
            gate.Configure(settings, clock, openButton, window, close, confirm, preparation);
            gate.ConfigureDetails(destinationsContent, destinationRow, designation, description, icons, names, message);
            return gate;
        }

        /// <summary>Objet d'interface vide (un simple rectangle), pour regrouper d'autres éléments.</summary>
        private static RectTransform CreateUiGroup(string name, Transform parent, int uiLayer)
        {
            var group = new GameObject(name, typeof(RectTransform)) { layer = uiLayer };
            var rect = (RectTransform)group.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>Range les enfants les uns sous les autres, sur toute la largeur, chacun à sa hauteur préférée.</summary>
        private static void AddVerticalLayout(RectTransform rect, float spacing)
        {
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
        }

        /// <summary>
        /// Liste défilante (molette ou barre à droite) étirée sur son parent avec des marges.
        /// Retourne le contenu, où ajouter les lignes : il grandit avec elles.
        /// </summary>
        internal static RectTransform CreateScrollList(string name, Transform parent, int uiLayer, Vector2 offsetMin, Vector2 offsetMax)
        {
            const float scrollbarWidth = 16f;
            RectTransform scroll = CreateUiGroup(name, parent, uiLayer);
            CombatTestSceneBuilder.StretchInParent(scroll, offsetMin, offsetMax);
            scroll.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.25f); // capte la molette

            RectTransform viewport = CreateUiGroup("Viewport", scroll, uiLayer);
            CombatTestSceneBuilder.StretchInParent(viewport, new Vector2(8f, 8f), new Vector2(-scrollbarWidth - 12f, -8f));
            viewport.gameObject.AddComponent<RectMask2D>();

            RectTransform content = CreateUiGroup("Content", viewport, uiLayer);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            AddVerticalLayout(content, 6f);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Barre de défilement à droite.
            RectTransform bar = CreateUiGroup("Scrollbar", scroll, uiLayer);
            bar.anchorMin = new Vector2(1f, 0f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(1f, 0.5f);
            bar.sizeDelta = new Vector2(scrollbarWidth, -16f);
            bar.anchoredPosition = new Vector2(-6f, 0f);
            bar.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.08f);
            RectTransform slidingArea = CreateUiGroup("SlidingArea", bar, uiLayer);
            CombatTestSceneBuilder.StretchInParent(slidingArea, Vector2.zero, Vector2.zero);
            RectTransform handle = CreateUiGroup("Handle", slidingArea, uiLayer);
            CombatTestSceneBuilder.StretchInParent(handle, Vector2.zero, Vector2.zero);
            Image handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.color = new Color(1f, 1f, 1f, 0.35f);
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };

            var scrollRect = scroll.gameObject.AddComponent<ScrollRect>();
            scrollRect.content = content;
            scrollRect.viewport = viewport;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.inertia = false;
            scrollRect.scrollSensitivity = 40f;
            scrollRect.verticalScrollbar = scrollbar;
            scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return content;
        }

        /// <summary>Modèle de ligne de liste : texte à gauche, un ou deux boutons à droite (secondLabel null : un seul bouton).</summary>
        internal static PersonnelRow CreatePersonnelRow(string name, Transform parent, int uiLayer, Font font, Color color,
            string firstLabel, Color firstColor, string secondLabel, Color secondColor, float height = 52f, int fontSize = 22,
            string thirdLabel = null, Color thirdColor = default, string fourthLabel = null, Color fourthColor = default)
        {
            RectTransform row = CombatTestSceneBuilder.CreateUiPanel(name, parent, uiLayer, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1200f, height), color);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            Text label = CombatTestSceneBuilder.CreateUiText("Label", row, uiLayer, font, fontSize, FontStyle.Normal, TextAnchor.MiddleLeft, "—");
            label.horizontalOverflow = HorizontalWrapMode.Wrap; // texte long : sur deux lignes plutôt que sous les boutons
            // Quatre boutons (étape 37 : FICHE) : boutons plus étroits pour laisser de la place au texte.
            bool four = fourthLabel != null && thirdLabel != null && secondLabel != null;
            float buttonWidth = four ? 150f : 180f;
            float step = buttonWidth + 10f;
            float labelRight = four ? -(10f + 4f * step) : thirdLabel != null ? -580f : secondLabel != null ? -390f : -250f;
            CombatTestSceneBuilder.StretchInParent(label.rectTransform, new Vector2(16f, 0f), new Vector2(labelRight, 0f));
            Button fourth = null;
            if (four)
            {
                // Quatrième bouton (FICHE), juste à gauche de RENOMMER ; PROMOTION reste le plus à gauche.
                fourth = CombatTestSceneBuilder.CreateUiButton("FourthButton", row, uiLayer, font, new Vector2(1f, 0.5f),
                    new Vector2(-10f - 2f * step, 0f), new Vector2(buttonWidth, 42f), fourthColor, fourthLabel, out _, 18);
            }
            Button third = null;
            if (thirdLabel != null)
            {
                // Troisième bouton à gauche des autres (PROMOTION, étape 34) ; caché quand il n'a rien à faire.
                third = CombatTestSceneBuilder.CreateUiButton("ThirdButton", row, uiLayer, font, new Vector2(1f, 0.5f),
                    new Vector2(four ? -10f - 3f * step : -390f, 0f), new Vector2(buttonWidth, 42f), thirdColor, thirdLabel, out _, 18);
            }
            Button second = null;
            float firstX = -10f;
            if (secondLabel != null)
            {
                second = CombatTestSceneBuilder.CreateUiButton("SecondButton", row, uiLayer, font, new Vector2(1f, 0.5f),
                    new Vector2(-10f, 0f), new Vector2(buttonWidth, 42f), secondColor, secondLabel, out _, 18);
                firstX = -10f - step;
            }
            Button first = CombatTestSceneBuilder.CreateUiButton("FirstButton", row, uiLayer, font, new Vector2(1f, 0.5f),
                new Vector2(firstX, 0f), new Vector2(secondLabel != null ? buttonWidth : 220f, 42f), firstColor, firstLabel, out _, 18);
            PersonnelRow component = row.gameObject.AddComponent<PersonnelRow>();
            component.Configure(label, first, second, third, fourth);
            return component;
        }

        /// <summary>Boutons des écrans de la base, en bas : largeur, espace et nombre de places.</summary>
        private const float ScreenButtonWidth = 208f;
        private const float ScreenButtonGap = 8f;
        private const int ScreenButtonCount = 6;

        /// <summary>Bouton d'un écran de la base (index : sa place, de gauche à droite) ; la rangée est centrée en bas.</summary>
        private static Button CreateScreenButton(string name, Transform root, int uiLayer, Font font, int index, string text, out Text label)
        {
            float x = (index - (ScreenButtonCount - 1) * 0.5f) * (ScreenButtonWidth + ScreenButtonGap);
            return CombatTestSceneBuilder.CreateUiButton(name, root, uiLayer, font, new Vector2(0.5f, 0f), new Vector2(x, 30f),
                new Vector2(ScreenButtonWidth, 80f), MenuButtonColor, text, out label, 24);
        }

        /// <summary>Modèle de ligne de texte (titre de section, recrue en route, mémorial).</summary>
        private static Text CreateListLine(string name, Transform parent, int uiLayer, Font font)
        {
            Text line = CombatTestSceneBuilder.CreateUiText(name, parent, uiLayer, font, 22, FontStyle.Normal, TextAnchor.MiddleLeft, "—");
            line.gameObject.AddComponent<LayoutElement>().preferredHeight = 38f;
            return line;
        }

        /// <summary>Champ de saisie d'une ligne (fond sombre, texte d'exemple en gris quand il est vide).</summary>
        internal static InputField CreateInputField(string name, Transform parent, int uiLayer, Font font, Vector2 position, Vector2 size, string placeholderText)
        {
            RectTransform rect = CombatTestSceneBuilder.CreateUiPanel(name, parent, uiLayer, new Vector2(0.5f, 0.5f), position, size,
                new Color(0.08f, 0.09f, 0.11f, 1f));
            Text text = CombatTestSceneBuilder.CreateUiText("Text", rect, uiLayer, font, 28, FontStyle.Normal, TextAnchor.MiddleLeft, string.Empty);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(text.rectTransform, new Vector2(16f, 4f), new Vector2(-16f, -4f));
            Text placeholder = CombatTestSceneBuilder.CreateUiText("Placeholder", rect, uiLayer, font, 28, FontStyle.Italic, TextAnchor.MiddleLeft, placeholderText);
            placeholder.color = CombatTestSceneBuilder.HintTextColor;
            CombatTestSceneBuilder.StretchInParent(placeholder.rectTransform, new Vector2(16f, 4f), new Vector2(-16f, -4f));
            var input = rect.gameObject.AddComponent<InputField>();
            input.targetGraphic = rect.GetComponent<Image>();
            input.textComponent = text;
            input.placeholder = placeholder;
            input.lineType = InputField.LineType.SingleLine;
            input.characterLimit = CampaignRecruitment.MaxNameLength;
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            return input;
        }

        // ------------------------------------------------------------------
        // Outils communs
        // ------------------------------------------------------------------

        private static void CreateCamera()
        {
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = BackgroundColor;
        }

        private static Transform CreateCanvas(string name, out Font font, out int uiLayer)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            font = Resources.GetBuiltinResource<Font>(CombatTestSceneBuilder.BuiltinFontName);
            if (font == null)
            {
                throw new InvalidOperationException("Police intégrée introuvable : " + CombatTestSceneBuilder.BuiltinFontName);
            }
            uiLayer = LayerMask.NameToLayer("UI");

            var canvasObject = new GameObject(name, typeof(RectTransform)) { layer = uiLayer };
            canvasObject.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = CombatTestSceneBuilder.HudReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // étape 127 : tout tient à l'écran, quel que soit son format
            canvasObject.AddComponent<GraphicRaycaster>();
            return canvasObject.transform;
        }

        private static void PlaceText(Text text, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void EnsureFolder(string scenePath)
        {
            string folder = Path.GetDirectoryName(scenePath).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));
            }
        }

        private static void SaveScene(UnityEngine.SceneManagement.Scene scene, string path)
        {
            if (!EditorSceneManager.SaveScene(scene, path))
            {
                throw new InvalidOperationException("Impossible d'enregistrer la scène " + path);
            }
            Debug.Log(LogPrefix + "Scène créée : " + path);
        }

        /// <summary>Met la scène à cette position dans la liste de build (ajoutée si absente, déplacée sinon).</summary>
        private static void PlaceSceneInBuildSettings(string scenePath, int index)
        {
            // Une scène régénérée a un nouvel identifiant (GUID) : Unity ne voit pas le changement si l'entrée est remplacée
            // en une fois. On retire d'abord l'ancienne entrée (première affectation), puis on ajoute la nouvelle.
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.RemoveAll(buildScene => buildScene.path == scenePath) > 0)
            {
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            var sceneGuid = new GUID(AssetDatabase.AssetPathToGUID(scenePath));
            scenes.Insert(Mathf.Clamp(index, 0, scenes.Count), new EditorBuildSettingsScene(sceneGuid, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
