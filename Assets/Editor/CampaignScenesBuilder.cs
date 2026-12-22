using System;
using System.Collections.Generic;
using System.IO;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Campaign;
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
        private static readonly Color ActiveSpeedColor = new Color(0.85f, 0.62f, 0.18f, 0.95f);

        /// <summary>Soldats de départ (validé le 2026-12-22) : un de chaque classe, plus un Soldat (Assaut éclair) et un Scientifique.</summary>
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

                string mapPath = CombatTestSceneBuilder.MapPath;
                int squadSize = MapLayout.Parse(File.ReadAllLines(mapPath), mapPath).SoldierStarts.Count;
                CampaignSettings settings = GetOrCreateSettings(classes, squadSize);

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
                    BuildBase(settings);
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
                AssetDatabase.SaveAssets();
                return;
            }
            settings.SetRooms(rooms);
            EditorUtility.SetDirty(settings);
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
            title.rectTransform.anchoredPosition = new Vector2(0f, 300f);

            var center = new Vector2(0.5f, 0.5f);
            var buttonSize = new Vector2(520f, 84f);
            Button continueButton = CombatTestSceneBuilder.CreateUiButton("ContinueButton", root, uiLayer, font, center, new Vector2(0f, 110f), buttonSize, MenuButtonColor, "CONTINUER", out _);
            Button newGameButton = CombatTestSceneBuilder.CreateUiButton("NewGameButton", root, uiLayer, font, center, new Vector2(0f, 10f), buttonSize, MenuButtonColor, "NOUVELLE PARTIE", out _);
            Button loadButton = CombatTestSceneBuilder.CreateUiButton("LoadButton", root, uiLayer, font, center, new Vector2(0f, -90f), buttonSize, MenuButtonColor, "CHARGER", out _);
            Button quitButton = CombatTestSceneBuilder.CreateUiButton("QuitButton", root, uiLayer, font, center, new Vector2(0f, -190f), buttonSize, SecondaryButtonColor, "QUITTER", out _);

            // Emplacements de sauvegarde : fenêtre par-dessus le menu, cachée au départ.
            var slotPanel = new GameObject("SlotPanel", typeof(RectTransform)) { layer = uiLayer };
            var slotRect = (RectTransform)slotPanel.transform;
            slotRect.SetParent(root, false);
            CombatTestSceneBuilder.StretchInParent(slotRect, Vector2.zero, Vector2.zero);
            slotPanel.AddComponent<Image>().color = OverlayColor;

            Text slotTitle = CombatTestSceneBuilder.CreateUiText("SlotTitle", slotRect, uiLayer, font, 48, FontStyle.Bold, TextAnchor.MiddleCenter, "EMPLACEMENTS");
            slotTitle.rectTransform.anchoredPosition = new Vector2(0f, 260f);

            int slotCount = settings.SaveSlotCount;
            var slotButtons = new Button[slotCount];
            var slotLabels = new Text[slotCount];
            for (int i = 0; i < slotCount; i++)
            {
                slotButtons[i] = CombatTestSceneBuilder.CreateUiButton("SlotButton_" + (i + 1), slotRect, uiLayer, font, center,
                    new Vector2(0f, 140f - i * 110f), new Vector2(1100f, 90f), SecondaryButtonColor, "Emplacement " + (i + 1), out slotLabels[i], 30);
                slotLabels[i].fontStyle = FontStyle.Normal;
            }

            Text message = CombatTestSceneBuilder.CreateUiText("MessageLabel", slotRect, uiLayer, font, 26, FontStyle.Normal, TextAnchor.MiddleCenter, string.Empty);
            message.color = new Color(1f, 0.8f, 0.4f);
            message.rectTransform.anchoredPosition = new Vector2(0f, 140f - slotCount * 110f);
            Button slotBack = CombatTestSceneBuilder.CreateUiButton("SlotBackButton", slotRect, uiLayer, font, center,
                new Vector2(0f, 40f - slotCount * 110f - 60f), new Vector2(360f, 80f), MenuButtonColor, "RETOUR", out _);
            slotPanel.SetActive(false);

            root.gameObject.AddComponent<MainMenuView>().Configure(settings, continueButton, newGameButton, loadButton, quitButton,
                slotPanel, slotTitle, slotButtons, slotLabels, slotBack, message);

            SaveScene(scene, MainMenuScenePath);
        }

        // ------------------------------------------------------------------
        // Base : vue 3D isométrique (étape 27) et panneaux d'information
        // ------------------------------------------------------------------

        private static void BuildBase(CampaignSettings settings)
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
            PlaceText(squad, new Vector2(0.5f, 1f), new Vector2(0f, -margin - 96f), new Vector2(1000f, 36f));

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

            // Gauche : soldats.
            RectTransform soldiersPanel = CombatTestSceneBuilder.CreateUiPanel("SoldiersPanel", root, uiLayer, new Vector2(0f, 1f),
                new Vector2(margin, -margin - 286f), new Vector2(520f, 330f), panelColor);
            Text soldiersTitle = CombatTestSceneBuilder.CreateUiText("SoldiersTitle", soldiersPanel, uiLayer, font, 26, FontStyle.Bold, TextAnchor.UpperLeft, "SOLDATS");
            CombatTestSceneBuilder.StretchInParent(soldiersTitle.rectTransform, new Vector2(22f, 0f), new Vector2(-22f, -14f));
            Text soldiers = CombatTestSceneBuilder.CreateUiText("SoldiersLabel", soldiersPanel, uiLayer, font, 22, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            soldiers.lineSpacing = 1.25f;
            CombatTestSceneBuilder.StretchInParent(soldiers.rectTransform, new Vector2(22f, 12f), new Vector2(-22f, -54f));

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
                "Page préc. / Page suiv.");
            floorHint.color = CombatTestSceneBuilder.HintTextColor;
            CombatTestSceneBuilder.StretchInParent(floorHint.rectTransform, new Vector2(0f, 10f), Vector2.zero);

            // Droite : fiche de la salle sélectionnée (cachée sans sélection).
            RectTransform roomPanel = CombatTestSceneBuilder.CreateUiPanel("RoomPanel", root, uiLayer, new Vector2(1f, 1f),
                new Vector2(-margin, -margin - 166f), new Vector2(430f, 330f), panelColor);
            Text roomTitle = CombatTestSceneBuilder.CreateUiText("RoomTitle", roomPanel, uiLayer, font, 26, FontStyle.Bold, TextAnchor.UpperLeft, string.Empty);
            CombatTestSceneBuilder.StretchInParent(roomTitle.rectTransform, new Vector2(22f, 0f), new Vector2(-22f, -14f));
            Text roomDetails = CombatTestSceneBuilder.CreateUiText("RoomDetails", roomPanel, uiLayer, font, 21, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            roomDetails.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(roomDetails.rectTransform, new Vector2(22f, 80f), new Vector2(-22f, -54f));
            Button demolish = CombatTestSceneBuilder.CreateUiButton("DemolishButton", roomPanel, uiLayer, font, new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(390f, 54f), DemolishButtonColor, "DÉMOLIR", out Text demolishLabel, 22);

            // Bas, à droite : rapport de la dernière mission.
            RectTransform reportPanel = CombatTestSceneBuilder.CreateUiPanel("ReportPanel", root, uiLayer, new Vector2(1f, 0f),
                new Vector2(-margin, margin + 40f), new Vector2(620f, 130f), panelColor);
            Text reportTitle = CombatTestSceneBuilder.CreateUiText("ReportTitle", reportPanel, uiLayer, font, 22, FontStyle.Bold, TextAnchor.UpperLeft, "RAPPORT");
            CombatTestSceneBuilder.StretchInParent(reportTitle.rectTransform, new Vector2(20f, 0f), new Vector2(-20f, -12f));
            Text report = CombatTestSceneBuilder.CreateUiText("ReportLabel", reportPanel, uiLayer, font, 21, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            report.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(report.rectTransform, new Vector2(20f, 10f), new Vector2(-20f, -46f));
            Text save = CombatTestSceneBuilder.CreateUiText("SaveLabel", root, uiLayer, font, 20, FontStyle.Normal, TextAnchor.LowerRight, string.Empty);
            save.color = CombatTestSceneBuilder.HintTextColor;
            PlaceText(save, new Vector2(1f, 0f), new Vector2(-margin, margin), new Vector2(700f, 32f));

            // Bas, à gauche : retour au menu.
            Button menu = CombatTestSceneBuilder.CreateUiButton("MainMenuButton", root, uiLayer, font, new Vector2(0f, 0f),
                new Vector2(margin, margin), new Vector2(320f, 70f), SecondaryButtonColor, "MENU PRINCIPAL", out _, 24);

            // Gauche, sous les soldats : vitesse du temps (étape 28).
            RectTransform clockPanel = CombatTestSceneBuilder.CreateUiPanel("ClockPanel", root, uiLayer, new Vector2(0f, 1f),
                new Vector2(margin, -margin - 632f), new Vector2(520f, 76f), panelColor);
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
                new Vector2(margin, -margin - 724f), new Vector2(520f, 210f), panelColor);
            Text projectsTitle = CombatTestSceneBuilder.CreateUiText("ProjectsTitle", projectsPanel, uiLayer, font, 24, FontStyle.Bold, TextAnchor.UpperLeft, "CHANTIERS");
            CombatTestSceneBuilder.StretchInParent(projectsTitle.rectTransform, new Vector2(22f, 0f), new Vector2(-22f, -12f));
            Text projects = CombatTestSceneBuilder.CreateUiText("ProjectsLabel", projectsPanel, uiLayer, font, 20, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            projects.verticalOverflow = VerticalWrapMode.Truncate;
            CombatTestSceneBuilder.StretchInParent(projects.rectTransform, new Vector2(22f, 56f), new Vector2(-22f, -48f));
            Text projectMessage = CombatTestSceneBuilder.CreateUiText("ProjectMessage", projectsPanel, uiLayer, font, 20, FontStyle.Bold, TextAnchor.LowerLeft, string.Empty);
            CombatTestSceneBuilder.StretchInParent(projectMessage.rectTransform, new Vector2(22f, 8f), new Vector2(-22f, 0f));

            // Bas, au milieu : CONSTRUIRE et la liste des constructions (cachée), au-dessus.
            Button build = CombatTestSceneBuilder.CreateUiButton("BuildButton", root, uiLayer, font, new Vector2(0.5f, 0f),
                new Vector2(0f, margin), new Vector2(380f, 80f), MenuButtonColor, "CONSTRUIRE", out Text buildLabel, 30);
            Text buildHint = CombatTestSceneBuilder.CreateUiText("BuildHint", root, uiLayer, font, 20, FontStyle.Normal, TextAnchor.LowerCenter, string.Empty);
            buildHint.color = CombatTestSceneBuilder.HintTextColor;
            PlaceText(buildHint, new Vector2(0.5f, 0f), new Vector2(0f, margin + 88f), new Vector2(900f, 30f));
            RectTransform buildList = CombatTestSceneBuilder.CreateUiPanel("BuildListPanel", root, uiLayer, new Vector2(0.5f, 0f),
                new Vector2(0f, margin + 126f), new Vector2(600f, 360f), OverlayColor);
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

            root.gameObject.AddComponent<BaseScreenView>().Configure(settings, date, budget, baseStats, soldiers, report, squad, save, launch, menu,
                clock, construction);
            root.gameObject.AddComponent<BaseFloorHud>().Configure(floors, floorLabel, upButton, downButton);
            root.gameObject.AddComponent<RoomDetailsHud>().Configure(selection, roomPanel.gameObject, roomTitle, roomDetails,
                settings, construction, demolish, demolishLabel);
            root.gameObject.AddComponent<ClockHud>().Configure(clock, speedButtons, SecondaryButtonColor, ActiveSpeedColor);
            root.gameObject.AddComponent<ProjectsHud>().Configure(clock, construction, baseView, projects, projectMessage);
            root.gameObject.AddComponent<BuildMenuHud>().Configure(settings, construction, build, buildLabel, buildList.gameObject,
                entriesRect, entryTemplate, buildHint);
            root.gameObject.AddComponent<ConfirmDialogHud>().Configure(construction, confirmPanel, confirmMessage, confirmButton, cancelButton);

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
            root.gameObject.AddComponent<FundingReportHud>().Configure(settings, clock, reportWindow, fundingTitle, fundingBody,
                fundingContinue, fundingContinueLabel);
            // La fenêtre de validation doit être dessinée en dernier (par-dessus les autres panneaux).
            confirmRect.SetAsLastSibling();

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                throw new InvalidOperationException("Impossible d'enregistrer la scène " + BaseScenePath);
            }
            Debug.Log(LogPrefix + "Scène créée : " + BaseScenePath);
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
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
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
