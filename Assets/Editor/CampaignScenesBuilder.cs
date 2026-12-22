using System;
using System.Collections.Generic;
using System.IO;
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
    /// Outil d'éditeur : construit les scènes de la campagne (menu principal et écran provisoire de la base)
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
            AssetDatabase.SaveAssets();
            Debug.Log(LogPrefix + "Réglages de campagne créés : " + SettingsPath);
            return settings;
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
        // Base (écran provisoire, en attendant la vue isométrique de l'étape 27)
        // ------------------------------------------------------------------

        private static void BuildBase(CampaignSettings settings)
        {
            EnsureFolder(BaseScenePath);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera();
            Transform root = CreateCanvas("BaseCanvas", out Font font, out int uiLayer);
            const float margin = 40f;

            Text title = CombatTestSceneBuilder.CreateUiText("TitleLabel", root, uiLayer, font, 46, FontStyle.Bold, TextAnchor.UpperLeft, "BASE DE COMMANDEMENT");
            PlaceText(title, new Vector2(0f, 1f), new Vector2(margin, -margin), new Vector2(800f, 60f));
            Text date = CombatTestSceneBuilder.CreateUiText("DateLabel", root, uiLayer, font, 40, FontStyle.Bold, TextAnchor.UpperCenter, "—");
            PlaceText(date, new Vector2(0.5f, 1f), new Vector2(0f, -margin), new Vector2(600f, 60f));
            Text budget = CombatTestSceneBuilder.CreateUiText("BudgetLabel", root, uiLayer, font, 40, FontStyle.Bold, TextAnchor.UpperRight, "Budget : —");
            PlaceText(budget, new Vector2(1f, 1f), new Vector2(-margin, -margin), new Vector2(700f, 60f));

            // Gauche : liste des soldats.
            RectTransform soldiersPanel = CombatTestSceneBuilder.CreateUiPanel("SoldiersPanel", root, uiLayer, new Vector2(0f, 0.5f),
                new Vector2(margin, 30f), new Vector2(820f, 620f), CombatTestSceneBuilder.HudPanelColor);
            Text soldiersTitle = CombatTestSceneBuilder.CreateUiText("SoldiersTitle", soldiersPanel, uiLayer, font, 32, FontStyle.Bold, TextAnchor.UpperLeft, "SOLDATS");
            CombatTestSceneBuilder.StretchInParent(soldiersTitle.rectTransform, new Vector2(28f, 0f), new Vector2(-28f, -22f));
            Text soldiers = CombatTestSceneBuilder.CreateUiText("SoldiersLabel", soldiersPanel, uiLayer, font, 28, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            soldiers.lineSpacing = 1.35f;
            CombatTestSceneBuilder.StretchInParent(soldiers.rectTransform, new Vector2(28f, 20f), new Vector2(-28f, -80f));

            // Droite : dernière mission et vue de la base à venir.
            RectTransform reportPanel = CombatTestSceneBuilder.CreateUiPanel("ReportPanel", root, uiLayer, new Vector2(1f, 0.5f),
                new Vector2(-margin, 30f), new Vector2(920f, 620f), CombatTestSceneBuilder.HudPanelColor);
            Text reportTitle = CombatTestSceneBuilder.CreateUiText("ReportTitle", reportPanel, uiLayer, font, 32, FontStyle.Bold, TextAnchor.UpperLeft, "RAPPORT");
            CombatTestSceneBuilder.StretchInParent(reportTitle.rectTransform, new Vector2(28f, 0f), new Vector2(-28f, -22f));
            Text report = CombatTestSceneBuilder.CreateUiText("ReportLabel", reportPanel, uiLayer, font, 28, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            report.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(report.rectTransform, new Vector2(28f, 120f), new Vector2(-28f, -80f));
            Text upcoming = CombatTestSceneBuilder.CreateUiText("UpcomingLabel", reportPanel, uiLayer, font, 24, FontStyle.Italic, TextAnchor.LowerLeft,
                "Vue 3D de la base, construction et recrutement : prochaines étapes.");
            upcoming.color = CombatTestSceneBuilder.HintTextColor;
            upcoming.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(upcoming.rectTransform, new Vector2(28f, 24f), new Vector2(-28f, -480f));

            // Bas : équipe, départ en mission, menu, sauvegarde.
            Text squad = CombatTestSceneBuilder.CreateUiText("SquadLabel", root, uiLayer, font, 28, FontStyle.Normal, TextAnchor.MiddleCenter, string.Empty);
            PlaceText(squad, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1200f, 44f));
            Button launch = CombatTestSceneBuilder.CreateUiButton("LaunchMissionButton", root, uiLayer, font, new Vector2(0.5f, 0f),
                new Vector2(0f, margin), new Vector2(560f, 96f), MenuButtonColor, "LANCER LA MISSION", out _, 34);
            Button menu = CombatTestSceneBuilder.CreateUiButton("MainMenuButton", root, uiLayer, font, new Vector2(0f, 0f),
                new Vector2(margin, margin), new Vector2(360f, 80f), SecondaryButtonColor, "MENU PRINCIPAL", out _, 28);
            Text save = CombatTestSceneBuilder.CreateUiText("SaveLabel", root, uiLayer, font, 22, FontStyle.Normal, TextAnchor.LowerRight, string.Empty);
            save.color = CombatTestSceneBuilder.HintTextColor;
            PlaceText(save, new Vector2(1f, 0f), new Vector2(-margin, margin), new Vector2(700f, 40f));

            root.gameObject.AddComponent<BaseScreenView>().Configure(settings, date, budget, soldiers, report, squad, save, launch, menu);

            SaveScene(scene, BaseScenePath);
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
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(buildScene => buildScene.path == scenePath);
            var sceneGuid = new GUID(AssetDatabase.AssetPathToGUID(scenePath));
            scenes.Insert(Mathf.Clamp(index, 0, scenes.Count), new EditorBuildSettingsScene(sceneGuid, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
