using System;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre ALLIANCES de la base (étape 83) : une colonne par peuple, avec ses paliers et ce qui le rapproche de nous ; sur une seconde page, les
    /// mondes qui ont signé un traité (étape 150). Rien à acheter ici : la fenêtre dit où nous en sommes. Créée au lancement par BaseScreenView, avec son bouton à droite d'EXPÉDITIONS.
    /// Le temps est en pause tant qu'elle est ouverte.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AllianceHud : MonoBehaviour
    {
        private const float ButtonStep = 216f; // largeur et espace des boutons du bas (CampaignScenesBuilder)
        private const float ColumnWidth = 540f;
        private const float ColumnHeight = 700f;
        private const float ColumnGap = 20f;
        private const float HeaderHeight = 120f;
        private const float FooterHeight = 110f;
        private static readonly Color ShadeColor = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color WindowColor = new Color(0.02f, 0.03f, 0.04f, 1f);
        /// <summary>OUTIL DE TEST PROVISOIRE (à retirer à la fin) : « +5 POINTS (TEST) » sous chaque peuple, pour essayer les paliers.</summary>
        private const int TestPoints = 5;
        private static readonly Color TestButtonColor = new Color(0.38f, 0.18f, 0.48f, 0.95f);
        private static readonly Color ColumnColor = new Color(0.09f, 0.11f, 0.14f, 1f);

        private CampaignSettings settings;
        private BaseClock clock;
        private GameObject panel;
        private Text[] columns = Array.Empty<Text>();
        private Text info;
        private GameObject treatyPage;
        private Text treatyText;
        private Button pageButton;
        private Button treatyTestButton;
        private bool showsTreaties;
        private int resumeSpeed = -1;

        /// <summary>Bouton ALLIANCES de l'écran de la base.</summary>
        internal Button OpenButton { get; private set; }

        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Crée le bouton et la fenêtre. model : le dernier bouton de la rangée du bas. Null si aucune alliance n'est réglée.</summary>
        public static AllianceHud Create(CampaignSettings campaignSettings, BaseClock baseClock, Button model)
        {
            AllianceRules rules = campaignSettings != null ? campaignSettings.StoryRules.Alliances : null;
            if (rules?.profiles == null || rules.profiles.Length == 0 || model == null)
            {
                return null;
            }
            Transform root = model.transform.parent;
            var hud = root.gameObject.AddComponent<AllianceHud>();
            hud.settings = campaignSettings;
            hud.clock = baseClock;

            hud.OpenButton = RuntimeUi.CloneButton(model, root, "AllianceButton", "ALLIANCES");
            hud.OpenButton.transform.SetSiblingIndex(model.transform.GetSiblingIndex() + 1); // sous les fenêtres
            ((RectTransform)hud.OpenButton.transform).anchoredPosition += new Vector2(ButtonStep, 0f);
            hud.OpenButton.interactable = true;
            hud.OpenButton.onClick.AddListener(hud.Open);
            hud.BuildWindow(root, model, rules.profiles.Length);
            return hud;
        }

        private void BuildWindow(Transform root, Button model, int count)
        {
            Font font = model.GetComponentInChildren<Text>(true).font;
            var center = new Vector2(0.5f, 0.5f);
            RectTransform shade = RuntimeUi.CreatePanel("AlliancePanel", root, center, Vector2.zero, Vector2.zero, ShadeColor);
            RuntimeUi.Stretch(shade, Vector2.zero, Vector2.zero);
            panel = shade.gameObject;
            float width = count * ColumnWidth + (count + 1) * ColumnGap;
            RectTransform window = RuntimeUi.CreatePanel("AllianceWindow", shade, center, Vector2.zero,
                new Vector2(width, HeaderHeight + ColumnHeight + FooterHeight), WindowColor);
            RuntimeUi.CreateText("AllianceTitle", window, font, 36, FontStyle.Bold, TextAnchor.UpperCenter, Vector2.zero, new Vector2(0f, -16f)).text = "ALLIANCES";
            info = RuntimeUi.CreateText("AllianceInfo", window, font, 20, FontStyle.Normal, TextAnchor.UpperCenter, new Vector2(30f, 0f), new Vector2(-30f, -62f));
            columns = new Text[count];
            for (int i = 0; i < count; i++)
            {
                RectTransform column = RuntimeUi.CreatePanel("AllianceColumn_" + (i + 1), window, new Vector2(0f, 1f),
                    new Vector2(ColumnGap + i * (ColumnWidth + ColumnGap), -HeaderHeight), new Vector2(ColumnWidth, ColumnHeight), ColumnColor);
                columns[i] = RuntimeUi.CreateText("AllianceText_" + (i + 1), column, font, 21, FontStyle.Normal, TextAnchor.UpperLeft,
                    new Vector2(20f, 14f), new Vector2(-20f, -16f));
                AllyFaction faction = settings.StoryRules.Alliances.profiles[i].faction;
                Button test = RuntimeUi.CloneButton(model, column, "AllianceTestButton_" + (i + 1), $"+{TestPoints} POINTS (TEST)");
                RuntimeUi.PlaceAtBottom(test, new Vector2(0f, 14f), new Vector2(260f, 48f), () => AddTestPoints(faction));
                test.GetComponentInChildren<Text>(true).fontSize = 20;
                test.image.color = TestButtonColor;
            }
            BuildTreatyPage(window, model, font, width);
            Button close = RuntimeUi.CloneButton(model, window, "AllianceCloseButton", "FERMER (Échap)");
            RuntimeUi.PlaceAtBottom(close, new Vector2(0f, 20f), new Vector2(320f, 66f), Close);
            panel.SetActive(false);
        }

        /// <summary>Seconde page (étape 150) : les mondes alliés, à la place des colonnes.</summary>
        private void BuildTreatyPage(RectTransform window, Button model, Font font, float width)
        {
            if (settings.StoryRules.Treaties == null)
            {
                return;
            }
            RectTransform page = RuntimeUi.CreatePanel("TreatyPage", window, new Vector2(0f, 1f), new Vector2(ColumnGap, -HeaderHeight),
                new Vector2(width - 2f * ColumnGap, ColumnHeight), ColumnColor);
            treatyPage = page.gameObject;
            treatyText = RuntimeUi.CreateText("TreatyText", page, font, 23, FontStyle.Normal, TextAnchor.UpperLeft, new Vector2(30f, 20f), new Vector2(-30f, -24f));
            pageButton = RuntimeUi.CloneButton(model, window, "AlliancePageButton", "MONDES ALLIÉS");
            RuntimeUi.PlaceAtBottom(pageButton, new Vector2(-420f, 20f), new Vector2(360f, 66f), () => ShowPage(!showsTreaties));
            treatyTestButton = RuntimeUi.CloneButton(model, window, "TreatyTestButton", "+1 TRAITÉ (TEST)");
            RuntimeUi.PlaceAtBottom(treatyTestButton, new Vector2(420f, 26f), new Vector2(260f, 48f), AddTestTreaty);
            treatyTestButton.GetComponentInChildren<Text>(true).fontSize = 20;
            treatyTestButton.image.color = TestButtonColor;
        }

        private void ShowPage(bool treaties)
        {
            showsTreaties = treaties && treatyPage != null;
            Refresh(CampaignSession.Current);
        }

        /// <summary>OUTIL DE TEST PROVISOIRE : signe avec une adresse connue ; quand il n'y en a plus, scelle un traité.</summary>
        private void AddTestTreaty()
        {
            CampaignState state = CampaignSession.Current;
            TreatyRules rules = settings.StoryRules.Treaties;
            var worlds = new System.Collections.Generic.List<IGateDestination>();
            settings.GetGateDestinations(state, worlds);
            foreach (bool defended in new[] { false, true })
            {
                foreach (IGateDestination world in worlds)
                {
                    if (!MissionPlanner.UsesTestMap(world) && CampaignTreaties.Sign(state, world, false, rules, defended) != TreatyChange.None)
                    {
                        CampaignSession.MarkDirty();
                        Refresh(state);
                        return;
                    }
                }
            }
        }

        /// <summary>Outil de test : des points tout de suite. Un palier atteint ferme la fenêtre et montre son annonce.</summary>
        private void AddTestPoints(AllyFaction faction)
        {
            CampaignState state = CampaignSession.Current;
            CampaignAlliances.AddPoints(state, faction, TestPoints, settings.StoryRules);
            CampaignSession.MarkDirty();
            if (state.storyNews.Count > 0 && TryGetComponent(out FundingReportHud news))
            {
                Close();
                news.Show();
                return;
            }
            Refresh(state);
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
            if (state == null || IsOpen || BaseClock.IsBlocked(state))
            {
                return;
            }
            if (clock != null)
            {
                resumeSpeed = clock.SpeedIndex;
                clock.Pause();
            }
            showsTreaties = false;
            Refresh(state);
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
        }

        private void Refresh(CampaignState state)
        {
            TreatyRules treaties = settings.StoryRules.Treaties;
            info.text = showsTreaties ? CampaignTreaties.FormatInfo(state, treaties)
                : "Trois peuples observent nos missions. Un palier atteint reste acquis, même si des points sont perdus ensuite.";
            foreach (Text column in columns)
            {
                column.transform.parent.gameObject.SetActive(!showsTreaties);
            }
            if (treatyPage != null)
            {
                treatyPage.SetActive(showsTreaties);
                treatyTestButton.gameObject.SetActive(showsTreaties);
                treatyText.text = CampaignTreaties.FormatList(state, treaties);
                pageButton.GetComponentInChildren<Text>(true).text = showsTreaties ? "PEUPLES" : $"MONDES ALLIÉS ({CampaignTreaties.Count(state)})";
            }
            AllianceProfile[] profiles = settings.StoryRules.Alliances.profiles;
            for (int i = 0; i < columns.Length && i < profiles.Length; i++)
            {
                columns[i].text = $"<size=28><b>{CampaignAlliances.GetName(profiles[i].faction).ToUpperInvariant()}</b></size>\n\n"
                    + CampaignAlliances.FormatProfile(state, profiles[i]);
            }
        }

        /// <summary>Ferme la fenêtre et rend au temps sa vitesse d'avant.</summary>
        public void Close()
        {
            panel.SetActive(false);
            if (clock != null && resumeSpeed > 0)
            {
                clock.SetSpeed(resumeSpeed);
            }
            resumeSpeed = -1;
        }
    }
}
