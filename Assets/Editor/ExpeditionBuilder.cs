using System;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.EditorTools
{
    /// <summary>Outil d'éditeur des expéditions (étape 59) : construit la fenêtre EXPÉDITIONS de la scène Base.</summary>
    internal static class ExpeditionBuilder
    {
        /// <summary>Fenêtre cachée au départ : propositions à gauche, fiche à droite, choix de l'équipe dessous.</summary>
        internal static ExpeditionHud BuildWindow(Transform root, int uiLayer, Font font, CampaignSettings settings, BaseClock clock, Button openButton,
            ProjectWindowBuilder.WindowColors colors)
        {
            const float contentTop = 100f;
            const float detailHeight = 370f;
            const float gap = 16f;
            ProjectWindowBuilder.Parts parts = ProjectWindowBuilder.Build(root, uiLayer, font, "Expedition", "EXPÉDITIONS", "ENVOYER L'ÉQUIPE", Array.Empty<string>(),
                contentTop, detailHeight, colors);
            parts.Row.GetComponent<LayoutElement>().preferredHeight = 96f; // trois lignes pour l'équipe déjà partie

            float teamTop = contentTop + detailHeight + gap;
            float teamHeight = ProjectWindowBuilder.ContentTop + ProjectWindowBuilder.ContentHeight - teamTop;
            RectTransform panel = CombatTestSceneBuilder.CreateUiPanel("ExpeditionTeamPanel", parts.Box, uiLayer, new Vector2(1f, 1f),
                new Vector2(-ProjectWindowBuilder.SideMargin, -teamTop),
                new Vector2(ProjectWindowBuilder.BoxWidth - 2f * ProjectWindowBuilder.SideMargin - ProjectWindowBuilder.ListWidth - 20f, teamHeight),
                ProjectWindowBuilder.InsetColor);
            Text title = CombatTestSceneBuilder.CreateUiText("ExpeditionTeamTitle", panel, uiLayer, font, 22, FontStyle.Bold, TextAnchor.UpperLeft, string.Empty);
            CombatTestSceneBuilder.StretchInParent(title.rectTransform, new Vector2(24f, 0f), new Vector2(-24f, -12f));
            RectTransform content = CampaignScenesBuilder.CreateScrollList("ExpeditionTeamScroll", panel, uiLayer, new Vector2(8f, 8f), new Vector2(-8f, -46f));
            PersonnelRow row = CampaignScenesBuilder.CreatePersonnelRow("ExpeditionTeamRow", content, uiLayer, font, ProjectWindowBuilder.RowColor,
                "CHOISIR", colors.Secondary, null, Color.clear, 58f, 20);

            ExpeditionHud hud = root.gameObject.AddComponent<ExpeditionHud>();
            hud.Configure(settings, clock, openButton, parts.Window, parts.Close, parts.Info);
            hud.ConfigureDetails(parts.Content, parts.Row, parts.Name, parts.Details, parts.Message, parts.Start);
            hud.ConfigureTeam(title, content, row);
            return hud;
        }
    }
}
