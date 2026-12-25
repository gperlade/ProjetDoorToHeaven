using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.EditorTools
{
    /// <summary>Outil d'éditeur du comptoir d'échange (étape 58) : construit la fenêtre COMPTOIR de la scène Base.</summary>
    internal static class TradeBuilder
    {
        private const float SellWidth = 860f;
        private const float PanelTop = 100f;
        private const float PanelHeight = 660f;

        /// <summary>Fenêtre cachée au départ : ventes à gauche, offres du mois à droite, message et bouton VENDRE en bas.</summary>
        internal static TradeHud BuildWindow(Transform root, int uiLayer, Font font, CampaignSettings settings, BaseClock clock, Button openButton,
            ProjectWindowBuilder.WindowColors colors)
        {
            const float side = ProjectWindowBuilder.SideMargin;
            const float offerWidth = ProjectWindowBuilder.BoxWidth - 2f * side - SellWidth - 20f;

            var window = new GameObject("TradePanel", typeof(RectTransform)) { layer = uiLayer };
            var windowRect = (RectTransform)window.transform;
            windowRect.SetParent(root, false);
            CombatTestSceneBuilder.StretchInParent(windowRect, Vector2.zero, Vector2.zero);
            window.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            RectTransform box = CombatTestSceneBuilder.CreateUiPanel("TradeBox", windowRect, uiLayer, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(ProjectWindowBuilder.BoxWidth, ProjectWindowBuilder.BoxHeight), colors.Background);
            Text title = CombatTestSceneBuilder.CreateUiText("TradeTitle", box, uiLayer, font, 36, FontStyle.Bold, TextAnchor.UpperLeft, "COMPTOIR D'ÉCHANGE");
            CombatTestSceneBuilder.StretchInParent(title.rectTransform, new Vector2(side, 0f), new Vector2(-side, -24f));
            Button close = CombatTestSceneBuilder.CreateUiButton("TradeCloseButton", box, uiLayer, font, new Vector2(1f, 1f),
                new Vector2(-24f, -20f), new Vector2(200f, 56f), colors.Secondary, "FERMER", out _, 22);

            // Gauche : ce que la base peut vendre, avec − , + et TOUT.
            RectTransform sellPanel = CreateListPanel("TradeSell", box, uiLayer, font, "VENDRE", new Vector2(0f, 1f), new Vector2(side, -PanelTop),
                SellWidth, out RectTransform sellContent);
            Text demand = CombatTestSceneBuilder.CreateUiText("TradeDemand", sellPanel, uiLayer, font, 21, FontStyle.Bold, TextAnchor.UpperRight, string.Empty);
            demand.color = new Color(0.55f, 1f, 0.55f);
            CombatTestSceneBuilder.StretchInParent(demand.rectTransform, new Vector2(200f, 0f), new Vector2(-20f, -14f));
            PersonnelRow sellRow = CampaignScenesBuilder.CreatePersonnelRow("TradeSellRow", sellContent, uiLayer, font, ProjectWindowBuilder.RowColor,
                "−", colors.Secondary, "+", colors.Secondary, 72f, 21, "TOUT", colors.Secondary);
            // Boutons étroits : − et + côte à côte, TOUT au bord.
            Place(sellRow.PrimaryButton, -200f, 70f, 28);
            Place(sellRow.SecondaryButton, -120f, 70f, 28);
            Place(sellRow.TertiaryButton, -10f, 100f, 18);
            sellRow.Label.rectTransform.offsetMax = new Vector2(-286f, 0f);

            // Droite : offres du mois.
            CreateListPanel("TradeOffers", box, uiLayer, font, "OFFRES DU MOIS", new Vector2(1f, 1f), new Vector2(-side, -PanelTop),
                offerWidth, out RectTransform offerContent);
            PersonnelRow offerRow = CampaignScenesBuilder.CreatePersonnelRow("TradeOfferRow", offerContent, uiLayer, font, ProjectWindowBuilder.RowColor,
                "ACHETER", colors.Primary, null, Color.clear, 104f, 21);
            Place(offerRow.PrimaryButton, -10f, 170f, 18);
            offerRow.Label.rectTransform.offsetMax = new Vector2(-196f, 0f);

            // Bas : budget, message, bouton VENDRE.
            Text info = CombatTestSceneBuilder.CreateUiText("TradeInfo", box, uiLayer, font, 24, FontStyle.Normal, TextAnchor.LowerLeft, string.Empty);
            CombatTestSceneBuilder.StretchInParent(info.rectTransform, new Vector2(side, 30f), new Vector2(-560f, 0f));
            Text message = CombatTestSceneBuilder.CreateUiText("TradeMessage", box, uiLayer, font, 22, FontStyle.Bold, TextAnchor.LowerLeft, string.Empty);
            message.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(message.rectTransform, new Vector2(side, 70f), new Vector2(-560f, 0f));
            Button sell = CombatTestSceneBuilder.CreateUiButton("TradeSellButton", box, uiLayer, font, new Vector2(1f, 0f),
                new Vector2(-side, 30f), new Vector2(500f, 76f), colors.Primary, "VENDRE", out Text sellLabel, 28);

            TradeHud hud = root.gameObject.AddComponent<TradeHud>();
            hud.Configure(settings, clock, openButton, window, close, info, message);
            hud.ConfigureLists(demand, sellContent, sellRow, sell, sellLabel, offerContent, offerRow);
            window.SetActive(false);
            return hud;
        }

        private static RectTransform CreateListPanel(string prefix, RectTransform box, int uiLayer, Font font, string titleText, Vector2 anchor, Vector2 position,
            float width, out RectTransform content)
        {
            RectTransform panel = CombatTestSceneBuilder.CreateUiPanel(prefix + "Panel", box, uiLayer, anchor, position, new Vector2(width, PanelHeight),
                ProjectWindowBuilder.InsetColor);
            Text title = CombatTestSceneBuilder.CreateUiText(prefix + "Title", panel, uiLayer, font, 24, FontStyle.Bold, TextAnchor.UpperLeft, titleText);
            CombatTestSceneBuilder.StretchInParent(title.rectTransform, new Vector2(20f, 0f), new Vector2(-20f, -12f));
            content = CampaignScenesBuilder.CreateScrollList(prefix + "Scroll", panel, uiLayer, new Vector2(8f, 8f), new Vector2(-8f, -52f));
            return panel;
        }

        private static void Place(Button button, float x, float width, int fontSize)
        {
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = new Vector2(x, 0f);
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            button.GetComponentInChildren<Text>().fontSize = fontSize;
        }
    }
}
