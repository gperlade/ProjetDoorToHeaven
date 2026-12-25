using DoorToHeaven.BaseManagement;
using DoorToHeaven.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.EditorTools
{
    /// <summary>Outil d'éditeur des conseils (étape 60) : fenêtre des conseils en mission et à la base, et onglet AIDE des options.</summary>
    internal static class TipsBuilder
    {
        private static readonly Color CardColor = new Color(0.04f, 0.09f, 0.12f, 0.95f);
        private static readonly Color TitleColor = new Color(0.88f, 0.71f, 0.35f);

        /// <summary>Mission : à droite, sous le panneau OBJECTIF, sans bloquer le jeu.</summary>
        internal static TipHud BuildMissionCard(Transform root, int uiLayer, Font font, Vector2 position)
        {
            RectTransform card = CombatTestSceneBuilder.CreateUiPanel("TipCard", root, uiLayer, new Vector2(1f, 1f), position, new Vector2(430f, 330f), CardColor);
            return BuildContent(root, card, card.gameObject, uiLayer, font, 24, 20, 18f, 48f, null);
        }

        /// <summary>Base : au centre, sur un voile ; le temps s'arrête pendant la lecture.</summary>
        internal static TipHud BuildBaseCard(Transform root, int uiLayer, Font font, BaseClock clock)
        {
            RectTransform veil = SaveMenusBuilder.CreateFullScreen("TipPanel", root, uiLayer, new Color(0f, 0f, 0f, 0.55f));
            RectTransform card = CombatTestSceneBuilder.CreateUiPanel("TipCard", veil, uiLayer, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(860f, 470f), CardColor);
            return BuildContent(root, card, veil.gameObject, uiLayer, font, 34, 25, 40f, 66f, clock);
        }

        private static TipHud BuildContent(Transform root, RectTransform card, GameObject panel, int uiLayer, Font font, int titleSize, int bodySize,
            float margin, float buttonHeight, BaseClock clock)
        {
            Text title = CombatTestSceneBuilder.CreateUiText("TipTitle", card, uiLayer, font, titleSize, FontStyle.Bold, TextAnchor.UpperLeft, string.Empty);
            title.color = TitleColor;
            CombatTestSceneBuilder.StretchInParent(title.rectTransform, new Vector2(margin, 0f), new Vector2(-margin, -margin * 0.8f));
            Text body = CombatTestSceneBuilder.CreateUiText("TipBody", card, uiLayer, font, bodySize, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.lineSpacing = 1.1f;
            CombatTestSceneBuilder.StretchInParent(body.rectTransform, new Vector2(margin, buttonHeight + margin), new Vector2(-margin, -margin * 0.8f - titleSize * 1.6f));

            float width = card.sizeDelta.x - 2f * margin;
            Button close = CombatTestSceneBuilder.CreateUiButton("TipCloseButton", card, uiLayer, font, new Vector2(1f, 0f),
                new Vector2(-margin, margin * 0.8f), new Vector2(width * 0.4f, buttonHeight), SaveMenusBuilder.MenuButtonColor, "COMPRIS", out _, bodySize);
            Button disable = CombatTestSceneBuilder.CreateUiButton("TipDisableButton", card, uiLayer, font, new Vector2(0f, 0f),
                new Vector2(margin, margin * 0.8f), new Vector2(width * 0.55f, buttonHeight), SaveMenusBuilder.SecondaryButtonColor,
                "NE PLUS EN MONTRER", out _, Mathf.RoundToInt(bodySize * 0.8f));
            panel.SetActive(false);

            TipHud hud = root.gameObject.AddComponent<TipHud>();
            hud.Configure(panel, title, body, close, disable, clock);
            return hud;
        }

        /// <summary>Onglet AIDE : la liste des conseils à gauche, le texte à droite.</summary>
        internal static HelpPage BuildHelpPage(Transform options, int uiLayer, Font font)
        {
            RectTransform page = SaveMenusBuilder.CreateGroup("Help", options, uiLayer);
            CombatTestSceneBuilder.StretchInParent(page, new Vector2(220f, 150f), new Vector2(-220f, -240f));
            page.gameObject.AddComponent<Image>().color = SaveMenusBuilder.RowColor;
            RectTransform content = CampaignScenesBuilder.CreateScrollList("HelpScroll", page, uiLayer, new Vector2(16f, 16f), new Vector2(-860f, -16f));
            PersonnelRow row = CampaignScenesBuilder.CreatePersonnelRow("HelpRow", content, uiLayer, font, ProjectWindowBuilder.RowColor,
                "LIRE", SaveMenusBuilder.MenuButtonColor, null, Color.clear, 54f, 20);

            Text title = CombatTestSceneBuilder.CreateUiText("HelpTitle", page, uiLayer, font, 32, FontStyle.Bold, TextAnchor.UpperLeft, string.Empty);
            title.color = TitleColor;
            StretchRight(title.rectTransform, new Vector2(0f, 0f), new Vector2(-40f, -32f));
            Text body = CombatTestSceneBuilder.CreateUiText("HelpBody", page, uiLayer, font, 25, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.lineSpacing = 1.2f;
            StretchRight(body.rectTransform, new Vector2(0f, 110f), new Vector2(-40f, -96f));
            Text seen = CombatTestSceneBuilder.CreateUiText("HelpSeen", page, uiLayer, font, 21, FontStyle.Normal, TextAnchor.LowerLeft, string.Empty);
            seen.color = CombatTestSceneBuilder.HintTextColor;
            StretchRight(seen.rectTransform, new Vector2(0f, 36f), new Vector2(-400f, 0f));
            Button reset = CombatTestSceneBuilder.CreateUiButton("HelpResetButton", page, uiLayer, font, new Vector2(1f, 0f), new Vector2(-24f, 24f),
                new Vector2(350f, 64f), SaveMenusBuilder.SecondaryButtonColor, "LES REVOIR EN JEU", out _, 22);

            HelpPage component = page.gameObject.AddComponent<HelpPage>();
            component.Configure(content, row, title, body, seen, reset);
            page.gameObject.SetActive(false);
            return component;
        }

        /// <summary>Partie droite de l'onglet : 800 pixels de large.</summary>
        private static void StretchRight(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.offsetMin = new Vector2(-820f, offsetMin.y);
            rect.offsetMax = offsetMax;
        }
    }
}
