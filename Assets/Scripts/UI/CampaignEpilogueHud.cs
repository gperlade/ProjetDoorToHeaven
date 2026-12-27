using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre BILAN DE LA CAMPAGNE (étape 111), ouverte depuis CAMPAGNE GAGNÉE ou CAMPAGNE PERDUE : la campagne en chiffres, les
    /// distinctions et le mémorial. Créée au lancement par FundingReportHud, la première fois qu'une campagne se termine.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CampaignEpilogueHud : MonoBehaviour
    {
        private const float ColumnWidth = 560f;
        private const float ColumnHeight = 780f;
        private const float ColumnGap = 20f;
        private const float HeaderHeight = 84f;
        private const float FooterHeight = 104f;
        private const float ButtonOffset = 210f; // comme les deux boutons d'une décision
        private static readonly Vector2 ButtonSize = new Vector2(390f, 70f);
        private static readonly Color ShadeColor = new Color(0f, 0f, 0f, 0.75f);
        private static readonly Color WindowColor = new Color(0.02f, 0.03f, 0.04f, 1f);
        private static readonly Color ColumnColor = new Color(0.09f, 0.11f, 0.14f, 1f);
        private static readonly string[] Titles = { "LA CAMPAGNE", "DISTINCTIONS", "MÉMORIAL" };

        private readonly Text[] columns = new Text[Titles.Length];
        private CampaignSettings settings;
        private GameObject panel;

        internal Button OpenButton { get; private set; }

        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Ajoute le bouton BILAN COMPLET à gauche de menuButton, dans la même fenêtre, et prépare la fenêtre du bilan.</summary>
        public static CampaignEpilogueHud Create(CampaignSettings campaignSettings, GameObject host, Button menuButton)
        {
            var hud = host.AddComponent<CampaignEpilogueHud>();
            hud.settings = campaignSettings;
            hud.OpenButton = RuntimeUi.CloneButton(menuButton, menuButton.transform.parent, "CampaignEpilogueButton", "BILAN COMPLET");
            Place(hud.OpenButton, -ButtonOffset);
            Place(menuButton, ButtonOffset);
            hud.OpenButton.gameObject.SetActive(true);
            hud.OpenButton.onClick.AddListener(hud.Open);
            hud.BuildWindow(host.transform, menuButton);
            return hud;
        }

        /// <summary>Fenêtre seule, ouverte par un autre écran (onglet BILAN du journal, étape 116). model : bouton copié pour RETOUR.</summary>
        public static CampaignEpilogueHud CreateWindow(CampaignSettings campaignSettings, GameObject host, Button model)
        {
            var hud = host.AddComponent<CampaignEpilogueHud>();
            hud.settings = campaignSettings;
            hud.BuildWindow(host.transform, model);
            return hud;
        }

        private static void Place(Button button, float x)
        {
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
            rect.sizeDelta = ButtonSize;
        }

        private void BuildWindow(Transform root, Button model)
        {
            Font font = model.GetComponentInChildren<Text>(true).font;
            var center = new Vector2(0.5f, 0.5f);
            RectTransform shade = RuntimeUi.CreatePanel("CampaignEpiloguePanel", root, center, Vector2.zero, Vector2.zero, ShadeColor);
            RuntimeUi.Stretch(shade, Vector2.zero, Vector2.zero);
            panel = shade.gameObject;
            RectTransform window = RuntimeUi.CreatePanel("CampaignEpilogueWindow", shade, center, Vector2.zero,
                new Vector2(columns.Length * ColumnWidth + (columns.Length + 1) * ColumnGap, HeaderHeight + ColumnHeight + FooterHeight), WindowColor);
            RuntimeUi.CreateText("CampaignEpilogueTitle", window, font, 36, FontStyle.Bold, TextAnchor.UpperCenter, Vector2.zero, new Vector2(0f, -18f)).text =
                "BILAN DE LA CAMPAGNE";
            for (int i = 0; i < columns.Length; i++)
            {
                RectTransform column = RuntimeUi.CreatePanel("CampaignEpilogueColumn_" + (i + 1), window, new Vector2(0f, 1f),
                    new Vector2(ColumnGap + i * (ColumnWidth + ColumnGap), -HeaderHeight), new Vector2(ColumnWidth, ColumnHeight), ColumnColor);
                RuntimeUi.CreateText("CampaignEpilogueHeader_" + (i + 1), column, font, 26, FontStyle.Bold, TextAnchor.UpperLeft,
                    new Vector2(22f, 0f), new Vector2(-22f, -16f)).text = Titles[i];
                columns[i] = RuntimeUi.CreateText("CampaignEpilogueText_" + (i + 1), column, font, 21, FontStyle.Normal, TextAnchor.UpperLeft,
                    new Vector2(22f, 12f), new Vector2(-22f, -62f));
                // Une longue campagne remplit les colonnes : le texte rapetisse plutôt que de déborder.
                columns[i].resizeTextForBestFit = true;
                columns[i].resizeTextMinSize = 14;
                columns[i].resizeTextMaxSize = 21;
                columns[i].verticalOverflow = VerticalWrapMode.Truncate;
            }
            Button close = RuntimeUi.CloneButton(model, window, "CampaignEpilogueCloseButton", "RETOUR (Échap)");
            RuntimeUi.PlaceAtBottom(close, new Vector2(0f, 18f), new Vector2(340f, 66f), Close);
            panel.SetActive(false);
        }

        private void Update()
        {
            if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                UiEscape.Consume(); // Échap a servi : le menu pause ne s'ouvre pas
                Close();
            }
        }

        public void Open()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null)
            {
                return;
            }
            Open(CampaignEpilogue.FormatCampaign(state, settings.GetEnemyName), CampaignEpilogue.FormatHonours(state, settings.ProgressionRules),
                CampaignEpilogue.FormatMemorial(state, settings.ProgressionRules));
        }

        /// <summary>Bilan déjà écrit : une campagne du tableau d'honneur (étape 160).</summary>
        internal void Open(string campaign, string honours, string memorial)
        {
            columns[0].text = campaign;
            columns[1].text = honours;
            columns[2].text = memorial;
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
        }

        public void Close() => panel.SetActive(false);
    }
}
