using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre TABLEAU D'HONNEUR du menu principal (étape 160) : une ligne par campagne terminée ; un clic rouvre son bilan complet.
    /// Créée par le menu principal, à partir d'un de ses boutons. Les données sont dans HallOfFame.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HallOfFameWindow : MonoBehaviour
    {
        internal const int RowsPerPage = 7;
        private const float FirstRow = 285f;
        private const float RowStep = 98f;
        private static readonly Vector2 RowSize = new Vector2(1560f, 88f);
        private static readonly Color BackColor = new Color(0.06f, 0.08f, 0.11f, 1f);
        private static readonly Color RowColor = new Color(0.13f, 0.15f, 0.19f, 1f);
        private static readonly Color ButtonColor = new Color(0.22f, 0.24f, 0.27f, 0.95f);
        private static readonly Color HintColor = new Color(0.72f, 0.75f, 0.80f);

        private readonly List<Button> rows = new List<Button>();
        private Font font;
        private Button buttonModel;
        private Text summary;
        private Text pageLabel;
        private Button previous;
        private Button next;
        private CampaignEpilogueHud epilogue;
        private HallOfFame hall = new HallOfFame();
        private int page;

        public bool IsOpen => gameObject.activeSelf;

        private int PageCount => Mathf.Max(1, (hall.entries.Count + RowsPerPage - 1) / RowsPerPage);

        /// <summary>Fenêtre fermée, par-dessus parent. model : bouton dont elle copie l'aspect.</summary>
        public static HallOfFameWindow Create(Transform parent, Button model, CampaignSettings settings)
        {
            RectTransform root = RuntimeUi.CreatePanel("HallOfFameWindow", parent, Vector2.zero, Vector2.zero, Vector2.zero, BackColor);
            RuntimeUi.Stretch(root, Vector2.zero, Vector2.zero);
            var window = root.gameObject.AddComponent<HallOfFameWindow>();
            window.Build(model, settings);
            root.gameObject.SetActive(false);
            return window;
        }

        private void Build(Button model, CampaignSettings settings)
        {
            buttonModel = model;
            font = model.GetComponentInChildren<Text>(true).font;
            AddText("HallTitle", 46, FontStyle.Bold, new Vector2(0f, 440f), new Vector2(1400f, 60f), Color.white).text = "TABLEAU D'HONNEUR";
            summary = AddText("HallSummary", 24, FontStyle.Normal, new Vector2(0f, 380f), new Vector2(1600f, 40f), HintColor);
            for (int i = 0; i < RowsPerPage; i++)
            {
                int index = i;
                Button row = AddButton("HallRow" + i, string.Empty, new Vector2(0f, FirstRow - i * RowStep), RowSize, RowColor, () => OpenEntry(index));
                Text label = GetLabel(row);
                RuntimeUi.Stretch(label.rectTransform, new Vector2(24f, 4f), new Vector2(-24f, -4f));
                label.alignment = TextAnchor.MiddleLeft;
                label.fontStyle = FontStyle.Normal;
                label.fontSize = 25;
                label.color = Color.white;
                label.supportRichText = true;
                RuntimeUi.ShrinkToFit(label, 14);
                rows.Add(row);
            }
            previous = AddButton("HallPrevious", "◄", new Vector2(-330f, -440f), new Vector2(80f, 72f), ButtonColor, () => ShowPage(page - 1));
            next = AddButton("HallNext", "►", new Vector2(330f, -440f), new Vector2(80f, 72f), ButtonColor, () => ShowPage(page + 1));
            AddButton("HallBackButton", "RETOUR (Échap)", new Vector2(0f, -440f), new Vector2(340f, 72f), ButtonColor, Close);
            pageLabel = AddText("HallPage", 24, FontStyle.Normal, new Vector2(520f, -440f), new Vector2(240f, 40f), HintColor);
            epilogue = CampaignEpilogueHud.CreateWindow(settings, gameObject, model);
        }

        private static Text GetLabel(Button button) => button.GetComponentInChildren<Text>(true);

        private Text AddText(string objectName, int size, FontStyle style, Vector2 position, Vector2 area, Color color)
        {
            Text text = RuntimeUi.CreateText(objectName, transform, font, size, style, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
            Place(text.rectTransform, position, area);
            text.color = color;
            return text;
        }

        private Button AddButton(string objectName, string label, Vector2 position, Vector2 size, Color color, UnityEngine.Events.UnityAction clicked)
        {
            Button button = RuntimeUi.CloneButton(buttonModel, transform, objectName, label);
            Place((RectTransform)button.transform, position, size);
            button.targetGraphic.color = color;
            button.interactable = true;
            button.onClick.AddListener(clicked);
            return button;
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        // ------------------------------------------------------------------
        // Affichage
        // ------------------------------------------------------------------

        public void Open()
        {
            hall = HallOfFame.Load();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            summary.text = hall.FormatSummary();
            ShowPage(0);
        }

        public void Close()
        {
            epilogue.Close();
            gameObject.SetActive(false);
        }

        private void ShowPage(int wanted)
        {
            page = Mathf.Clamp(wanted, 0, PageCount - 1);
            for (int i = 0; i < rows.Count; i++)
            {
                int index = page * RowsPerPage + i;
                bool used = index < hall.entries.Count;
                rows[i].gameObject.SetActive(used);
                if (used)
                {
                    GetLabel(rows[i]).text = HallOfFame.FormatEntry(hall.entries[index]);
                }
            }
            bool severalPages = PageCount > 1;
            previous.gameObject.SetActive(severalPages);
            next.gameObject.SetActive(severalPages);
            previous.interactable = page > 0;
            next.interactable = page < PageCount - 1;
            pageLabel.text = severalPages ? $"Page {page + 1} sur {PageCount}" : string.Empty;
        }

        private void OpenEntry(int row)
        {
            HallEntry entry = hall.entries[page * RowsPerPage + row];
            epilogue.Open(entry.campaignText, entry.honoursText, entry.memorialText);
        }

        private void Update()
        {
            // Échap ferme d'abord le bilan ouvert par-dessus (il s'en charge), puis cette fenêtre.
            if (!epilogue.IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !UiEscape.ConsumedThisFrame)
            {
                UiEscape.Consume();
                Close();
            }
        }
    }
}
