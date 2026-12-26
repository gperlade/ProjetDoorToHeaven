using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Onglets du JOURNAL (étape 116), créés à la première ouverture : HISTOIRE (les chapitres), ENNEMIS (une fiche par type vaincu, avec un
    /// conseil) et BILAN (les chiffres de la campagne, la même fenêtre qu'à la fin de la partie).
    /// </summary>
    public sealed partial class StoryHud
    {
        private const int DetailsFontSize = 22;
        private static readonly Vector2 TabSize = new Vector2(220f, 56f);
        private static readonly Color ActiveTabColor = new Color(0.16f, 0.42f, 0.62f, 1f);

        private CampaignEpilogueHud summary;
        private Button storyTab;
        private Button enemyTab;
        private Color idleTabColor;
        private bool showsEnemies;
        private int selectedEnemy;

        internal Button StoryTab => storyTab;
        internal Button EnemyTab => enemyTab;
        internal Button SummaryTab { get; private set; }

        private void CreateTabs()
        {
            if (storyTab != null || closeButton == null)
            {
                return;
            }
            storyTab = CreateTab("StoryTab_Story", "HISTOIRE", 3, () => ShowTab(false));
            enemyTab = CreateTab("StoryTab_Enemies", "ENNEMIS", 2, () => ShowTab(true));
            SummaryTab = CreateTab("StoryTab_Summary", "BILAN", 1, OpenSummary);
            idleTabColor = closeButton.image.color;
        }

        /// <summary>Copie du bouton FERMER, à sa gauche (place 1 : juste à côté).</summary>
        private Button CreateTab(string tabName, string text, int place, UnityEngine.Events.UnityAction clicked)
        {
            Button tab = RuntimeUi.CloneButton(closeButton, closeButton.transform.parent, tabName, text);
            var close = (RectTransform)closeButton.transform;
            var rect = (RectTransform)tab.transform;
            rect.sizeDelta = TabSize;
            rect.anchoredPosition = close.anchoredPosition - new Vector2(close.sizeDelta.x + 24f + (place - 1) * (TabSize.x + 8f), 0f);
            tab.onClick.AddListener(clicked);
            return tab;
        }

        private void ShowTab(bool enemies)
        {
            showsEnemies = enemies;
            storyTab.image.color = enemies ? idleTabColor : ActiveTabColor;
            enemyTab.image.color = enemies ? ActiveTabColor : idleTabColor;
            // Une fiche d'ennemi peut être longue : son texte rapetisse plutôt que de déborder.
            detailsLabel.resizeTextForBestFit = enemies;
            detailsLabel.resizeTextMinSize = 15;
            detailsLabel.resizeTextMaxSize = DetailsFontSize;
            detailsLabel.verticalOverflow = enemies ? VerticalWrapMode.Truncate : VerticalWrapMode.Overflow;
            if (enemies)
            {
                RefreshEnemies();
            }
            else
            {
                RefreshJournal();
            }
        }

        private void OpenSummary()
        {
            if (summary == null)
            {
                summary = CampaignEpilogueHud.CreateWindow(settings, panel, closeButton);
            }
            summary.Open();
        }

        private void RefreshEnemies()
        {
            CampaignState state = CampaignSession.Current;
            List<EnemyTypeData> types = settings.EnemyForces != null ? settings.EnemyForces.GetAllTypes() : new List<EnemyTypeData>();
            List<EnemyTypeData> known = CampaignArchives.GetKnown(state, types);
            UiList.Clear(lines);
            selectedEnemy = Mathf.Clamp(selectedEnemy, 0, Mathf.Max(0, known.Count - 1));
            if (known.Count > 0)
            {
                CampaignArchives.MarkRead(state, known[selectedEnemy]);
            }
            for (int i = 0; i < known.Count; i++)
            {
                int index = i;
                string count = CampaignArchives.FormatCount(CampaignArchives.CountDefeated(state, known[i].Key));
                string text = i == selectedEnemy ? $"<color={HighlightColor}><b>{known[i].DisplayName}</b>\n{count}</color>"
                    : $"<b>{known[i].DisplayName}</b>{(CampaignArchives.IsRead(state, known[i]) ? string.Empty : $" <color={SuccessColor}>NOUVEAU</color>")}\n{count}";
                PersonnelRow row = UiList.AddRow(lines, rowTemplate, listContent, text, i == selectedEnemy ? null : () => SelectEnemy(index), null);
                row?.SetButtonTexts("LIRE", null);
            }
            int unknown = types.Count - known.Count;
            if (unknown > 0)
            {
                UiList.AddRow(lines, rowTemplate, listContent, $"<color=#8A8F98><b>{unknown} type{(unknown > 1 ? "s" : string.Empty)} encore inconnu{(unknown > 1 ? "s" : string.Empty)}</b>\n"
                    + "Une fiche s'ouvre à la première victoire sur un ennemi.</color>", null, null);
            }
            ShowEnemy(state, known.Count > 0 ? known[selectedEnemy] : null);
            SetText(infoLabel, $"Ennemis étudiés : {known.Count} sur {types.Count}");
            RefreshOpenButton(state);
        }

        private void ShowEnemy(CampaignState state, EnemyTypeData type)
        {
            ResearchData research = type == null ? null
                : CampaignArchives.FindResearch(state, type, settings.TechnologyRules, settings.ResearchProjects);
            SetText(titleLabel, type != null ? type.DisplayName : "Aucune fiche");
            SetText(detailsLabel, type != null ? CampaignArchives.FormatEnemy(type)
                : "Aucun ennemi vaincu pour l'instant. Gagnez une mission en sécurisant la zone : chaque type d'ennemi tombé aura sa fiche ici.");
            SetText(messageLabel, type == null ? string.Empty : CampaignArchives.FormatTrophies(type)
                + (research != null ? $"\n<color={HighlightColor}>À étudier au laboratoire : {research.DisplayName}</color>" : string.Empty));
            if (actionButton != null)
            {
                actionButton.gameObject.SetActive(research != null);
            }
            SetText(actionLabel, "OUVRIR LA RECHERCHE");
        }

        private void SelectEnemy(int index)
        {
            selectedEnemy = index;
            RefreshEnemies();
        }

        /// <summary>« JOURNAL (2) » : deux fiches d'ennemis pas encore lues.</summary>
        private void RefreshOpenButton(CampaignState state)
        {
            Text label = openButton != null ? openButton.GetComponentInChildren<Text>(true) : null;
            if (label != null && settings.EnemyForces != null)
            {
                int unread = CampaignArchives.CountUnread(state, settings.EnemyForces.GetAllTypes());
                label.text = unread > 0 ? $"JOURNAL ({unread})" : "JOURNAL";
            }
        }
    }
}
