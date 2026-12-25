using DoorToHeaven.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Dessine les fenêtres « liste à gauche, fiche à droite » de la base (étapes 46 et 47) : recherche et entraînement, atelier.
    /// Les noms des objets commencent par le préfixe donné (« Technology », « Workshop »).
    /// </summary>
    internal static class ProjectWindowBuilder
    {
        internal const float BoxWidth = 1600f;
        internal const float BoxHeight = 900f;
        internal const float SideMargin = 30f;
        internal const float ListWidth = 700f;
        internal const float ContentTop = 176f;
        internal const float ContentHeight = 610f;
        internal static readonly Color InsetColor = new Color(1f, 1f, 1f, 0.03f);
        internal static readonly Color RowColor = new Color(0.15f, 0.16f, 0.19f, 0.95f);

        /// <summary>Couleurs communes des fenêtres de la base.</summary>
        internal struct WindowColors
        {
            public Color Background, Primary, Secondary, Selected;
        }

        /// <summary>Morceaux de la fenêtre à brancher sur son script.</summary>
        internal sealed class Parts
        {
            public GameObject Window;
            public RectTransform Box;
            public Button Close;
            public Button[] Tabs;
            public RectTransform Content;
            public PersonnelRow Row;
            public Text Name, Details, Message, Info, StartLabel;
            public Button Start;
        }

        /// <param name="contentTop">Haut de la liste et de la fiche (plus bas s'il y a des onglets).</param>
        /// <param name="detailHeight">Hauteur de la fiche à droite (plus petite pour laisser de la place dessous).</param>
        internal static Parts Build(Transform root, int uiLayer, Font font, string prefix, string titleText, string startText, string[] tabNames,
            float contentTop, float detailHeight, WindowColors colors)
        {
            var parts = new Parts();
            parts.Window = new GameObject(prefix + "Panel", typeof(RectTransform)) { layer = uiLayer };
            var windowRect = (RectTransform)parts.Window.transform;
            windowRect.SetParent(root, false);
            CombatTestSceneBuilder.StretchInParent(windowRect, Vector2.zero, Vector2.zero);
            parts.Window.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            RectTransform box = CombatTestSceneBuilder.CreateUiPanel(prefix + "Box", windowRect, uiLayer, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(BoxWidth, BoxHeight), colors.Background);
            parts.Box = box;

            Text title = CombatTestSceneBuilder.CreateUiText(prefix + "Title", box, uiLayer, font, 36, FontStyle.Bold, TextAnchor.UpperLeft, titleText);
            CombatTestSceneBuilder.StretchInParent(title.rectTransform, new Vector2(SideMargin, 0f), new Vector2(-SideMargin, -24f));
            parts.Close = CombatTestSceneBuilder.CreateUiButton(prefix + "CloseButton", box, uiLayer, font, new Vector2(1f, 1f),
                new Vector2(-24f, -20f), new Vector2(200f, 56f), colors.Secondary, "FERMER", out _, 22);
            parts.Tabs = new Button[tabNames.Length];
            for (int i = 0; i < tabNames.Length; i++)
            {
                parts.Tabs[i] = CombatTestSceneBuilder.CreateUiButton(prefix + "Tab" + i, box, uiLayer, font, new Vector2(0f, 1f),
                    new Vector2(SideMargin + i * 290f, -96f), new Vector2(280f, 60f), colors.Secondary, tabNames[i], out _, 24);
            }

            // Gauche : la liste.
            float contentHeight = ContentTop + ContentHeight - contentTop;
            RectTransform listPanel = CombatTestSceneBuilder.CreateUiPanel(prefix + "ListPanel", box, uiLayer, new Vector2(0f, 1f),
                new Vector2(SideMargin, -contentTop), new Vector2(ListWidth, contentHeight), InsetColor);
            parts.Content = CampaignScenesBuilder.CreateScrollList(prefix + "Scroll", listPanel, uiLayer, new Vector2(8f, 8f), new Vector2(-8f, -8f));
            parts.Row = CampaignScenesBuilder.CreatePersonnelRow(prefix + "RowTemplate", parts.Content, uiLayer, font, RowColor,
                "VOIR", colors.Primary, null, Color.clear, 72f, 21);

            // Droite : la fiche.
            RectTransform detail = CombatTestSceneBuilder.CreateUiPanel(prefix + "DetailPanel", box, uiLayer, new Vector2(1f, 1f),
                new Vector2(-SideMargin, -contentTop), new Vector2(BoxWidth - 2f * SideMargin - ListWidth - 20f, detailHeight), InsetColor);
            parts.Name = CombatTestSceneBuilder.CreateUiText(prefix + "Name", detail, uiLayer, font, 32, FontStyle.Bold, TextAnchor.UpperLeft, string.Empty);
            CombatTestSceneBuilder.StretchInParent(parts.Name.rectTransform, new Vector2(24f, 0f), new Vector2(-24f, -18f));
            parts.Details = CombatTestSceneBuilder.CreateUiText(prefix + "Details", detail, uiLayer, font, 22, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            parts.Details.horizontalOverflow = HorizontalWrapMode.Wrap;
            parts.Details.lineSpacing = 1.1f;
            CombatTestSceneBuilder.StretchInParent(parts.Details.rectTransform, new Vector2(24f, 60f), new Vector2(-24f, -72f));
            parts.Message = CombatTestSceneBuilder.CreateUiText(prefix + "Message", detail, uiLayer, font, 21, FontStyle.Bold, TextAnchor.LowerLeft, string.Empty);
            parts.Message.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(parts.Message.rectTransform, new Vector2(24f, 16f), new Vector2(-24f, 0f));

            // Bas : budget et matériaux, bouton de lancement.
            parts.Info = CombatTestSceneBuilder.CreateUiText(prefix + "Info", box, uiLayer, font, 24, FontStyle.Normal, TextAnchor.LowerLeft, string.Empty);
            CombatTestSceneBuilder.StretchInParent(parts.Info.rectTransform, new Vector2(SideMargin, 46f), new Vector2(-560f, 0f));
            parts.Start = CombatTestSceneBuilder.CreateUiButton(prefix + "StartButton", box, uiLayer, font, new Vector2(1f, 0f),
                new Vector2(-SideMargin, 20f), new Vector2(500f, 76f), colors.Primary, startText, out parts.StartLabel, 28);

            parts.Window.SetActive(false);
            return parts;
        }
    }
}
