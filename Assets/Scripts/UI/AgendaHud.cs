using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Liste « À FAIRE » de l'écran de la base (étape 95), à droite : ce qui attend une décision (CampaignAgenda). Un clic ouvre la bonne
    /// fenêtre. Elle laisse sa place à la fiche d'une salle sélectionnée. Créée au lancement par BaseScreenView, qui la tient à jour.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AgendaHud : MonoBehaviour
    {
        /// <summary>Lignes montrées au plus : les plus pressées d'abord.</summary>
        internal const int MaxRows = 8;
        private const float Width = 430f;
        private const float RowHeight = 42f;
        private const float RowStep = 48f;
        private const float HeaderHeight = 54f;
        private const string Nothing = "Rien n'attend votre décision.";
        private static readonly Vector2 Position = new Vector2(-30f, -196f); // celle de la fiche de salle (CampaignScenesBuilder)
        private static readonly Color PanelColor = new Color(0.02f, 0.03f, 0.04f, 0.8f);
        private static readonly Color RowColor = new Color(0.16f, 0.2f, 0.26f, 0.95f);
        private static readonly Color UrgentColor = new Color(0.5f, 0.16f, 0.12f, 0.95f);

        private readonly List<AgendaItem> items = new List<AgendaItem>();
        private readonly List<Button> rows = new List<Button>();
        private readonly List<Text> labels = new List<Text>();
        private CampaignSettings settings;
        private Action<AgendaItem> openItem;
        private RoomDetailsHud roomDetails;
        private RectTransform panel;
        private Text emptyLabel;
        private bool wanted;

        /// <summary>Lignes affichées, dans l'ordre.</summary>
        internal IReadOnlyList<AgendaItem> Items => items;
        internal IReadOnlyList<Button> Rows => rows;
        internal bool IsShown => panel != null && panel.gameObject.activeSelf;

        /// <summary>Crée la liste. model : un bouton de l'écran, copié pour chaque ligne ; open : ouvre la fenêtre d'une ligne.</summary>
        public static AgendaHud Create(CampaignSettings campaignSettings, Button model, Action<AgendaItem> open)
        {
            if (campaignSettings == null || model == null)
            {
                return null;
            }
            Transform root = model.transform.parent;
            var hud = root.gameObject.AddComponent<AgendaHud>();
            hud.settings = campaignSettings;
            hud.openItem = open;
            hud.roomDetails = root.GetComponent<RoomDetailsHud>();
            hud.Build(root, model);
            return hud;
        }

        private void Build(Transform root, Button model)
        {
            Font font = model.GetComponentInChildren<Text>(true).font;
            panel = RuntimeUi.CreatePanel("AgendaPanel", root, new Vector2(1f, 1f), Position, new Vector2(Width, HeaderHeight), PanelColor);
            panel.SetSiblingIndex(model.transform.GetSiblingIndex()); // sous les fenêtres
            RuntimeUi.CreateText("AgendaTitle", panel, font, 24, FontStyle.Bold, TextAnchor.UpperLeft, new Vector2(20f, 0f), new Vector2(-20f, -12f)).text = "À FAIRE";
            emptyLabel = RuntimeUi.CreateText("AgendaEmpty", panel, font, 20, FontStyle.Normal, TextAnchor.UpperLeft, new Vector2(20f, 0f), new Vector2(-20f, -HeaderHeight));
            emptyLabel.text = Nothing;
            for (int i = 0; i < MaxRows; i++)
            {
                int index = i;
                Button row = RuntimeUi.CloneButton(model, panel, "AgendaRow_" + (i + 1), string.Empty);
                var rect = (RectTransform)row.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2(0f, -HeaderHeight - i * RowStep);
                rect.sizeDelta = new Vector2(Width - 24f, RowHeight);
                row.interactable = true;
                row.onClick.AddListener(() => OpenRow(index));
                Text label = row.GetComponentInChildren<Text>(true);
                label.fontSize = 20;
                label.fontStyle = FontStyle.Normal;
                label.alignment = TextAnchor.MiddleLeft;
                RuntimeUi.Stretch(label.rectTransform, new Vector2(12f, 0f), new Vector2(-8f, 0f));
                rows.Add(row);
                labels.Add(label);
            }
        }

        /// <summary>Met la liste à jour ; cachée quand la campagne est finie ou la base attaquée.</summary>
        public void Refresh(CampaignState state)
        {
            CampaignAgenda.Collect(state, settings, items);
            wanted = state != null && !state.IsCampaignOver && !CampaignBaseAttack.IsUnderAttack(state);
            int shown = Mathf.Min(items.Count, MaxRows);
            for (int i = 0; i < rows.Count; i++)
            {
                bool used = i < shown;
                rows[i].gameObject.SetActive(used);
                if (used)
                {
                    labels[i].text = items[i].Text;
                    rows[i].image.color = items[i].IsUrgent ? UrgentColor : RowColor;
                }
            }
            emptyLabel.gameObject.SetActive(shown == 0);
            panel.sizeDelta = new Vector2(Width, HeaderHeight + (shown == 0 ? 40f : shown * RowStep + 6f));
            ApplyVisibility();
        }

        private void Update()
        {
            ApplyVisibility();
        }

        private void ApplyVisibility()
        {
            bool show = wanted && (roomDetails == null || !roomDetails.IsOpen);
            if (panel != null && panel.gameObject.activeSelf != show)
            {
                panel.gameObject.SetActive(show);
            }
        }

        private void OpenRow(int index)
        {
            if (index < items.Count)
            {
                openItem?.Invoke(items[index]);
            }
        }
    }
}
