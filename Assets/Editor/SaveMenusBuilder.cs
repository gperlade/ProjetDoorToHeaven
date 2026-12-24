using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Outil d'éditeur (étape 36) : dessine la fenêtre des sauvegardes (SaveLoadPanel) et le menu pause (PauseMenuHud).
    /// Utilisé par CampaignScenesBuilder (menu principal, base) et CombatTestSceneBuilder (mission).
    /// Tout est caché au départ ; chaque fenêtre se place par-dessus le reste quand elle s'ouvre.
    /// </summary>
    internal static class SaveMenusBuilder
    {
        internal static readonly Color OverlayColor = new Color(0.02f, 0.03f, 0.04f, 0.97f);
        internal static readonly Color MenuButtonColor = new Color(0.12f, 0.30f, 0.42f, 0.95f);
        internal static readonly Color SecondaryButtonColor = new Color(0.22f, 0.24f, 0.27f, 0.95f);
        internal static readonly Color DangerButtonColor = new Color(0.45f, 0.14f, 0.10f, 0.95f);
        internal static readonly Color RowColor = new Color(0.16f, 0.18f, 0.21f, 0.95f);
        internal static readonly Color MessageColor = new Color(1f, 0.8f, 0.4f);
        private static readonly Color VeilColor = new Color(0f, 0f, 0f, 0.7f);

        /// <summary>Fenêtre plein écran des sauvegardes : liste à gauche, détails et boutons à droite.</summary>
        internal static SaveLoadPanel BuildSaveLoadPanel(Transform root, int uiLayer, Font font, CampaignSettings settings)
        {
            RectTransform panel = CreateFullScreen("SaveLoadPanel", root, uiLayer, OverlayColor);

            Text title = CombatTestSceneBuilder.CreateUiText("Title", panel, uiLayer, font, 48, FontStyle.Bold, TextAnchor.MiddleCenter, "CHARGER UNE PARTIE");
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1400f, 70f));

            // Gauche : liste défilante des sauvegardes.
            RectTransform list = CampaignScenesBuilder.CreateScrollList("SaveList", panel, uiLayer, new Vector2(100f, 150f), new Vector2(-760f, -140f));
            Button rowTemplate = CombatTestSceneBuilder.CreateUiButton("SaveRowTemplate", list, uiLayer, font, new Vector2(0.5f, 1f), Vector2.zero,
                new Vector2(1000f, 100f), RowColor, "—", out Text rowLabel, 24);
            rowLabel.fontStyle = FontStyle.Normal;
            rowLabel.alignment = TextAnchor.MiddleLeft;
            rowLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(rowLabel.rectTransform, new Vector2(20f, 6f), new Vector2(-20f, -6f));
            rowTemplate.gameObject.AddComponent<LayoutElement>().preferredHeight = 100f;
            rowTemplate.gameObject.SetActive(false);
            Text empty = CombatTestSceneBuilder.CreateUiText("EmptyLabel", panel, uiLayer, font, 26, FontStyle.Italic, TextAnchor.MiddleCenter, "Aucune sauvegarde.");
            empty.color = CombatTestSceneBuilder.HintTextColor;
            empty.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(empty.rectTransform, new Vector2(140f, 150f), new Vector2(-800f, -140f));

            // Droite : nom (pour sauvegarder), détails, boutons.
            RectTransform column = CombatTestSceneBuilder.CreateUiPanel("DetailsColumn", panel, uiLayer, new Vector2(0.5f, 0.5f), Vector2.zero,
                Vector2.zero, new Color(0f, 0f, 0f, 0.35f));
            CombatTestSceneBuilder.StretchInParent(column, new Vector2(1200f, 150f), new Vector2(-100f, -140f));

            RectTransform saveGroup = CreateGroup("SaveGroup", column, uiLayer);
            saveGroup.anchorMin = new Vector2(0f, 1f);
            saveGroup.anchorMax = new Vector2(1f, 1f);
            saveGroup.pivot = new Vector2(0.5f, 1f);
            saveGroup.anchoredPosition = Vector2.zero;
            saveGroup.sizeDelta = new Vector2(0f, 240f);
            Text nameTitle = CombatTestSceneBuilder.CreateUiText("NameTitle", saveGroup, uiLayer, font, 22, FontStyle.Bold, TextAnchor.MiddleLeft, "NOM DE LA SAUVEGARDE");
            Place(nameTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(540f, 34f));
            InputField nameField = CampaignScenesBuilder.CreateInputField("NameField", saveGroup, uiLayer, font, new Vector2(0f, 30f),
                new Vector2(540f, 64f), "Nom de la sauvegarde");
            nameField.characterLimit = SavePolicy.MaxNameLength;
            Button newSave = CombatTestSceneBuilder.CreateUiButton("NewSaveButton", saveGroup, uiLayer, font, new Vector2(0.5f, 0.5f),
                new Vector2(0f, -56f), new Vector2(540f, 64f), MenuButtonColor, "NOUVELLE SAUVEGARDE", out _, 24);
            CenterPivot(newSave.GetComponent<RectTransform>());

            Text details = CombatTestSceneBuilder.CreateUiText("DetailsLabel", column, uiLayer, font, 23, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            details.horizontalOverflow = HorizontalWrapMode.Wrap;
            details.lineSpacing = 1.1f;
            CombatTestSceneBuilder.StretchInParent(details.rectTransform, new Vector2(30f, 190f), new Vector2(-30f, -24f));

            Button primary = CombatTestSceneBuilder.CreateUiButton("PrimaryButton", column, uiLayer, font, new Vector2(0.5f, 0f),
                new Vector2(0f, 104f), new Vector2(540f, 68f), MenuButtonColor, "CHARGER", out Text primaryLabel, 26);
            Button delete = CombatTestSceneBuilder.CreateUiButton("DeleteButton", column, uiLayer, font, new Vector2(0.5f, 0f),
                new Vector2(0f, 24f), new Vector2(540f, 64f), DangerButtonColor, "SUPPRIMER", out _, 24);

            // Bas : retour et message.
            Button back = CombatTestSceneBuilder.CreateUiButton("BackButton", panel, uiLayer, font, new Vector2(0f, 0f),
                new Vector2(100f, 40f), new Vector2(320f, 76f), SecondaryButtonColor, "RETOUR", out _, 26);
            Text message = CombatTestSceneBuilder.CreateUiText("MessageLabel", panel, uiLayer, font, 24, FontStyle.Normal, TextAnchor.MiddleCenter, string.Empty);
            message.color = MessageColor;
            Place(message.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1000f, 40f));

            GameObject confirm = CreateConfirmDialog(panel, uiLayer, font, out Text confirmText, out Button yes, out Button no);
            panel.gameObject.SetActive(false);

            SaveLoadPanel component = root.gameObject.AddComponent<SaveLoadPanel>();
            component.Configure(settings, panel.gameObject, title, list, rowTemplate, empty, details, saveGroup.gameObject, nameField, newSave,
                primary, primaryLabel, delete, back, message, confirm, confirmText, yes, no);
            return component;
        }

        /// <summary>
        /// Menu pause : voile, fenêtre centrée avec les boutons les uns sous les autres (un bouton caché ne laisse pas de trou),
        /// confirmation, et message bref de sauvegarde rapide en bas de l'écran.
        /// </summary>
        internal static PauseMenuHud BuildPauseMenu(Transform root, int uiLayer, Font font, CampaignSettings settings, SaveLoadPanel saveLoad,
            OptionsPanel optionsPanel, Button openButton, BaseClock clock, bool inMission, bool quickSaveKeys)
        {
            Text toast = CombatTestSceneBuilder.CreateUiText("QuickSaveToast", root, uiLayer, font, 26, FontStyle.Bold, TextAnchor.MiddleCenter, string.Empty);
            toast.color = MessageColor;
            Place(toast.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1200f, 40f));

            RectTransform panel = CreateFullScreen("PauseMenuPanel", root, uiLayer, VeilColor);
            RectTransform box = CombatTestSceneBuilder.CreateUiPanel("PauseBox", panel, uiLayer, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(660f, 800f), OverlayColor);
            CenterPivot(box);
            Text title = CombatTestSceneBuilder.CreateUiText("Title", box, uiLayer, font, 54, FontStyle.Bold, TextAnchor.MiddleCenter, "PAUSE");
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(600f, 70f));
            Text info = CombatTestSceneBuilder.CreateUiText("InfoLabel", box, uiLayer, font, 21, FontStyle.Normal, TextAnchor.MiddleCenter, string.Empty);
            info.color = CombatTestSceneBuilder.HintTextColor;
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(info.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(600f, 110f));

            RectTransform buttons = CreateGroup("Buttons", box, uiLayer);
            CombatTestSceneBuilder.StretchInParent(buttons, new Vector2(50f, 30f), new Vector2(-50f, -230f));
            var layout = buttons.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            Button resume = CreateMenuButton("ResumeButton", buttons, uiLayer, font, MenuButtonColor, "REPRENDRE", out _);
            Button save = CreateMenuButton("SaveButton", buttons, uiLayer, font, SecondaryButtonColor, "SAUVEGARDER", out _);
            Button load = CreateMenuButton("LoadButton", buttons, uiLayer, font, SecondaryButtonColor, "CHARGER", out _);
            Button restart = CreateMenuButton("RestartMissionButton", buttons, uiLayer, font, SecondaryButtonColor, "RECOMMENCER LA MISSION", out _);
            Button options = CreateMenuButton("OptionsButton", buttons, uiLayer, font, SecondaryButtonColor, "OPTIONS", out _);
            Button mainMenu = CreateMenuButton("MainMenuButton", buttons, uiLayer, font, SecondaryButtonColor, "MENU PRINCIPAL", out Text mainMenuLabel);
            Button quit = CreateMenuButton("QuitButton", buttons, uiLayer, font, DangerButtonColor, "QUITTER LE JEU", out Text quitLabel);

            GameObject confirm = CreateConfirmDialog(panel, uiLayer, font, out Text confirmText, out Button yes, out Button no);
            panel.gameObject.SetActive(false);

            PauseMenuHud component = root.gameObject.AddComponent<PauseMenuHud>();
            component.Configure(settings, panel.gameObject, info, openButton, resume, save, load, restart, options, mainMenu, mainMenuLabel,
                quit, quitLabel, saveLoad, optionsPanel, confirm, confirmText, yes, no, toast, clock, inMission, quickSaveKeys);
            return component;
        }

        /// <summary>Fenêtre de confirmation (voile, message, CONFIRMER / ANNULER), dernier enfant de son parent, cachée.</summary>
        internal static GameObject CreateConfirmDialog(Transform parent, int uiLayer, Font font, out Text message, out Button yes, out Button no)
        {
            RectTransform veil = CreateFullScreen("ConfirmPanel", parent, uiLayer, new Color(0f, 0f, 0f, 0.6f));
            RectTransform box = CombatTestSceneBuilder.CreateUiPanel("ConfirmBox", veil, uiLayer, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(900f, 320f), OverlayColor);
            CenterPivot(box);
            message = CombatTestSceneBuilder.CreateUiText("ConfirmMessage", box, uiLayer, font, 27, FontStyle.Normal, TextAnchor.MiddleCenter, string.Empty);
            message.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(message.rectTransform, new Vector2(30f, 110f), new Vector2(-30f, -20f));
            yes = CombatTestSceneBuilder.CreateUiButton("ConfirmYesButton", box, uiLayer, font, new Vector2(0.5f, 0f),
                new Vector2(-160f, 28f), new Vector2(280f, 70f), MenuButtonColor, "CONFIRMER", out _, 26);
            no = CombatTestSceneBuilder.CreateUiButton("ConfirmNoButton", box, uiLayer, font, new Vector2(0.5f, 0f),
                new Vector2(160f, 28f), new Vector2(280f, 70f), SecondaryButtonColor, "ANNULER", out _, 26);
            veil.SetAsLastSibling();
            veil.gameObject.SetActive(false);
            return veil.gameObject;
        }

        private static Button CreateMenuButton(string name, Transform parent, int uiLayer, Font font, Color color, string label, out Text labelText)
        {
            Button button = CombatTestSceneBuilder.CreateUiButton(name, parent, uiLayer, font, new Vector2(0.5f, 1f), Vector2.zero,
                new Vector2(560f, 62f), color, label, out labelText, 26);
            button.gameObject.AddComponent<LayoutElement>().preferredHeight = 62f;
            return button;
        }

        internal static RectTransform CreateFullScreen(string name, Transform parent, int uiLayer, Color color)
        {
            RectTransform rect = CreateGroup(name, parent, uiLayer);
            CombatTestSceneBuilder.StretchInParent(rect, Vector2.zero, Vector2.zero);
            rect.gameObject.AddComponent<Image>().color = color; // capte les clics : rien ne passe vers le jeu
            return rect;
        }

        internal static RectTransform CreateGroup(string name, Transform parent, int uiLayer)
        {
            var group = new GameObject(name, typeof(RectTransform)) { layer = uiLayer };
            var rect = (RectTransform)group.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>Place un élément par rapport à un bord (ancre et pivot au même point).</summary>
        internal static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        /// <summary>Ancré au centre : le pivot au centre aussi (CreateUiPanel met le pivot sur l'ancre, ici déjà au centre).</summary>
        private static void CenterPivot(RectTransform rect)
        {
            rect.pivot = new Vector2(0.5f, 0.5f);
        }
    }
}
